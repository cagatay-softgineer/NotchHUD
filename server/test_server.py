"""python -m unittest server/test_server.py"""
import html, http.client, json, os, pathlib, re, sys, tempfile, threading, unittest, urllib.error, urllib.parse, urllib.request
sys.path.insert(0, str(pathlib.Path(__file__).parent))
import notchhud_server as S


class Server(unittest.TestCase):
    def setUp(self):
        self.dir = tempfile.mkdtemp()
        self.s = S.serve(0, os.path.join(self.dir, 't.db'), '127.0.0.1', proxy=True)
        self.url = f'http://127.0.0.1:{self.s.server_port}'
        threading.Thread(target=self.s.serve_forever, daemon=True).start()
        self.n = 0

    def tearDown(self): self.s.shutdown(); self.s.server_close()

    def ask(self, path, body=None, method=None, who=None):
        self.n += 1
        r = urllib.request.Request(self.url + path, json.dumps(body).encode() if body is not None else None, {'X-Forwarded-For': who or f'10.0.0.{self.n}'}, method=method)
        try:
            with urllib.request.urlopen(r, timeout=10) as a: return a.status, json.load(a)
        except urllib.error.HTTPError as e: return e.code, json.load(e)

    def pc(self, i, **more):
        return {'id': f'{i:030d}', 'app': '3.0.0', 'cpu': 'Ryzen 7', 'gpu': 'RX 570', 'ram': 32, 'bench': {'single': 1000 + i, 'multi': 900, 'memory': 1000, 'graphics': 500 + i * 100, 'drive': 800, 'total': 700}, 'games': [{'game': 'Arena 2: "x"' if False else 'Arena 2', 'fps': 100 + i * 10, 'low': 60, 'limit': 'GPU', 'w': 1920, 'h': 1080, 'hours': 3}], **more}

    def test_round(self):
        q = '/v1/compare?' + urllib.parse.urlencode({'cpu': 'Ryzen 7', 'gpu': 'RX 570'})
        for i in range(2): self.assertEqual(self.ask('/v1/results', self.pc(i))[0], 200)
        self.assertEqual(self.ask(q)[1], {'cards': []}, 'nothing about two PCs')
        self.ask('/v1/results', self.pc(1)); self.assertEqual(self.ask(q)[1], {'cards': []}, 'the same PC again is not a third one')
        self.ask('/v1/results', self.pc(2)); r = self.ask(q)[1]
        self.assertEqual(r['all']['graphics']['p50'], 600); self.assertEqual(r['both']['n'], 3); self.assertEqual(r['cards'][0]['graphics'], 600)
        g = self.ask('/v1/games?' + urllib.parse.urlencode({'gpu': 'RX 570', 'game': 'Arena 2'}))[1]
        self.assertEqual(g['Arena 2']['gpu']['p50'], 110)
        self.assertEqual(self.ask('/v1/results', {'id': f'{2:030d}'}, 'DELETE')[1], {'deleted': 1}); self.assertEqual(self.ask(q)[1], {'cards': []})
        self.assertEqual(self.ask('/v1/games?' + urllib.parse.urlencode({'gpu': 'RX 570', 'game': 'Arena 2'}))[1], {}, 'its games went with it')

    def test_refused(self):
        for bad in ({}, [], 'x', self.pc(1, id='short'), self.pc(1, cpu='<script>alert(1)</script>'), self.pc(1, gpu=''), self.pc(1, ram=-1), self.pc(1, bench={'total': 10**9}), self.pc(1, bench={'total': True}), self.pc(1, bench={'total': float('nan')}),
                    self.pc(1, games=[{'game': 'x', 'fps': 0}]), self.pc(1, games=[{'game': 'x\ny', 'fps': 50}]), self.pc(1, games=[{'game': 'x', 'fps': 50}] * 61), self.pc(1, games=[{'game': 'x', 'fps': 50, 'limit': 'zz'}]), self.pc(1, games=[], bench={})):
            self.assertEqual(self.ask('/v1/results', bad)[0], 400, bad)
        self.assertEqual(self.ask('/v1/other')[0], 404)
        self.assertEqual(self.ask("/v1/compare?cpu=a'%20or%201=1;--&gpu=b")[0] in (200, 400), True)
        r = urllib.request.Request(self.url + '/v1/results', b'x' * (S.BODY + 1), {'X-Forwarded-For': '9.9.9.9'})
        with self.assertRaises((urllib.error.HTTPError, ConnectionError, urllib.error.URLError)): urllib.request.urlopen(r, timeout=10)

    def test_many(self):
        codes = [self.ask('/v1/results', self.pc(5), who='1.2.3.4')[0] for _ in range(22)]
        self.assertEqual(codes[:20], [200] * 20); self.assertEqual(codes[20:], [429] * 2)

    def test_nothing_personal(self):
        self.ask('/v1/results', self.pc(7), who='77.88.99.11')
        raw = pathlib.Path(self.dir, 't.db').read_bytes()
        self.assertNotIn(b'77.88.99.11', raw); self.assertNotIn(f'{7:030d}'.encode(), raw)

    def test_together(self):
        t = [threading.Thread(target=self.ask, args=('/v1/results', self.pc(i))) for i in range(30)]
        [x.start() for x in t]; [x.join() for x in t]
        self.assertEqual(self.ask('/v1/compare?cpu=Ryzen+7&gpu=RX+570')[1]['all']['n'], 30)

    def site(self):
        # The server keeps its numbers for ten minutes, so each look here counts anew.
        return S.Store(os.path.join(self.dir, 't.db')).groups()

    def test_site_groups(self):
        names = lambda i: self.pc(i, cpu='AMD Ryzen 7 9800X3D', gpu=('NVIDIA GeForce RTX 4070', 'NVIDIA GeForce RTX 4070 ')[i % 2], games=[{'game': 'Counter-Strike 2', 'fps': 200.4 + i, 'low': 90, 'limit': 'GPU'}, {'game': 'My secret game', 'fps': 50}])
        for i in range(2): self.ask('/v1/results', names(i))
        self.assertEqual(self.site(), {'least': 3, 'pcs': 0, 'all': {}, 'gpu': [], 'cpu': [], 'listed': 0, 'list': [], 'games': []}, 'nothing about two PCs, not even that they exist')
        self.ask('/v1/results', names(2)); r = self.site()
        self.assertEqual((r['pcs'], r['gpu'][0]['name'], r['cpu'][0]['name']), (3, 'GeForce RTX 4070', 'Ryzen 7 9800X3D'))
        self.assertEqual(r['gpu'][0]['scores']['graphics'], {'n': 3, 'mid': 600}, 'no spread for three'); self.assertEqual(r['gpu'][0]['scores']['single']['mid'], 1000, 'rounded, not the 1001 of one PC')
        self.assertEqual([g['name'] for g in r['games']], ['Counter-Strike 2'], 'only known games'); self.assertEqual(r['games'][0]['cards'][0]['fps'], {'n': 3, 'mid': 201})
        for i in range(3, 5): self.ask('/v1/results', names(i))
        self.assertEqual(self.site()['gpu'][0]['scores']['graphics'], {'n': 5, 'mid': 700, 'low': 600, 'high': 800})

    def test_site_list(self):
        self.ask('/v1/results', self.pc(1, cpu='AMD Ryzen 7 9800X3D', gpu='Radeon RX 570 Series')); self.assertEqual(self.site()['list'], [], 'who was not asked is not listed')
        self.ask('/v1/results', self.pc(1, cpu='AMD Ryzen 7 9800X3D', gpu='Radeon RX 570 Series', list=True)); r = self.site()
        self.assertEqual(r['list'], [{'gpu': 'Radeon RX 570', 'cpu': 'Ryzen 7 9800X3D', 'ram': 32, 'single': 1001, 'multi': 900, 'memory': 1000, 'graphics': 600, 'drive': 800, 'total': 700}], 'no number, no day, no games'); self.assertEqual((r['listed'], r['pcs'], r['gpu'], r['games']), (1, 0, [], []))
        self.ask('/v1/results', self.pc(2, gpu='Buy at evil.com RTX', list=True)); self.assertEqual([x['gpu'] for x in self.site()['list']], ['', 'Radeon RX 570'])
        self.ask('/v1/results', self.pc(1, list=False)); self.assertEqual(len(self.site()['list']), 1, 'changed their mind'); self.ask('/v1/results', {'id': f'{2:030d}'}, 'DELETE'); self.assertEqual(self.site()['list'], [])
        for bad in (1, 'yes', None, []): self.assertEqual(self.ask('/v1/results', self.pc(3, list=bad))[0], 400)

    def test_old_file(self):
        """A file from before the list gets its new column, and nobody in it is listed."""
        import sqlite3
        p = os.path.join(self.dir, 'old.db'); c = sqlite3.connect(p); c.executescript(S.SCHEMA.replace(', listed integer not null default 0', '')); c.execute("insert into pcs values ('a','2026-12-26','3.0.1','AMD Ryzen 7 9800X3D','Radeon RX 570',31,1,1,1,1,1,1)"); c.commit(); c.close()
        for _ in range(2): self.assertEqual(S.Store(p).groups()['list'], [])
        c = sqlite3.connect(p); self.assertEqual(c.execute('select cpu, ram, listed from pcs').fetchall(), [('AMD Ryzen 7 9800X3D', 31, 0)]); c.close()

    def test_site_names(self):
        for i in range(3): self.ask('/v1/results', self.pc(i, gpu='Buy at evil.com RTX', cpu='John Smith'))
        r = self.site(); self.assertEqual((r['pcs'], r['gpu'], r['cpu']), (3, [], []), 'names that are no parts are not shown')
        self.assertNotIn('evil', json.dumps(r))
        for given, shown in {'AMD Ryzen 7 5800X 8-Core Processor': 'Ryzen 7 5800X', '13th Gen Intel(R) Core(TM) i7-13700K': 'Core i7-13700K', 'Intel(R) Core(TM) i5-9400F CPU @ 2.90GHz': 'Core i5-9400F', 'NVIDIA GeForce RTX 4060 Laptop GPU': 'GeForce RTX 4060 Laptop GPU', 'AMD Radeon(TM) 780M Graphics': 'Radeon 780M',
                             'Radeon RX 570 Series': 'Radeon RX 570', 'AMD Ryzen 5 5600G with Radeon Graphics': 'Ryzen 5 5600G', 'Intel(R) Arc(TM) A770 Graphics': 'Arc A770', 'AMD A10-9700': 'AMD A10-9700', '9800X3D': '', 'my GeForce': '', 'GeForce': 'GeForce'}.items(): self.assertEqual(S.part(given), shown)

    def rep(self, i, **more):
        return {'id': f'{i:030d}', 'app': '3.1.0', 'windows': 26100, 'cpu': 'AMD Ryzen 7 9800X3D', 'gpu': 'Radeon RX 570 Series', 'ram': 32, 'vram': 4, 'driver': '31.0.21925.1001', 'cpulimit': 95, 'gpulimit': 0, 'missing': ['gpu power'], 'bench': {'single': 1000, 'graphics': 900 + i * 100, 'total': 950},
                'games': [{'game': 'Counter-Strike 2', 'w': 1920, 'h': 1080, 'quality': 80, 'sessions': 4, 'hours': 6, 'fps': 100 + i * 10, 'low': 60, 'low01': 30, 'stutters': 1.5, 'limit': 'GPU', 'cause': 'full video memory', 'heat': '', 'load': 97, 'cputemp': 70 + i, 'gputemp': 72, 'clock': 5200, 'vram': 3.8, 'throttle': 0, 'lowmem': 0},
                          {'game': 'My secret game', 'fps': 50}], 'alerts': {'vramsoon': [5, 1]}, **more}

    def seen(self): return S.Store(os.path.join(self.dir, 't.db')).insights()

    def test_reports(self):
        for i in range(3): self.assertEqual(self.ask('/v1/reports', self.rep(i))[0], 200)
        self.ask('/v1/reports', self.rep(2)); r = self.seen()
        self.assertEqual((r['pcs'], r['windows'], r['cpu'][0]['name'], r['cpu'][0]['limits'], r['cpu'][0]['hot'], r['cpu'][0]['missing']), (3, {26100: 3}, 'Ryzen 7 9800X3D', {95: 3}, {'n': 3, 'mid': 71, 'most': 72}, {}))
        self.assertEqual((r['gpu'][0]['name'], r['gpu'][0]['scores'], r['gpu'][0]['missing'], r['gpu'][0]['limits']), ('Radeon RX 570', {'graphics': 1000}, {'gpu power': 3}, {}))
        self.assertEqual([g['name'] for g in r['games']], ['Counter-Strike 2'], 'a game that is not on the list is not kept'); self.assertEqual(r['games'][0]['setups'], [{'gpu': 'Radeon RX 570', 'w': 1920, 'h': 1080, 'quality': 'high', 'n': 3, 'fps': 110, 'low': 60, 'load': 97, 'vram': 3.8}])
        self.assertEqual(r['alerts'], {'vramsoon': {'pcs': 3, 'made': 15, 'came': 3}})
        self.assertNotIn(b'secret', pathlib.Path(self.dir, 't.db').read_bytes()); self.assertNotIn(f'{2:030d}'.encode(), pathlib.Path(self.dir, 't.db').read_bytes())
        self.assertEqual((self.site()['pcs'], self.site()['games'], self.ask('/v1/compare?cpu=a&gpu=b')[1]), (0, [], {'cards': []}), 'nothing of it is public')
        for path in ('/v1/reports', '/v1/insights'): self.assertEqual(self.ask(path)[0], 404, 'and cannot be asked for')
        self.assertEqual(self.ask('/v1/results', {'id': f'{2:030d}'}, 'DELETE')[1], {'deleted': 0}, 'shared results are something else'); self.assertEqual(self.ask('/v1/reports', {'id': f'{2:030d}'}, 'DELETE')[1], {'deleted': 1})
        r = self.seen(); self.assertEqual((r['pcs'], r['games'][0]['n'], r['alerts']['vramsoon']['made']), (2, 2, 10), 'all of it went')

    def test_reports_refused(self):
        g = self.rep(1)['games'][0]
        for bad in ([], {}, self.rep(1, id='short'), self.rep(1, driver='C:/Users/me'), self.rep(1, missing=['my name']), self.rep(1, missing='cpu clock'), self.rep(1, windows='11'), self.rep(1, cpu=''), self.rep(1, bench={'total': -1}), self.rep(1, vram=float('nan')), self.rep(1, games=[g] * 61), self.rep(1, games=['x']),
                    self.rep(1, games=[{**g, 'cause': 'chrome being busy'}]), self.rep(1, games=[{**g, 'heat': 'x'}]), self.rep(1, games=[{**g, 'limit': 'x'}]), self.rep(1, games=[{**g, 'quality': 101}]), self.rep(1, games=[{'game': 'Counter-Strike 2'}]), self.rep(1, games=[{**g, 'limit': []}]),
                    self.rep(1, alerts={'chrome.exe': [1, 1]}), self.rep(1, alerts={'heatsoon': [1]}), self.rep(1, alerts={'heatsoon': [True, 1]}), self.rep(1, alerts=[1])):
            self.assertEqual(self.ask('/v1/reports', bad)[0], 400, bad)
        self.assertEqual(self.seen()['pcs'], 0)
        self.assertEqual(self.ask('/v1/reports', self.rep(1, bench=None, games=None, alerts=None, missing=None))[0], 200, 'parts alone are welcome'); self.assertEqual(self.seen()['games'], [])

    def test_reports_new(self):
        """Games and apps NotchHUD does not know yet: store and publisher names only, added up by PC."""
        steam = {'kind': 'game', 'store': 'steam', 'steam': 123456, 'name': 'Sky Tower Tactics', 'exe': 'SkyTower', 'sessions': 3, 'hours': 5, 'fps': 70, 'low': 40, 'limit': 'GPU'}
        app = {'kind': 'app', 'store': 'signed', 'by': 'Blackmagic Design Pty. Ltd.', 'name': 'DaVinci Resolve', 'exe': 'Resolve', 'sessions': 2, 'hours': 1, 'fps': 60, 'low': 30}
        known = {**steam, 'steam': 730, 'name': 'Counter-Strike 2', 'exe': 'cs2'}
        for i in range(3): self.assertEqual(self.ask('/v1/reports', self.rep(i, new=[steam, app, known] if i < 2 else [steam]))[0], 200)
        r = self.seen()['new']
        self.assertEqual([(g['name'], g['n'], g['hours']) for g in r], [('Sky Tower Tactics', 3, 15.0), ('Counter-Strike 2', 2, 10.0), ('DaVinci Resolve', 2, 2.0)], 'a known name with an exe the list misses is kept too')
        self.assertEqual((r[0]['steam'], r[0]['exes'], r[0]['limits'], r[0]['fps'], r[2]['publishers']), (123456, {'SkyTower': 3}, {'GPU': 3}, 70, {'Blackmagic Design Pty. Ltd.': 2}))
        for bad in ({**steam, 'store': 'disk'}, {**steam, 'steam': 0}, {**app, 'by': ''}, {**steam, 'by': 'Me'}, {**steam, 'exe': 'C:/Users/me/x'}, {**steam, 'kind': 'thesis'}, {**steam, 'steam': '1'}, {**app, 'steam': 5}, {**steam, 'limit': 'x'}):
            self.assertEqual(self.ask('/v1/reports', self.rep(5, new=[bad]))[0], 400, bad)
        self.assertEqual(self.ask('/v1/reports', self.rep(5, new=[steam] * 31))[0], 400, 'thirty at most')
        self.ask('/v1/reports', {'id': f'{0:030d}'}, 'DELETE'); self.assertEqual(self.seen()['new'][0]['n'], 2, 'deleting a report takes its names along')

    def test_reports_age(self):
        """A report nobody renewed goes after two years, with its games."""
        import sqlite3, time
        for i in range(3): self.ask('/v1/reports', self.rep(i))
        y, m = time.gmtime()[:2]; c = sqlite3.connect(os.path.join(self.dir, 't.db')); ids = [r[0] for r in c.execute('select id from reports order by id')]
        for k, back in ((ids[0], 24), (ids[1], 25)): q = divmod(y * 12 + m - 1 - back, 12); c.execute('update reports set month=? where id=?', (f'{q[0]:04d}-{q[1] + 1:02d}', k))
        c.commit(); c.close(); self.ask('/v1/reports', self.rep(7)); r = self.seen(); self.assertEqual((r['pcs'], r['games'][0]['n']), (3, 3), 'the one of 25 months ago is gone')

    def test_insights_tool(self):
        """tools/insights.py understands what the server says."""
        import subprocess
        for i in range(3): self.ask('/v1/reports', self.rep(i, cpu='AMD Ryzen 10 77X', alerts={'heatsoon': [20, 2]}, bench={'total': 900, 'graphics': 3000}, new=[{'kind': 'game', 'store': 'steam', 'steam': 123456, 'name': 'Sky Tower Tactics', 'exe': 'SkyTower', 'hours': 2, 'fps': 90, 'low': 50, 'limit': 'CPU'}]))
        here = pathlib.Path(__file__).resolve().parent; run = lambda *a: subprocess.run([sys.executable, *map(str, a)], capture_output=True, text=True, encoding='utf-8', check=True).stdout
        p = pathlib.Path(self.dir, 'i.json'); p.write_text(run(here / 'notchhud_server.py', '--insights', '--data', os.path.join(self.dir, 't.db')), 'utf-8'); text = run(here.parent / 'tools/insights.py', p)
        for want in ('Reports from 3 PCs. Versions: 3.1.0 (3)', 'AMD Ryzen 10 77X: 3 PCs, reports a limit of 95°', 'Radeon RX 570: no gpu power on 3 of 3 PCs', 'Radeon RX 570: games.json says 85, the benchmark about 255 (3 PCs)', 'heatsoon: came true 6 of 60 times (3 PCs)', 'Radeon RX 570, 1920×1080, high settings: 110 FPS, 1% low 60 (3 PCs)', 'Sky Tower Tactics (Steam 123456): new game SkyTower; 3 PCs, 6.0 h, 90 FPS, 1% low 50, held back by CPU (3)'): self.assertIn(want, text)

    def test_site_waits(self):
        a = self.ask('/v1/site')[1]
        for i in range(3): self.ask('/v1/results', self.pc(i))
        self.assertEqual(self.ask('/v1/site')[1], a, 'a PC cannot be watched arriving')

    def raw(self, path, method='GET'):
        c = http.client.HTTPConnection('127.0.0.1', self.s.server_port, timeout=10); c.request(method, path); r = c.getresponse(); body = r.read(); c.close(); return r, body

    def test_pages(self):
        r, page = self.raw('/'); self.assertEqual((r.status, r.headers['Content-Type']), (200, 'text/html; charset=utf-8')); self.assertIn("default-src 'none'", r.headers['Content-Security-Policy']); self.assertIsNone(r.headers['Set-Cookie']); self.assertIn('no-transform', r.headers['Cache-Control'])
        names = sorted(f.stem for f in (S.HERE / 'site').glob('*.html')); self.assertEqual(names, ['compare', 'computers', 'download', 'features', 'index', 'privacy', 'supported'])
        for n in names:
            for path in ('/' + n + '.html', '/' + n if n != 'index' else '/'):
                r, body = self.raw(path); self.assertEqual((r.status, r.headers['Content-Type']), (200, 'text/html; charset=utf-8'), path)
            links = set(re.findall(rb'(?:src|href)="(/[\w./-]*(?:\?\w+)?)(?:#[\w-]*)?"', body)); self.assertGreater(len(links), 8, n)
            for l in links: self.assertEqual(self.raw(l.decode())[0].status, 200, f'{n}: {l}')
            self.assertTrue(all(b'?' in l for l in links if l.endswith((b'.js', b'.css')) or b'.js?' in l or b'.css?' in l), 'scripts carry their hash')
        r, body = self.raw('/', 'HEAD'); self.assertEqual((r.status, body), (200, b'')); self.assertGreater(int(r.headers['Content-Length']), 1000)
        self.assertEqual(self.raw('/cockpit.webp')[0].headers['Content-Type'], 'image/webp')
        for bad in ('/../notchhud_server.py', '/notchhud_server.py', '/games.txt', '/%2e%2e/t.db', '/site/', '/index.html/', '/v1/site/', '/index', '/compare/'): self.assertEqual(self.raw(bad)[0].status, 404, bad)
        self.assertEqual(self.raw('/v1/games?' + 'game=x&' * 200)[0].status, 400)
        own = ''.join(f.read_text('utf-8') for f in (S.HERE / 'site').iterdir() if f.suffix in ('.html', '.js', '.css'))
        self.assertNotRegex(own, r'localStorage|sessionStorage|document\.cookie|innerHTML|outerHTML|insertAdjacentHTML|@import|url\(|style="|<script>|\son\w+="', 'what the pages say about themselves')

    def test_languages(self):
        """Every page has an address per language with its texts already in, and tells search engines which is which."""
        W = S.words((S.HERE / 'site/words.js').read_text('utf-8'))
        for lang in ('tr', 'de', 'es'):
            for slug in ('', 'compare', 'computers', 'download', 'features', 'privacy', 'supported'):
                r, body = self.raw(f'/{lang}/{slug}'); page = body.decode(); self.assertEqual(r.status, 200, (lang, slug))
                self.assertIn(f'<html lang="{lang}">', page)
                self.assertIn(f'<link rel="canonical" href="{S.SITE}/{lang}/{slug}">', page)
                for l in ('en', 'tr', 'de', 'es', 'x-default'): self.assertIn(f'hreflang="{l}"', page)
                self.assertIn(html.escape(W[lang]['navFeatures'], False), page)
                self.assertNotIn('href="features.html"', page, 'links lead to the same language')
                self.assertIn(f'href="/{lang}/features"', page)
            self.assertEqual(self.raw(f'/{lang}')[0].getheader('Location'), f'/{lang}/')
        for bad in ('/fr/', '/tr/index', '/tr/style.css', '/tr/v1/site'): self.assertEqual(self.raw(bad)[0].status, 404, bad)

    def test_seo(self):
        """What search engines and AI assistants read: the head of each page, the sitemap, robots.txt and llms.txt."""
        r, body = self.raw('/'); page = body.decode()
        for want in ('<link rel="canonical" href="https://notchhud.dreamywizards.com/">', 'property="og:image" content="https://notchhud.dreamywizards.com/og.jpg"',
                     'name="twitter:card" content="summary_large_image"', 'name="description" content="'):
            self.assertIn(want, page)
        data = json.loads(re.search(r'<script type="application/ld\+json">(.*?)</script>', page)[1])
        kinds = {g['@type']: g for g in data['@graph']}
        self.assertLessEqual({'WebSite', 'SoftwareApplication', 'WebPage', 'FAQPage'}, set(kinds))
        app = kinds['SoftwareApplication']; self.assertEqual((app['offers']['price'], app['operatingSystem']), ('0', 'Windows 10, Windows 11'))
        self.assertEqual(len(kinds['FAQPage']['mainEntity']), page.count('class="faq-item"'), 'the questions in the data are the ones on the page')
        self.assertIn('BreadcrumbList', self.raw('/download')[1].decode())
        self.assertEqual(len(re.findall(r'<title', page)), 1); self.assertEqual(len(re.findall(r'<h1', page)), 1)
        r, body = self.raw('/sitemap.xml'); self.assertEqual(r.headers['Content-Type'], 'application/xml; charset=utf-8')
        locs = re.findall(rb'<loc>([^<]+)</loc>', body); self.assertEqual(len(locs), 28)
        for l in locs: self.assertEqual(self.raw(l.decode().replace(S.SITE, '') or '/')[0].status, 200, l)
        import xml.dom.minidom; xml.dom.minidom.parseString(body)
        r, body = self.raw('/robots.txt'); self.assertEqual(r.headers['Content-Type'], 'text/plain; charset=utf-8'); self.assertIn(b'Sitemap: https://notchhud.dreamywizards.com/sitemap.xml', body); self.assertNotIn(b'Disallow: /\n', body)
        self.assertIn(b'# NotchHUD', self.raw('/llms.txt')[1]); self.assertIn(b'Contact:', self.raw('/.well-known/security.txt')[1])
        self.assertEqual(self.raw('/og.jpg')[0].headers['Content-Type'], 'image/jpeg')
        self.assertEqual(self.raw('/security.txt')[0].status, 404)
        self.assertIn(b'<user>', self.raw('/BingSiteAuth.xml')[1], 'Bing Webmaster Tools reads it')
        self.assertIn(f'<meta name="msvalidate.01" content="{S.BING}">'.encode(), self.raw('/')[1]); self.assertIn(S.BING.encode(), self.raw('/BingSiteAuth.xml')[1])
        r, body = self.raw('/google29b165fe2837219d.html'); self.assertEqual((r.status, body), (200, b'google-site-verification: google29b165fe2837219d.html'))

    def test_release(self):
        """The download buttons point at the version the app is at."""
        version = re.search(r'<Version>([\d.]+)</Version>', (S.HERE.parent / 'NotchHUD.csproj').read_text('utf-8'))[1]
        self.assertIn(f"version: '{version}'", (S.HERE / 'site/release.js').read_text('utf-8'))

    def test_words(self):
        """Every language has every text with the same places for numbers, and index.html says the same as the English."""
        text = (S.HERE / 'site/words.js').read_text('utf-8')
        langs = {m[1]: {k: json.loads('"' + v[1:-1].replace("\\'", "'").replace('"', '\\"') + '"') for k, v in re.findall(r"""(\w+): ('(?:[^'\\]|\\.)*'|"[^"]*")""", m[2])} for m in re.finditer(r'^(\w\w): \{\n(.*?)^\},', text, re.S | re.M)}
        self.assertEqual(list(langs), ['en', 'tr', 'de', 'es'])
        for code, words in langs.items():
            self.assertEqual(set(words), set(langs['en']), code)
            for k, v in words.items(): self.assertEqual(sorted(re.findall(r'\{\d\}', v)), sorted(re.findall(r'\{\d\}', langs['en'][k])), f'{code} {k}')
        for f in (S.HERE / 'site').glob('*.html'):
            page = f.read_text('utf-8')
            marked = re.findall(r'data-t="(\w+)"[^>]*>([^<]*)<', page); self.assertGreater(len(marked), 15, f.name)
            for k, v in marked: self.assertEqual(html.unescape(v), langs['en'][k], f'{f.name} {k}')
            for k, v in re.findall(r'data-t(?:a|alt|ph)="(\w+)" [\w-]+="([^"]*)"', page): self.assertEqual(html.unescape(v), langs['en'][k], f'{f.name} {k}')
            for k in re.findall(r'data-td="(\w+)"', page): self.assertIn(k, langs['en'])


if __name__ == '__main__': unittest.main()
