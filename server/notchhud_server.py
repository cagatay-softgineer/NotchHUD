"""Collects benchmark results and frame rates that NotchHUD users chose to share, and says how others do.

Only Python's own library, one SQLite file. Run it behind a web server that adds HTTPS:

    python notchhud_server.py --port 8080 --data /data/notchhud.db

What is kept: the hardware's names, the scores, and per game the average FPS. What is not: names, addresses,
IP numbers, times of day. Each PC is known by a random number it made up itself, stored only as a hash. With
that number a PC can delete everything it sent. Nothing is shown about fewer than three PCs, except for PCs whose
owner agreed to be in the public list: their parts, memory size and scores.

The website in site/ shows the groups, rounded, and that list to everybody.

Apart from that, PCs whose owner agreed to help improve NotchHUD send one report each: parts, sensors that give nothing,
scores, a summary for each known game and, if the owner also said yes to that, the store names of games and the
publishers' names of apps NotchHUD does not know yet. A new report takes the place of the last, so there is no record of when
somebody played. Nothing on the website comes from them. For the developer they are added up with

    python notchhud_server.py --insights --data /data/notchhud.db
"""
import argparse, collections, contextlib, hashlib, html, json, os, pathlib, re, sqlite3, statistics, threading, time
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from urllib.parse import parse_qs, urlparse

MONTHS = 24                    # a report nobody renewed is deleted after so many months
LEAST = 3                      # PCs a group needs before anything about it is told
BODY = 64 * 1024
SCORES = ('single', 'multi', 'memory', 'graphics', 'drive', 'total')
NAME = re.compile(r"^[\w .,:;'&!?()+\-/@™®·°\[\]]{1,80}$")
GOAL_LIMITS = ('GPU', 'CPU', 'Cap', '')
# The only words a report may hold besides the names of parts and games, so that nothing else can slip in.
SENSORS = ('cpu temperature', 'cpu clock', 'cpu power', 'gpu temperature', 'gpu load', 'gpu memory', 'gpu clock', 'gpu power')
CAUSES = ('', 'full video memory', 'reading from the disk', 'one CPU core at its limit', 'background apps', 'low system memory', 'throttling', 'the first minutes after loading',
          'background polling (stutters on a timer)', 'Java tidying up its memory', 'a driver holding a core', 'another program using the disk', 'compiling shaders', 'a burst of work in the game itself')
THROTTLES = ('', 'CPU heat', 'GPU heat', 'GPU power limit')
# Games and apps NotchHUD does not know yet: only those a store or a publisher put a name on, never a program somebody made himself.
NEW_KINDS, NEW_STORES = ('game', 'app'), ('steam', 'epic', 'signed')
EXE = re.compile(r'^[\w .+\-()]{1,60}$')
# What a report says about a game: its name there, the least and the most. -1 stands for "not known".
PLAYED = (('w', 0, 16384), ('h', 0, 16384), ('quality', -1, 100), ('sessions', 1, 1000), ('hours', 0, 100_000), ('fps', 1, 2000), ('low', 0, 2000), ('low01', 0, 2000), ('stutters', 0, 6000), ('load', 0, 100),
          ('cputemp', 0, 150), ('gputemp', 0, 150), ('clock', 0, 10_000), ('vram', 0, 1024), ('throttle', 0, 100), ('lowmem', 0, 100))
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
create table if not exists reports (id text primary key, month text not null, app text, windows integer, cpu text not null, gpu text not null, ram integer, vram real, driver text, cpulimit integer, gpulimit integer, missing text not null, single integer, multi integer, memory integer, graphics integer, drive integer, total integer);
create table if not exists reports_games (id text not null references reports(id) on delete cascade, game text not null, held text, cause text, heat text, ''' + ', '.join(f'{n} real' for n, *_ in PLAYED) + ''', primary key (id, game));
create table if not exists reports_new (id text not null references reports(id) on delete cascade, kind text not null, store text not null, steam integer, name text not null, publisher text, exe text not null, sessions integer, hours real, fps real, low real, held text, primary key (id, exe));
create table if not exists reports_alerts (id text not null references reports(id) on delete cascade, alert text not null, made integer, came integer, primary key (id, alert));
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


def check_report(d):
    """The same for a report. Its numbers have names of their own, so one cannot be matched with a shared result."""
    if not isinstance(d, dict): raise Bad('not an object')
    key = d.get('id')
    if not isinstance(key, str) or not re.fullmatch(r'[a-z0-9]{24,64}', key): raise Bad('id')
    b, driver, missing, played, alerts = d.get('bench') or {}, d.get('driver', ''), d.get('missing') or [], d.get('games') or [], d.get('alerts') or {}
    fresh = d.get('new') or []
    if not isinstance(fresh, list) or len(fresh) > 30: raise Bad('new')
    if not isinstance(b, dict): raise Bad('bench')
    if not isinstance(driver, str) or not re.fullmatch(r'[\d.]{0,30}', driver): raise Bad('driver')
    if not isinstance(missing, list) or any(m not in SENSORS for m in missing): raise Bad('missing')
    if not isinstance(played, list) or len(played) > 60: raise Bad('games')
    if not isinstance(alerts, dict) or len(alerts) > 20: raise Bad('alerts')
    pc = {'app': name(d.get('app', '?'), 'app')[:20], 'windows': int(number(d.get('windows', 0), 'windows', 0, 1_000_000)), 'cpu': name(d.get('cpu'), 'cpu'), 'gpu': name(d.get('gpu'), 'gpu'), 'ram': int(number(d.get('ram', 0), 'ram', 0, 4096)),
          'vram': float(number(d.get('vram', 0), 'vram', 0, 1024)), 'driver': driver, 'cpulimit': int(number(d.get('cpulimit', 0), 'cpulimit', 0, 150)), 'gpulimit': int(number(d.get('gpulimit', 0), 'gpulimit', 0, 150)), 'missing': ','.join(sorted(set(missing)))}
    for s in SCORES: pc[s] = int(number(b.get(s, 0), s, 0, 200_000))
    games = {}
    for g in played:
        if not isinstance(g, dict): raise Bad('game')
        words = tuple(g.get(k, '') for k in ('limit', 'cause', 'heat'))
        if words[0] not in GOAL_LIMITS or words[1] not in CAUSES or words[2] not in THROTTLES: raise Bad('words')
        games[name(g.get('game'), 'game')] = (*words, *(float(number(g.get(k, None if k == 'fps' else lo), k, lo, hi)) for k, lo, hi in PLAYED))
    for k, v in alerts.items():
        if not re.fullmatch(r'[a-z]{2,20}', k) or not isinstance(v, list) or len(v) != 2 or any(type(x) is not int or not 0 <= x <= 1_000_000 for x in v): raise Bad('alerts')
    new = {}
    for g in fresh:
        if not isinstance(g, dict) or g.get('kind') not in NEW_KINDS or g.get('store') not in NEW_STORES or g.get('limit', '') not in GOAL_LIMITS: raise Bad('new')
        exe, steam, by = g.get('exe'), g.get('steam', 0), g.get('by', '')
        if not isinstance(exe, str) or not EXE.match(exe) or type(steam) is not int or not 0 <= steam <= 100_000_000: raise Bad('new')
        if (g['store'] == 'signed') != (by != '') or (steam > 0) != (g['store'] == 'steam'): raise Bad('new')
        new[exe.lower()] = (g['kind'], g['store'], steam, name(g.get('name'), 'name'), name(by, 'publisher') if by else '', exe, int(number(g.get('sessions', 1), 'sessions', 1, 1000)),
                            float(number(g.get('hours', 0), 'hours', 0, 100_000)), float(number(g.get('fps', 0), 'fps', 0, 2000)), float(number(g.get('low', 0), 'low', 0, 2000)), g.get('limit', ''))
    return hashlib.sha256(key.encode()).hexdigest(), pc, games, alerts, new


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
            self.tidy(c)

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

    def tidy(self, c):
        y, m = divmod(time.gmtime().tm_year * 12 + time.gmtime().tm_mon - 1 - MONTHS, 12)
        c.execute('delete from reports where month<?', (f'{y:04d}-{m + 1:02d}',))

    def report(self, key, pc, games, alerts, new=None):
        with self.gate, self.open() as c:
            self.tidy(c)
            c.execute('delete from reports where id=?', (key,))
            pc = {'id': key, 'month': time.strftime('%Y-%m', time.gmtime()), **pc}
            c.execute(f"insert into reports ({', '.join(pc)}) values ({', '.join('?' * len(pc))})", tuple(pc.values()))
            # A game the server does not know is left out: its name could say more than was meant.
            c.executemany(f"insert into reports_games values ({', '.join('?' * (5 + len(PLAYED)))})", [(key, g, *v) for g, v in games.items() if g in self.known])
            c.executemany('insert into reports_alerts values (?,?,?,?)', [(key, k, *v) for k, v in alerts.items()])
            # The app sends only programs whose exe it does not know: a known name here means games.json misses that exe.
            c.executemany('insert into reports_new values (?,?,?,?,?,?,?,?,?,?,?,?)', [(key, *v) for v in (new or {}).values()])

    def unreport(self, key):
        with self.gate, self.open() as c: return c.execute('delete from reports where id=?', (hashlib.sha256(key.encode()).hexdigest(),)).rowcount

    def insights(self):
        """The reports added up by part, by game and by warning, each with how many PCs it comes from. Which lines belong to one PC is not in it."""
        def middle(rows, k, step=1):
            v = [r[k] for r in rows if r[k] and r[k] > 0]
            return round(statistics.median(v) / step) * step if v else 0
        def counted(values): return dict(collections.Counter(v for v in values if v).most_common(12))
        with self.open() as c:
            pcs = [dict(r) for r in c.execute('select * from reports')]
            games = [dict(r) for r in c.execute('select g.*, r.cpu, r.gpu from reports_games g join reports r on r.id=g.id')]
            fresh = [dict(r) for r in c.execute('select * from reports_new')]
            alerts = c.execute('select alert, count(*) n, sum(made) made, sum(came) came from reports_alerts group by alert').fetchall()
        of = collections.defaultdict(list)
        for g in games: of[g['id']].append(g)
        out = {'pcs': len(pcs), 'app': counted(r['app'] for r in pcs), 'windows': counted(r['windows'] for r in pcs)}
        for kind, scores in (('cpu', ('single', 'multi', 'memory')), ('gpu', ('graphics',))):
            groups = collections.defaultdict(list)
            for r in pcs: groups[part(r[kind]) or r[kind]].append(r)
            out[kind] = []
            for k, rows in sorted(groups.items(), key=lambda x: (-len(x[1]), x[0])):
                # The hottest game of each PC, so that one who plays much does not count for more.
                hot = sorted(max(t) for r in rows if (t := [g[kind + 'temp'] for g in of[r['id']] if g[kind + 'temp'] > 0]))
                out[kind].append({'name': k, 'raw': sorted({r[kind] for r in rows})[:4], 'n': len(rows), 'limits': counted(r[kind + 'limit'] for r in rows), 'missing': counted(m for r in rows for m in r['missing'].split(',') if m.startswith(kind)),
                                  'hot': {'n': len(hot), 'mid': round(statistics.median(hot)), 'most': round(hot[-1])} if hot else {}, 'scores': {s: middle(rows, s) for s in scores}, 'tested': sum(1 for r in rows if r['total']),
                                  **({'vram': middle(rows, 'vram'), 'drivers': counted(r['driver'] for r in rows)} if kind == 'gpu' else {})})
        groups = collections.defaultdict(list)
        for g in games: groups[g['game']].append(g)
        out['games'] = []
        for k, rows in sorted(groups.items(), key=lambda x: (-len(x[1]), x[0])):
            setups = collections.defaultdict(list)
            for g in rows: setups[part(g['gpu']) or g['gpu'], int(g['w']), int(g['h']), 'unknown' if g['quality'] < 0 else 'low' if g['quality'] < 34 else 'medium' if g['quality'] < 67 else 'high'].append(g)
            out['games'].append({'name': k, 'n': len(rows), 'hours': round(sum(g['hours'] for g in rows)), 'limits': counted(g['held'] for g in rows), 'causes': counted(g['cause'] for g in rows), 'stutters': round(statistics.median(g['stutters'] for g in rows), 1),
                                 'setups': [{'gpu': a, 'w': w, 'h': h, 'quality': q, 'n': len(v), 'fps': middle(v, 'fps'), 'low': middle(v, 'low'), 'load': middle(v, 'load'), 'vram': round(statistics.median(g['vram'] for g in v), 1)} for (a, w, h, q), v in sorted(setups.items(), key=lambda x: (-len(x[1]), x[0]))][:40]})
        groups = collections.defaultdict(list)
        for g in fresh: groups[g['kind'], g['store'], g['steam'] or g['name'].lower()].append(g)
        out['new'] = [{'kind': k[0], 'store': k[1], 'steam': k[2] if k[1] == 'steam' else 0, 'name': collections.Counter(g['name'] for g in rows).most_common(1)[0][0], 'n': len(rows), 'hours': round(sum(g['hours'] for g in rows), 1),
                       'exes': counted(g['exe'] for g in rows), 'publishers': counted(g['publisher'] for g in rows), 'limits': counted(g['held'] for g in rows), 'fps': middle(rows, 'fps'), 'low': middle(rows, 'low')}
                      for k, rows in sorted(groups.items(), key=lambda x: (-len(x[1]), -sum(g['hours'] for g in x[1]), str(x[0][2])))]
        out['alerts'] = {r['alert']: {'pcs': r['n'], 'made': r['made'], 'came': r['came']} for r in alerts}
        return out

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


TYPES = {'.html': 'text/html; charset=utf-8', '.js': 'text/javascript; charset=utf-8', '.css': 'text/css; charset=utf-8', '.png': 'image/png', '.webp': 'image/webp', '.jpg': 'image/jpeg',
         '.txt': 'text/plain; charset=utf-8', '.xml': 'application/xml; charset=utf-8'}
# The website runs its own files and nothing else, and tells nobody where a visitor came from. "no-transform" below
# keeps Cloudflare from adding its visitor statistics to the page.
GUARDS = (('Content-Security-Policy', "default-src 'none'; script-src 'self'; style-src 'self'; img-src 'self'; connect-src 'self'; base-uri 'none'; form-action 'none'; frame-ancestors 'none'"),
          ('Referrer-Policy', 'no-referrer'), ('Cross-Origin-Opener-Policy', 'same-origin'), ('Permissions-Policy', 'camera=(), microphone=(), geolocation=()'))


SITE = 'https://notchhud.dreamywizards.com'
GH = 'https://github.com/cagatay-softgineer/NotchHUD'
LOCALES = {'en': 'en_US', 'tr': 'tr_TR', 'de': 'de_DE', 'es': 'es_ES'}
# What search engines and AI assistants are told a page is, besides its own title and description.
# Files search engines ask for to prove the site is ours (Google Search Console). They hold only their own name.
VERIFY = ('google29b165fe2837219d.html',)
BING = 'C74628BCC487168FED1C4FD66B365C58'  # the same code as in BingSiteAuth.xml, for Bing's meta-tag check
KINDS = {'index': 'WebPage', 'download': 'WebPage', 'features': 'WebPage', 'compare': 'WebApplication', 'supported': 'WebPage', 'computers': 'WebPage', 'privacy': 'WebPage'}


def words(text):
    """The texts of words.js, language by language."""
    return {m[1]: {k: json.loads('"' + v[1:-1].replace("\\'", "'").replace('"', '\\"') + '"') for k, v in re.findall(r"""(\w+): ('(?:[^'\\]|\\.)*'|"[^"]*")""", m[2])}
            for m in re.finditer(r'^(\w\w): \{\n(.*?)^\},', text, re.S | re.M)}


def at(lang, slug):
    """A page's own address: English at the top, the other languages under /tr/, /de/ and /es/."""
    return ('/' if lang == 'en' else f'/{lang}/') + slug


def render(page, slug, lang, W, release, mark):
    """One page in one language. The texts are put in here, so a search engine reads Turkish at /tr/ without running
    any script, and the head says which address is which language and what the page is about."""
    say = lambda k: W[lang].get(k) or W['en'][k]
    esc = lambda v: html.escape(v, True)
    page = re.sub(r'(data-t="(\w+)"[^>]*>)[^<]*<', lambda m: m[1] + html.escape(say(m[2]), False) + '<', page)
    page = re.sub(r'(data-t(?:a|alt|ph)="(\w+)" [\w-]+=")[^"]*"', lambda m: m[1] + esc(say(m[2])) + '"', page)
    page = re.sub(r'content="[^"]*"( data-td="(\w+)")', lambda m: f'content="{esc(say(m[2]))}"' + m[1], page)
    page = page.replace('<html lang="en">', f'<html lang="{lang}">', 1).replace(f'<option value="{lang}">', f'<option value="{lang}" selected>', 1)
    page = re.sub(r'(?<=src=")([\w-]+\.(?:js|css|png|webp|jpg))(?=")|(?<=href=")([\w-]+\.(?:js|css|png|webp|jpg))(?=")', mark, page)
    page = re.sub(r'(?<=href=")(\./|([\w-]+)\.html)(#[\w-]*)?(?=")', lambda m: at(lang, '' if m[2] in (None, 'index') else m[2]) + (m[3] or ''), page)
    title, desc = say(re.search(r'<title data-t="(\w+)"', page)[1]), say(re.search(r'data-td="(\w+)"', page)[1])
    url, name = SITE + at(lang, slug), slug or 'index'
    graph = [{'@type': 'WebSite', '@id': SITE + '/#site', 'name': 'NotchHUD', 'url': SITE + '/', 'inLanguage': list(LOCALES)},
             {'@type': 'SoftwareApplication', '@id': SITE + '/#app', 'name': 'NotchHUD', 'url': SITE + '/', 'description': say('descHome'),
              'applicationCategory': 'UtilitiesApplication', 'applicationSubCategory': 'Game overlay and hardware monitor', 'operatingSystem': 'Windows 10, Windows 11',
              'softwareVersion': release.get('version'), 'datePublished': release.get('date'), 'fileSize': f"{release.get('setup')} MB",
              'downloadUrl': f"{GH}/releases/download/v{release.get('version')}/NotchHUD-{release.get('version')}-setup.exe", 'installUrl': SITE + at(lang, 'download'),
              'offers': {'@type': 'Offer', 'price': '0', 'priceCurrency': 'USD'}, 'isAccessibleForFree': True, 'license': 'https://opensource.org/licenses/MIT',
              'image': SITE + '/icon.png', 'screenshot': [SITE + '/' + p for p in ('cockpit.webp', 'karaoke.webp', 'replay.webp', 'benchmark.webp')],
              'inLanguage': list(LOCALES), 'author': {'@type': 'Person', 'name': 'cagatay-softgineer', 'url': 'https://github.com/cagatay-softgineer'},
              'sameAs': [GH, GH + '/wiki'], 'codeRepository': GH},
             {'@type': KINDS.get(name, 'WebPage'), '@id': url, 'url': url, 'name': title, 'description': desc, 'inLanguage': lang,
              'isPartOf': {'@id': SITE + '/#site'}, 'about': {'@id': SITE + '/#app'}, 'primaryImageOfPage': SITE + '/og.jpg'}]
    if name == 'compare': graph[-1].update({'applicationCategory': 'UtilitiesApplication', 'operatingSystem': 'Any', 'browserRequirements': 'Needs JavaScript', 'offers': {'@type': 'Offer', 'price': '0', 'priceCurrency': 'USD'}})
    if slug: graph.append({'@type': 'BreadcrumbList', 'itemListElement': [{'@type': 'ListItem', 'position': 1, 'name': 'NotchHUD', 'item': SITE + at(lang, '')},
                                                                         {'@type': 'ListItem', 'position': 2, 'name': title, 'item': url}]})
    if (faq := [(say(f'faq{i}q'), say(f'faq{i}a')) for i in range(1, 10) if f'data-t="faq{i}q"' in page]):
        graph.append({'@type': 'FAQPage', '@id': url + '#faq', 'inLanguage': lang, 'mainEntity': [{'@type': 'Question', 'name': q, 'acceptedAnswer': {'@type': 'Answer', 'text': a}} for q, a in faq]})
    data = json.dumps({'@context': 'https://schema.org', '@graph': graph}, ensure_ascii=False).replace('<', '\\u003c')
    head = [f'<link rel="canonical" href="{url}">', *(f'<link rel="alternate" hreflang="{l}" href="{SITE + at(l, slug)}">' for l in LOCALES),
            f'<link rel="alternate" hreflang="x-default" href="{SITE + at("en", slug)}">', '<meta name="robots" content="index, follow, max-image-preview:large">', f'<meta name="msvalidate.01" content="{BING}">',
            '<meta property="og:site_name" content="NotchHUD">', '<meta property="og:type" content="website">', f'<meta property="og:url" content="{url}">',
            f'<meta property="og:title" content="{esc(title)}">', f'<meta property="og:description" content="{esc(desc)}">', f'<meta property="og:locale" content="{LOCALES[lang]}">',
            *(f'<meta property="og:locale:alternate" content="{c}">' for l, c in LOCALES.items() if l != lang),
            f'<meta property="og:image" content="{SITE}/og.jpg">', '<meta property="og:image:width" content="1200">', '<meta property="og:image:height" content="630">',
            f'<meta property="og:image:alt" content="{esc(say("altCockpit"))}">', '<meta name="twitter:card" content="summary_large_image">',
            f'<meta name="twitter:title" content="{esc(title)}">', f'<meta name="twitter:description" content="{esc(desc)}">', f'<meta name="twitter:image" content="{SITE}/og.jpg">',
            '<link rel="apple-touch-icon" href="/icon.png">', '<link rel="alternate" type="text/plain" title="llms.txt" href="/llms.txt">',
            f'<script type="application/ld+json">{data}</script>']
    return page.replace('</head>', '\n'.join(head) + '\n</head>', 1)


def sitemap(slugs, day):
    rows = []
    for slug in slugs:
        for lang in LOCALES:
            alt = ''.join(f'<xhtml:link rel="alternate" hreflang="{l}" href="{SITE + at(l, slug)}"/>' for l in LOCALES)
            rows.append(f'<url><loc>{SITE + at(lang, slug)}</loc>{f"<lastmod>{day}</lastmod>" if day else ""}{alt}<xhtml:link rel="alternate" hreflang="x-default" href="{SITE + at("en", slug)}"/></url>')
    return ('<?xml version="1.0" encoding="UTF-8"?>\n<urlset xmlns="http://www.sitemaps.org/schemas/sitemap/0.9" xmlns:xhtml="http://www.w3.org/1999/xhtml">\n'
            + '\n'.join(rows) + '\n</urlset>\n').encode()


def pages(folder):
    """The website's files, read once. Links to scripts and styles carry their hash, so a new page never meets an old
    script. Each page answers in every language, with and without .html, and index.html at / and /tr/."""
    files = {f.name: f.read_bytes() for f in folder.iterdir() if f.suffix in TYPES} if folder.is_dir() else {}
    def mark(m):
        n = m[1] or m[2]
        return f'/{n}?{hashlib.sha256(files[n]).hexdigest()[:10]}' if n in files and n.endswith(('.js', '.css')) else '/' + n
    out = {'/' + n: (b, TYPES[pathlib.Path(n).suffix]) for n, b in files.items() if not n.endswith('.html') and n != 'security.txt'}
    if 'security.txt' in files: out['/.well-known/security.txt'] = (files['security.txt'], TYPES['.txt'])
    W = words(files.get('words.js', b'').decode().replace('\r\n', '\n')) or {'en': {}}
    rel = files.get('release.js', b'').decode()
    release = {k: v for k, v in re.findall(r"(\w+): '?([\w.-]+)'?", rel)}
    html_files = sorted(n for n in files if n.endswith('.html'))
    for n in html_files:
        slug = '' if n == 'index.html' else n[:-5]
        for lang in [l for l in LOCALES if l in W]:
            b = (render(files[n].decode(), slug, lang, W, release, mark).encode(), TYPES['.html'])
            for p in {at(lang, slug), at(lang, n)}: out[p] = b
    for n in VERIFY: out['/' + n] = (f'google-site-verification: {n}'.encode(), TYPES['.html'])
    if html_files: out['/sitemap.xml'] = (sitemap(['' if n == 'index.html' else n[:-5] for n in html_files], release.get('date')), TYPES['.xml'])
    return out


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
            if u.path in ('/tr', '/de', '/es'): return self.give(301, b'', 'text/plain', 'public, max-age=86400', (('Location', u.path + '/'),))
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
                if self.path == '/v1/results': store.put(*check(self.body()))
                elif self.path == '/v1/reports': store.report(*check_report(self.body()))
                else: return self.say(404, {'error': 'nothing here'})
                self.say(200, {'ok': True})
            self.guard(writes, work)

        def do_DELETE(self):
            def work():
                if self.path not in ('/v1/results', '/v1/reports'): return self.say(404, {'error': 'nothing here'})
                key = self.body().get('id')
                if not isinstance(key, str): raise Bad('id')
                self.say(200, {'deleted': (store.forget if self.path == '/v1/results' else store.unreport)(key)})
            self.guard(writes, work)

    return Handler


def serve(port, data, host='0.0.0.0', proxy=False):
    server = ThreadingHTTPServer((host, port), handler(Store(data), proxy))
    server.daemon_threads = True
    return server


if __name__ == '__main__':
    p = argparse.ArgumentParser()
    p.add_argument('--port', type=int, default=8080); p.add_argument('--host', default='0.0.0.0'); p.add_argument('--data', default='notchhud.db')
    p.add_argument('--insights', action='store_true', help='print the reports added up, as JSON, and stop')
    a = p.parse_args()
    if a.insights:
        print(json.dumps(Store(a.data).insights(), ensure_ascii=True))
        raise SystemExit
    # Behind a proxy the address of the visitor is in a header, which anyone could write otherwise.
    s = serve(a.port, a.data, a.host, os.environ.get('BEHIND_PROXY') == '1')
    print(f'listening on {a.host}:{a.port}', flush=True)
    s.serve_forever()
