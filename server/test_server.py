"""python -m unittest server/test_server.py"""
import json, os, pathlib, sys, tempfile, threading, unittest, urllib.error, urllib.parse, urllib.request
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


if __name__ == '__main__': unittest.main()
