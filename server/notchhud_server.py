"""Collects benchmark results and frame rates that NotchHUD users chose to share, and says how others do.

Only Python's own library, one SQLite file. Run it behind a web server that adds HTTPS:

    python notchhud_server.py --port 8080 --data /data/notchhud.db

What is kept: the hardware's names, the scores, and per game the average FPS. What is not: names, addresses,
IP numbers, times of day. Each PC is known by a random number it made up itself, stored only as a hash. With
that number a PC can delete everything it sent. Nothing is shown about fewer than three PCs.
"""
import argparse, collections, contextlib, hashlib, json, os, re, sqlite3, statistics, threading, time
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from urllib.parse import parse_qs, urlparse

LEAST = 3                      # PCs a group needs before anything about it is told
BODY = 64 * 1024
SCORES = ('single', 'multi', 'memory', 'graphics', 'drive', 'total')
NAME = re.compile(r"^[\w .,:;'&!?()+\-/@™®·°\[\]]{1,80}$")
GOAL_LIMITS = ('GPU', 'CPU', 'Cap', '')

SCHEMA = '''
create table if not exists pcs (id text primary key, day text not null, app text, cpu text not null, gpu text not null, ram integer, single integer, multi integer, memory integer, graphics integer, drive integer, total integer);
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


class Store:
    def __init__(self, path):
        self.path, self.gate = path, threading.Lock()
        with self.open() as c: c.executescript(SCHEMA)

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
            c.execute(f"insert into pcs (id, day, app, cpu, gpu, ram, {', '.join(SCORES)}) values ({', '.join('?' * (6 + len(SCORES)))})", (key, time.strftime('%Y-%m-%d'), pc['app'], pc['cpu'], pc['gpu'], pc['ram'], *(pc[s] for s in SCORES)))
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


def handler(store, proxy):
    writes, reads = Gate(20, 3600), Gate(120, 60)

    class Handler(BaseHTTPRequestHandler):
        server_version, sys_version, protocol_version, timeout = 'NotchHUD', '', 'HTTP/1.1', 15

        def log_message(self, *_): pass  # no addresses in any log

        def who(self):
            return self.headers.get('X-Forwarded-For', '').split(',')[-1].strip() if proxy and self.headers.get('X-Forwarded-For') else self.client_address[0]

        def say(self, code, body=None):
            data = json.dumps(body if body is not None else {}).encode()
            self.send_response(code)
            for k, v in (('Content-Type', 'application/json'), ('Content-Length', str(len(data))), ('X-Content-Type-Options', 'nosniff'), ('Cache-Control', 'no-store')): self.send_header(k, v)
            if code >= 400: self.send_header('Connection', 'close'); self.close_connection = True
            self.end_headers()
            self.wfile.write(data)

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
            q = parse_qs(u.query, max_num_fields=80)
            def work():
                if u.path == '/v1/hello': self.say(200, {'ok': True})
                elif u.path == '/v1/compare': self.say(200, store.compare(name(q.get('cpu', [''])[0], 'cpu'), name(q.get('gpu', [''])[0], 'gpu')))
                elif u.path == '/v1/games': self.say(200, store.games([name(g, 'game') for g in q.get('game', [])], name(q.get('gpu', [''])[0], 'gpu')))
                else: self.say(404, {'error': 'nothing here'})
            self.guard(reads, work)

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
