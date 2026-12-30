"""Turns the reports of PCs that help improve NotchHUD into a list of what to do.

    ssh <server> docker exec <container> python /app/notchhud_server.py --insights --data /data/notchhud.db > insights.json
    python tools/insights.py insights.json

It compares them with hardware.json and games.json. Reports come from people's own PCs and nobody checks them:
the number of PCs stands next to everything, and what fewer than three say is a hint, not a fact.
"""
import json, pathlib, re, sys

ROOT = pathlib.Path(__file__).resolve().parent.parent
ENOUGH = 3   # PCs before a number is compared with NotchHUD's own
CARD = 85    # strength in games.json of the card whose graphics score is 1000, the Radeon RX 570
LAPTOP = re.compile(r'Laptop|Mobile|Max-Q|\d{3,4}[MS]\b', re.I)


def pcs(n): return f'{n} PC' + ('' if n == 1 else 's')
def fits(pattern, text): return re.search(pattern, text, re.I) is not None


def strength(card, powers):
    """The same as GameList.PowerOf in the app."""
    text = re.sub(r'\s+', ' ', re.sub(r'\((?:R|TM)\)|[®™]', '', card, flags=re.I).replace('-', ' '))
    for p in powers:
        built_in = p.get('builtIn', False)
        if fits(p['match'], card if built_in else text): return p['power'] * (0.8 if not built_in and LAPTOP.search(card) else 1)
    return 0


def study(d, hardware, games):
    """What the reports say should be done, as (heading, lines)."""
    unknown, limits, silent, power, hot, wrong, slow = [], [], [], [], [], [], []
    for kind in ('cpu', 'gpu'):
        for p in d[kind]:
            known = next((e for e in hardware[kind] if any(fits(e['match'], raw) for raw in p['raw'])), None)
            own = next(iter(p['limits']), None)
            if not known: unknown.append(f"{p['raw'][0]}: {pcs(p['n'])}" + (f", reports a limit of {own}°" if own else ''))
            elif own and known.get('limit') and abs(int(own) - known['limit']) >= 3: limits.append(f"{p['name']}: reports {own}°, the list says {known['limit']:g}° ({pcs(p['n'])})")
            elif own and not known.get('limit'): limits.append(f"{p['name']}: reports {own}°, the list has none ({pcs(p['n'])})")
            for sensor, n in p['missing'].items(): silent.append((n / p['n'], f"{p['name']}: no {sensor} on {n} of {pcs(p['n'])}"))
            limit = int(own or 0) or (known or {}).get('limit', 0)
            if p['hot'] and limit and p['hot']['mid'] >= limit - 5: hot.append(f"{p['name']}: reaches {p['hot']['mid']}° in games, its limit is {limit:g}° ({pcs(p['hot']['n'])})")
    for p in d['gpu']:
        if not p['scores']['graphics']: continue
        listed, measured = strength(p['raw'][0], games['power']), p['scores']['graphics'] / 1000 * CARD
        if not listed: power.append((9, f"{p['name']}: not in games.json, the benchmark says about {measured:.0f} ({pcs(p['tested'])})"))
        elif p['tested'] >= ENOUGH and not 0.75 <= measured / listed <= 1.33: power.append((max(measured / listed, listed / measured), f"{p['name']}: games.json says {listed:.0f}, the benchmark about {measured:.0f} ({pcs(p['tested'])})"))
    for key, a in d['alerts'].items():
        if a['made'] >= 10 and a['came'] < a['made'] / 2: wrong.append(f"{key}: came true {a['came']} of {a['made']} times ({pcs(a['pcs'])})")
    for g in sorted(d['games'], key=lambda g: -g['stutters'])[:10]:
        if g['stutters'] >= 3: slow.append(f"{g['name']}: {g['stutters']:g} stutters a minute" + (f", mostly {next(iter(g['causes']))}" if g['causes'] else '') + f" ({pcs(g['n'])})")
    return [('Parts missing from hardware.json', unknown), ('Temperature limits to check in hardware.json', limits), ('Sensors that give nothing', [t for _, t in sorted(silent, reverse=True)]),
            ('Card strengths to check in tools/make-games.py', [t for _, t in sorted(power, reverse=True)]), ('Parts that run close to their limit', hot), ('Warnings that are wrong more often than right', wrong), ('Games that stutter', slow)]


def main():
    sys.stdout.reconfigure(encoding='utf-8')
    d = json.loads(pathlib.Path(sys.argv[1]).read_text('utf-8-sig'))
    read = lambda f: json.loads((ROOT / f).read_text('utf-8'))
    print(f"Reports from {pcs(d['pcs'])}. Versions: {', '.join(f'{k} ({n})' for k, n in d['app'].items()) or 'none'}")
    for title, lines in study(d, read('hardware.json'), read('games.json')):
        print(f'\n{title}'); print('\n'.join('  ' + x for x in lines) or '  nothing')
    print('\nMeasured FPS')
    for g in d['games']:
        print(f"  {g['name']}: {pcs(g['n'])}, {g['hours']} h, held back by " + (', '.join(f'{k} ({n})' for k, n in g['limits'].items()) or 'nothing known'))
        for s in g['setups'][:8]: print(f"      {s['gpu']}, {str(s['w']) + '×' + str(s['h']) if s['w'] else 'unknown resolution'}, {s['quality']} settings: {s['fps']} FPS, 1% low {s['low']} ({pcs(s['n'])})")

    print('\nGames and apps NotchHUD does not know yet')
    print('\n'.join(new(d.get('new', []), read('games.json'))) or '  nothing')


def new(rows, games):
    """What to add to games.json: new names first, then known names whose exe the list misses."""
    by_steam = {g['steam']: g['name'] for g in games['games'] if g.get('steam')}
    names = {g['name'].lower() for g in games['games'] + games['apps']}
    out = []
    for g in rows:
        where = f"Steam {g['steam']}" if g['store'] == 'steam' else 'Epic' if g['store'] == 'epic' else 'by ' + ', '.join(g['publishers'])
        known = by_steam.get(g['steam']) or (g['name'] if g['name'].lower() in names else '')
        what = f'in the list as {known}, add exe' if known else 'new ' + g['kind']
        out.append(f"  {g['name']} ({where}): {what} {', '.join(g['exes'])}; {pcs(g['n'])}, {g['hours']} h, {g['fps']} FPS, 1% low {g['low']}"
                   + (', held back by ' + ', '.join(f'{k} ({n})' for k, n in g['limits'].items()) if g['limits'] else ''))
    return out


if __name__ == '__main__':
    if len(sys.argv) != 2: raise SystemExit(__doc__)
    main()
