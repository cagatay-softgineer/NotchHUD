"""Collects benchmark results and frame rates that NotchHUD users chose to share, and says how others do.

Only Python's own library, one SQLite file. Run it behind a web server that adds HTTPS:

    python notchhud_server.py --port 8080 --data /data/notchhud.db

What is kept: the hardware's names, the scores, and per game the average FPS. What is not: names, addresses,
IP numbers, times of day. Each PC is known by a random number it made up itself, stored only as a hash. With
that number a PC can delete everything it sent. Nothing is shown about fewer than three PCs, except for PCs whose
owner agreed to be in the public list: their parts, memory size and scores.

The website in site/ shows the groups, rounded, and that list to everybody.
"""
import argparse, collections, contextlib, hashlib, json, os, pathlib, re, sqlite3, statistics, threading, time
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from urllib.parse import parse_qs, urlparse

LEAST = 3                      # PCs a group needs before anything about it is told
BODY = 64 * 1024
SCORES = ('single', 'multi', 'memory', 'graphics', 'drive', 'total')
NAME = re.compile(r"^[\w .,:;'&!?()+\-/@™®·°\[\]]{1,80}$")
GOAL_LIMITS = ('GPU', 'CPU', 'Cap', '')
HERE = pathlib.Path(__file__).resolve().parent
WIDE = 5                       # PCs a group needs before the website also shows how far apart they lie
ROWS = 2000                    # PCs the public list holds at most, the fastest first
KEEP = 600                     # seconds the website's numbers stay the same, so that one more PC cannot be watched arriving

# Anyone can send any name, and the website shows names to everybody. So it only shows names built from these words and
# from model numbers, and only games on NotchHUD's own list.
WORDS = set('''amd intel nvidia ati ryzen threadripper athlon epyc radeon geforce quadro titan tesla arc core xeon pentium celeron processor cpu gpu graphics
ai max pro ultra gold silver bronze platinum extreme elite mobile laptop desktop series edition with and hd uhd iris plus vega frontier fury nano wx fx rx gt gtx gts rtx mx
ti super xt xtx xtxt gre le ge hx hs h u x k ks kf f t e s c p v d m q g gb go w oem duo quad i3 i5 i7 i9 m3 m5 m7 r5 r7 r9 ada lovelace generation gen black xp se max+ lite'''.split())
MODEL = re.compile(r'(?:[a-z]{0,2}\d{1,5}[a-mo-qs-z]{0,2}(?:\d[a-z]?\d?)?|\d{1,2}(?:th|nd|rd))\+?', re.I)
MAKES = re.compile(r'\b(?:ryzen|threadripper|athlon|epyc|radeon|geforce|quadro|titan|tesla|arc|core|xeon|pentium|celeron|intel|nvidia|amd|rtx|gtx|firepro)\b', re.I)

SCHEMA = '''
create table if not exists pcs (id text primary key, day text not null, app text, cpu text not null, gpu text not null, ram integer, single integer, multi integer, memory integer, graphics integer, drive integer, total integer, listed integer not null default 0);
create table if not exists games (id text not null references pcs(id) on delete cascade, game text not null, width integer, height integer, fps real not null, low real, held text, hours real, primary key (id, game));
create index if not exists pcs_gpu on pcs(gpu); create index if not exists pcs_cpu on pcs(cpu); create index if not exists games_game on games(game);
'''


class Bad(Exception):
    pass


def name(v, what):
    if not isinstance(v, str) or not NAME.match(v.strip()): raise Bad(f'{what} is not a name')
    return re.sub(r'\s+', ' ', v.strip())


def number(v, what, lo, hi):
    if isinstance(v, bool) or not isinstance(v, (int, float)) or not lo <= v <= hi: raise Bad(f'{what} is out of range')
    return v


def check(d):
    """The parts of a message that are kept. Anything unknown is dropped, anything odd refuses the whole."""
    if not isinstance(d, dict): raise Bad('not an object')
    key = d.get('id')
    if not isinstance(key, str) or not re.fullmatch(r'[a-z0-9]{24,64}', key): raise Bad('id')
    b = d.get('bench') or {}
    if not isinstance(b, dict): raise Bad('bench')
    pc = {'app': name(d.get('app', '?'), 'app')[:20], 'cpu': name(d.get('cpu'), 'cpu'), 'gpu': name(d.get('gpu'), 'gpu'), 'ram': int(number(d.get('ram', 0), 'ram', 0, 4096))}
    pc['listed'] = d.get('list', False)  # versions before 3.0.2 do not ask, so they do not send it
    if not isinstance(pc['listed'], bool): raise Bad('list')
    for s in SCORES: pc[s] = int(number(b.get(s, 0), s, 0, 200_000))
    games = {}
    sent = d.get('games') or []
    if not isinstance(sent, list) or len(sent) > 60: raise Bad('games')
    for g in sent:
        if not isinstance(g, dict): raise Bad('game')
        held = g.get('limit', '')
        if held not in GOAL_LIMITS: raise Bad('limit')
        games[name(g.get('game'), 'game')] = (int(number(g.get('w', 0), 'width', 0, 16384)), int(number(g.get('h', 0), 'height', 0, 16384)), float(number(g.get('fps'), 'fps', 1, 2000)), float(number(g.get('low', 0), 'low', 0, 2000)), held, float(number(g.get('hours', 0), 'hours', 0, 100_000)))
    if not games and not pc['total']: raise Bad('nothing to keep')
    return hashlib.sha256(key.encode()).hexdigest(), pc, games


def spread(values):
    """Where the PCs lie: the middle, the middle half and the middle four fifths."""
    v = sorted(x for x in values if x)
    if len(v) < LEAST: return None
    at = lambda p: v[0] if len(v) == 1 else (lambda k: v[int(k)] + (v[min(int(k) + 1, len(v) - 1)] - v[int(k)]) * (k - int(k)))(p * (len(v) - 1))
    return {'n': len(v), 'p10': round(at(.1), 1), 'p25': round(at(.25), 1), 'p50': round(at(.5), 1), 'p75': round(at(.75), 1), 'p90': round(at(.9), 1)}


def part(v):
    """One spelling for each part, "" for a name that is not one."""
    v = re.sub(r'\((?:r|tm|c)\)|[®™]', ' ', v, flags=re.I)
    v = re.sub(r'@.*$|\bwith radeon.*$|\b(?:\d+|dual|quad|six|eight)-core\b.*$|\bCPU\b|\bprocessor\b|\bSeries\b|^\s*\d+th Gen\b', ' ', v, flags=re.I)
    v = re.sub(r'\s+', ' ', v).strip()
    v = re.sub(r'^(?:AMD|NVIDIA|Intel) (?=(?:Ryzen|Athlon|Radeon|EPYC|GeForce|Quadro|Titan|RTX|GTX|Core|Xeon|Arc|Pentium|Celeron)\b)', '', v, flags=re.I)
    v = re.sub(r'(\d\w*) Graphics$', r'\1', v)
    words = re.split(r'[ /-]', v)
    return v if v and MAKES.search(v) and all(w.lower().strip('().') in WORDS or MODEL.fullmatch(w.strip('()')) for w in words if w) else ''


def known_games():
    try: return {g for g in (HERE / 'games.txt').read_text(encoding='utf-8').split('\n') if g}
    except OSError: return set()


class Store:
    def __init__(self, path):
        self.path, self.gate = path, threading.Lock()
        self.known, self.shown, self.until, self.count = known_games(), b'{}', 0, threading.Lock()
        with self.open() as c:
            c.executescript(SCHEMA)
            if 'listed' not in [r['name'] for r in c.execute('pragma table_info(pcs)')]: c.execute('alter table pcs add column listed integer not null default 0')

    @contextlib.contextmanager
    def open(self):
        c = sqlite3.connect(self.path, timeout=10)
        c.execute('pragma foreign_keys=on'); c.row_factory = sqlite3.Row
        try:
            with c: yield c
        finally: c.close()

    def put(self, key, pc, games):
        with self.gate, self.open() as c:
            # One row for each PC: what is sent again takes the place of the old. Its day is all the time that is kept.
            c.execute('delete from pcs where id=?', (key,))
            c.execute(f"insert into pcs (id, day, app, cpu, gpu, ram, listed, {', '.join(SCORES)}) values ({', '.join('?' * (7 + len(SCORES)))})", (key, time.strftime('%Y-%m-%d'), pc['app'], pc['cpu'], pc['gpu'], pc['ram'], int(pc['listed']), *(pc[s] for s in SCORES)))
            c.executemany('insert into games values (?,?,?,?,?,?,?,?)', [(key, g, *v) for g, v in games.items()])

    def forget(self, key):
        with self.gate, self.open() as c: return c.execute('delete from pcs where id=?', (hashlib.sha256(key.encode()).hexdigest(),)).rowcount

    def compare(self, cpu, gpu):
        with self.open() as c:
            out = {}
            for group, where, args in (('all', '1', ()), ('gpu', 'gpu=?', (gpu,)), ('cpu', 'cpu=?', (cpu,)), ('both', 'cpu=? and gpu=?', (cpu, gpu))):
                rows = c.execute(f"select {', '.join(SCORES)} from pcs where total>0 and {where}", args).fetchall()
                if len(rows) >= LEAST: out[group] = {'n': len(rows), **{s: q for s in SCORES if (q := spread([r[s] for r in rows]))}}
            cards = collections.defaultdict(list)
            for r in c.execute('select gpu, graphics from pcs where graphics>0'): cards[r['gpu']].append(r['graphics'])
            out['cards'] = sorted(({'gpu': g, 'n': len(v), 'graphics': round(statistics.median(v))} for g, v in cards.items() if len(v) >= LEAST), key=lambda x: -x['graphics'])[:60]
            return out

    def games(self, names, gpu):
        out = {}
        with self.open() as c:
            for g in names[:60]:
                rows = c.execute('select p.gpu, g.fps, g.low from games g join pcs p on p.id=g.id where g.game=?', (g,)).fetchall()
                a, s = spread([r['fps'] for r in rows]), spread([r['fps'] for r in rows if r['gpu'] == gpu])
                if a: out[g] = {'all': a, **({'gpu': s} if s else {})}
        return out


    def site(self):
        """What the website shows, as JSON. Counted anew every ten minutes."""
        with self.count:
            if time.monotonic() >= self.until: self.shown, self.until = json.dumps(self.groups(), ensure_ascii=False, separators=(',', ':')).encode(), time.monotonic() + KEEP
            return self.shown

    def groups(self):
        def told(values, step):
            """The middle, and from five PCs on the middle half. Rounded, for with few PCs the middle is somebody's own number."""
            q = spread(values)
            near = lambda x: int(round(x / step) * step)
            return q and {'n': q['n'], 'mid': near(q['p50']), **({'low': near(q['p25']), 'high': near(q['p75'])} if q['n'] >= WIDE else {})}
        def scores(rows): return {s: t for s in SCORES if (t := told([r[s] for r in rows], 10))}
        with self.open() as c:
            pcs = [dict(r) for r in c.execute(f"select id, cpu, gpu, ram, listed, {', '.join(SCORES)} from pcs")]
            played = c.execute('select id, game, fps, low from games').fetchall()
        card = {}
        by = {'gpu': collections.defaultdict(list), 'cpu': collections.defaultdict(list)}
        for r in pcs:
            card[r['id']] = part(r['gpu'])
            if r['total']:
                for kind in by:
                    if p := part(r[kind]): by[kind][p].append(r)
        run = [r for r in pcs if r['total']]
        out = {'least': LEAST, 'pcs': len(run) if len(run) >= LEAST else 0, 'all': scores(run) if len(run) >= LEAST else {}}
        for kind, groups in by.items(): out[kind] = sorted(({'name': k, 'n': len(v), 'scores': scores(v)} for k, v in groups.items() if len(v) >= LEAST), key=lambda x: x['name'])
        # Those who agreed, by their points: no number, no day, and not the order they came in.
        shown = sorted((r for r in run if r['listed']), key=lambda r: (-r['total'], r['gpu'], r['cpu'], r['ram']))
        out['listed'] = len(shown)
        out['list'] = [{'gpu': part(r['gpu']), 'cpu': part(r['cpu']), 'ram': r['ram'], **{s: r[s] for s in SCORES}} for r in shown[:ROWS]]
        games = collections.defaultdict(lambda: collections.defaultdict(list))
        for r in played:
            if r['game'] in self.known: games[r['game']][card.get(r['id'], '')].append(r)
        out['games'] = []
        for g in sorted(games, key=str.lower):
            rows = [r for v in games[g].values() for r in v]
            if not (fps := told([r['fps'] for r in rows], 1)): continue
            cards = [{'name': k, 'fps': told([r['fps'] for r in v], 1), 'low1': told([r['low'] for r in v], 1)} for k, v in games[g].items() if k and len(v) >= LEAST]
            out['games'].append({'name': g, 'fps': fps, 'cards': sorted(cards, key=lambda x: -x['fps']['mid'])})
        return out


class Gate:
    """So many requests from one address in a stretch of time. Addresses are only held in memory, and forgotten."""
    def __init__(self, most, seconds): self.most, self.seconds, self.seen, self.lock = most, seconds, collections.defaultdict(collections.deque), threading.Lock()

    def open(self, who):
        now = time.monotonic()
        with self.lock:
            if len(self.seen) > 20_000: self.seen.clear()
            q = self.seen[who]
            while q and now - q[0] > self.seconds: q.popleft()
            if len(q) >= self.most: return False
            q.append(now)
            return True


TYPES = {'.html': 'text/html; charset=utf-8', '.js': 'text/javascript; charset=utf-8', '.css': 'text/css; charset=utf-8', '.png': 'image/png'}
# The website runs its own files and nothing else, and tells nobody where a visitor came from. "no-transform" below
# keeps Cloudflare from adding its visitor statistics to the page.
GUARDS = (('Content-Security-Policy', "default-src 'none'; script-src 'self'; style-src 'self'; img-src 'self'; connect-src 'self'; base-uri 'none'; form-action 'none'; frame-ancestors 'none'"),
          ('Referrer-Policy', 'no-referrer'), ('Cross-Origin-Opener-Policy', 'same-origin'), ('Permissions-Policy', 'camera=(), microphone=(), geolocation=()'))


def pages(folder):
    """The website's files, read once. Links to its scripts carry their hash, so a new page never meets an old script."""
    files = {f.name: f.read_bytes() for f in folder.iterdir() if f.suffix in TYPES} if folder.is_dir() else {}
    if 'index.html' in files:
        def mark(m): return f'{m[1]}?{hashlib.sha256(files[m[1]]).hexdigest()[:10]}"' if m[1] in files else m[0]
        files['index.html'] = re.sub(r'(?<=")([\w-]+\.(?:js|css))"', mark, files['index.html'].decode()).encode()
        files[''] = files['index.html']
    return {'/' + n: (b, TYPES[pathlib.Path(n or 'index.html').suffix]) for n, b in files.items()}


def handler(store, proxy):
    writes, reads, looks = Gate(20, 3600), Gate(120, 60), Gate(240, 60)
    site = pages(HERE / 'site')

    class Handler(BaseHTTPRequestHandler):
        server_version, sys_version, protocol_version, timeout = 'NotchHUD', '', 'HTTP/1.1', 15

        def log_message(self, *_): pass  # no addresses in any log

        def who(self):
            return self.headers.get('X-Forwarded-For', '').split(',')[-1].strip() if proxy and self.headers.get('X-Forwarded-For') else self.client_address[0]

        def say(self, code, body=None): self.give(code, json.dumps(body if body is not None else {}).encode(), 'application/json', 'no-store')

        def give(self, code, data, kind, keep, more=()):
            self.send_response(code)
            for k, v in (('Content-Type', kind), ('Content-Length', str(len(data))), ('X-Content-Type-Options', 'nosniff'), ('Cache-Control', keep), *more): self.send_header(k, v)
            if code >= 400: self.send_header('Connection', 'close'); self.close_connection = True
            self.end_headers()
            if self.command != 'HEAD': self.wfile.write(data)

        def body(self):
            try: n = int(self.headers.get('Content-Length', ''))
            except ValueError: raise Bad('length')
            if not 0 < n <= BODY: raise Bad('length')
            try: return json.loads(self.rfile.read(n))
            except (ValueError, RecursionError): raise Bad('not JSON')

        def guard(self, gate, work):
            try:
                if not gate.open(self.who()): return self.say(429, {'error': 'too many requests, try again later'})
                work()
            except Bad as e: self.say(400, {'error': str(e)})
            except (ConnectionError, TimeoutError): pass
            except Exception as e:
                print('error:', type(e).__name__, e, flush=True)
                self.say(500, {'error': 'something went wrong here'})

        def do_GET(self):
            u = urlparse(self.path)
            if page := site.get(u.path): return self.guard(looks, lambda: self.give(200, *page, 'no-cache, no-transform' if page[1].startswith('text/html') else 'public, max-age=86400', GUARDS))
            def work():
                try: q = parse_qs(u.query, max_num_fields=80)
                except ValueError: raise Bad('too many fields')
                if u.path == '/v1/hello': self.say(200, {'ok': True})
                elif u.path == '/v1/compare': self.say(200, store.compare(name(q.get('cpu', [''])[0], 'cpu'), name(q.get('gpu', [''])[0], 'gpu')))
                elif u.path == '/v1/games': self.say(200, store.games([name(g, 'game') for g in q.get('game', [])], name(q.get('gpu', [''])[0], 'gpu')))
                elif u.path == '/v1/site': self.give(200, store.site(), 'application/json', 'public, max-age=300')
                else: self.say(404, {'error': 'nothing here'})
            self.guard(reads, work)

        do_HEAD = do_GET

        def do_POST(self):
            def work():
                if self.path != '/v1/results': return self.say(404, {'error': 'nothing here'})
                store.put(*check(self.body()))
                self.say(200, {'ok': True})
            self.guard(writes, work)

        def do_DELETE(self):
            def work():
                if self.path != '/v1/results': return self.say(404, {'error': 'nothing here'})
                key = self.body().get('id')
                if not isinstance(key, str): raise Bad('id')
                self.say(200, {'deleted': store.forget(key)})
            self.guard(writes, work)

    return Handler


def serve(port, data, host='0.0.0.0', proxy=False):
    server = ThreadingHTTPServer((host, port), handler(Store(data), proxy))
    server.daemon_threads = True
    return server


if __name__ == '__main__':
    p = argparse.ArgumentParser()
    p.add_argument('--port', type=int, default=8080); p.add_argument('--host', default='0.0.0.0'); p.add_argument('--data', default='notchhud.db')
    a = p.parse_args()
    # Behind a proxy the address of the visitor is in a header, which anyone could write otherwise.
    s = serve(a.port, a.data, a.host, os.environ.get('BEHIND_PROXY') == '1')
    print(f'listening on {a.host}:{a.port}', flush=True)
    s.serve_forever()
