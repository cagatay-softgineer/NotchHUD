"""Collects the names of laptops, PCs and motherboards into tools/computers.tsv.gz.

    python tools/make-computers.py <folder for downloads>
    NotchHUD.Tests.exe computers .          then writes docs/computers, docs/SUPPORTED-COMPUTERS.md and the website's computers.js

Sources:
- linuxhw/DMI (CC BY 4.0): what the firmware of real computers says, in the words Windows passes on. Ends in January 2025.
  Only makers in computers.json are taken: whatever somebody typed into the firmware of their own PC stays out.
- The lists of support pages that ASUS, ROG and Samsung publish (sitemap.xml).
- The firmware service LVFS, msi-ec (MSI laptops), the Linux kernel (laptops that need special care for their sound) and the sensor
  library: the version in use for motherboards whose fans it can name, the newest one for more motherboards.
- NEWER below: models of 2025 and 2026, each seen on a page of its maker.
"""
import collections, gzip, io, json, pathlib, re, subprocess, sys, urllib.request

ROOT = pathlib.Path(__file__).resolve().parent.parent
LHM = 'v0.9.6'

# maker: kind: names
NEWER = {
    'Alienware': {'laptop': ['Alienware 16 Area-51 AA16250', 'Alienware 18 Area-51 AA18250', 'Alienware 16 Aurora AC16250', 'Alienware 16X Aurora AC16251']},
    'Acer': {'laptop': ['Predator Helios 18 AI PH18-I71', 'Predator Helios Neo 16 AI PHN16-I71', 'Predator Helios Neo 18 AI PHN18-I71', 'Predator Helios Neo 16S AI PHN16S-I51', 'Predator Helios Neo 16S AI PHN16S-I71',
                         'Nitro V 16 AI ANV16-I51', 'Nitro V 16 AI ANV16-A71', 'Nitro V 16S AI ANV16S-I51']},
    'Lenovo': {'laptop': ['Legion 5 15IAX11 (83QE)', 'Legion 5 15AGP11 (83Q6)', 'Legion 5 15IPH11 (83RW)', 'Legion 5 15AHP11 (83Q7)', 'Legion 7 15ASH11 (83V9)'], 'handheld': ['Legion Go 8APU1 (83E1)']},
    'Gigabyte': {'laptop': ['AORUS MASTER 16 AM6H', 'AORUS MASTER 18 AM8H', 'AORUS ELITE 16 AE6H', 'GAMING A16 GA65H', 'GAMING A18 GA83H', 'GAMING A18 PRO GA8J', 'AERO X16 EG64H']},
    'HP': {'laptop': ['OMEN MAX 16-ah0000', 'HyperX OMEN MAX 16 (2026)']},
    'Samsung': {'laptop': ['Galaxy Book6 Pro (960XJG)', 'Galaxy Book6 Pro (940XJG)', 'Galaxy Book6 Ultra (960UJG)']},
    'MSI': {'laptop': ['Raider 16 Max HX B2W', 'Raider 16 HX B2W', 'Raider A16 HX B9W', 'Stealth 16 AI B3W'], 'handheld': ['Claw 8 AI+', 'Claw A8', 'Claw 8 EX AI+ CG3EM']},
}

def get(url):
    return urllib.request.urlopen(urllib.request.Request(url, headers={'User-Agent': 'Mozilla/5.0'}), timeout=60).read()

def sources(folder):
    """Downloads what is not there yet."""
    folder.mkdir(parents=True, exist_ok=True)
    dmi = folder / 'dmi'
    if not dmi.exists():
        subprocess.run(['git', 'clone', '-q', '--depth', '1', '--filter=blob:none', '--no-checkout', 'https://github.com/linuxhw/DMI.git', str(dmi)], check=True)
    for name, url in {'lvfs.xml.gz': 'https://cdn.fwupd.org/downloads/firmware.xml.gz', 'msi-ec.c': 'https://raw.githubusercontent.com/MControlSuite/msi-ec/main/msi-ec.c',
                      'lhm.cs': f'https://raw.githubusercontent.com/LibreHardwareMonitor/LibreHardwareMonitor/{LHM}/LibreHardwareMonitorLib/Hardware/Motherboard/Identification.cs',
                      'lhm-new.cs': 'https://raw.githubusercontent.com/LibreHardwareMonitor/LibreHardwareMonitor/master/LibreHardwareMonitorLib/Hardware/Motherboard/Identification.cs',
                      'superio.cs': 'https://raw.githubusercontent.com/LibreHardwareMonitor/LibreHardwareMonitor/master/LibreHardwareMonitorLib/Hardware/Motherboard/SuperIOHardware.cs',
                      'alc269.c': 'https://raw.githubusercontent.com/torvalds/linux/master/sound/hda/codecs/realtek/alc269.c',
                      'acp6x.c': 'https://raw.githubusercontent.com/torvalds/linux/master/sound/soc/amd/yc/acp6x-mach.c',
                      'rog.xml': 'https://rog.asus.com/sitemap/product1.xml', 'samsung.xml': 'https://www.samsung.com/uk/support/sitemap.xml',
                      'asus.xml': 'https://www.asus.com/sitemap.xml'}.items():
        if not (folder / name).exists(): (folder / name).write_bytes(get(url))
    if not (folder / 'asus.txt').exists():
        from concurrent.futures import ThreadPoolExecutor
        maps = sorted(set(re.findall(r'<loc>(https://www\.asus\.com/sitemap/global_Support\d+\.xml)', (folder / 'asus.xml').read_text('utf-8'))))
        with ThreadPoolExecutor(6) as pool: pages = list(pool.map(lambda u: get(u).decode('utf-8', 'replace'), maps))
        (folder / 'asus.txt').write_text('\n'.join(sorted(set(re.findall(r'<loc>([^<]*)', '\n'.join(pages))))), encoding='utf-8')

def reports(folder):
    """One row for each different set of names, with the number of computers that have it."""
    dmi = str(folder / 'dmi')
    tree = subprocess.run(['git', '-C', dmi, '-c', 'core.quotepath=off', 'ls-tree', '-r', 'HEAD'], capture_output=True, check=True).stdout.decode('utf-8')
    path, seen, by_model = {}, collections.Counter(), collections.defaultdict(list)
    for line in tree.splitlines():
        meta, p = line.split('\t', 1); sha = meta.split()[2]; a = p.strip('"').split('/')
        if len(a) < 5 or a[0] in ('Server', 'Firewall', 'System On Chip') or a[1] in ('Apple', 'IBM', 'Google'): continue
        key = (a[0], a[1], a[3]); seen[key] += 1
        if len(by_model[key]) < 2: by_model[key].append(sha); path[sha] = key   # two: one can have empty fields
    want = sorted(path)
    subprocess.run(['git', '-C', dmi, '-c', 'fetch.negotiationAlgorithm=noop', 'fetch', '-q', 'origin', '--no-tags', '--no-write-fetch-head', '--filter=blob:none', '--stdin'],
                   input=('\n'.join(want) + '\n').encode(), check=True)
    out = subprocess.run(['git', '-C', dmi, 'cat-file', '--batch'], input=('\n'.join(want) + '\n').encode(), capture_output=True, check=True).stdout
    def part(text, title):
        m = re.search('^' + title + r'\n((?:\t.*\n?)+)', text, re.M); d = {}
        for x in re.finditer(r'^\t([^\t:][^:]*): (.*)$', m[1] if m else '', re.M): d.setdefault(x[1], re.sub(r'\s+', ' ', x[2]).strip())
        return d
    rows, i = collections.Counter(), 0
    while i < len(out):
        end = out.index(b'\n', i); head = out[i:end].split(); i = end + 1
        if len(head) < 3: continue
        size = int(head[2]); text = out[i:i + size].decode('utf-8', 'replace').replace('\r', ''); i += size + 1
        s, b, c, cpu = (part(text, t) for t in ('System Information', 'Base Board Information', 'Chassis Information', 'Processor Information'))
        # Some PCs have a label with their serial number in place of a name. It is public there, but does not belong in a list.
        for d in (s, b): d.update({k: '' for k, v in d.items() if re.match(r'(1S[0-9A-Z]{12,}|NX[0-9A-Z]{18,})$', v)})
        if not re.match('lenovo', s.get('Manufacturer', ''), re.I): s['Version'] = ''   # only Lenovo puts a name there
        rows[(s.get('Manufacturer', ''), s.get('Product Name', ''), s.get('Version', ''), s.get('Family', ''), b.get('Manufacturer', ''), b.get('Product Name', ''), c.get('Type', ''), cpu.get('Version', ''))] += seen[path[head[0].decode()]]
    return rows

def official(folder):
    """(maker, name, kind, page or '')"""
    out = []
    for u in (folder / 'asus.txt').read_text('utf-8').splitlines():
        m = re.match(r'https://www\.asus\.com/(laptops|displays-desktops|motherboards-components)/([^/]+)/(.*?)/?helpdesk_download/?\?model2Name=(\S+)', u)
        if not m or re.search('hromebook|hromebox|dapter|-Card|ex?pansion', u): continue
        area, group, page, name = m.groups()
        kind = {'laptops': 'laptop', 'motherboards-components': 'motherboard'}.get(area) or {'tower-pcs': 'desktop', 'gaming-tower-pcs': 'desktop', 'mini-pcs': 'mini PC', 'nucs': 'mini PC', 'all-in-one-pcs': 'all-in-one'}.get(group)
        if not kind or kind == 'motherboard' and (group != 'motherboards' or not re.search(r'[HBZQWXA][1-9]\d0|TRX|C[246]\d\d|W\d{3}', name.upper())): continue
        name = re.sub(r'^ASUS-', '', name)
        if re.fullmatch(r'[A-Z]{1,3}\d{3,4}[0-9A-Z]{0,4}', name):   # only the code: the page's address has the name
            title = re.sub(r'^asus-', '', page.split('/')[-1]); title = re.sub(r'-?' + name[:5].lower() + r'[0-9a-z]*$', '', title)
            words = {'tuf': 'TUF', 'rog': 'ROG', 'oled': 'OLED', 'proart': 'ProArt', 'zenbook': 'Zenbook', 'vivobook': 'Vivobook', 'expertbook': 'ExpertBook', 'expertcenter': 'ExpertCenter', 'aio': 'AiO', 'pc': 'PC', 'sff': 'SFF', 'nuc': 'NUC', 'amd': 'AMD', 'gopro': 'GoPro'}
            title = ' '.join(words.get(w, w.upper() if re.search(r'\d', w) else w.capitalize()) for w in title.split('-') if w)
            name = f'{title} {name}'.strip()
        elif kind != 'motherboard': name = name.replace('-', ' ')
        out.append(('ASUS', name, kind, u))
    xml = gzip.decompress((folder / 'lvfs.xml.gz').read_bytes()).decode()
    for c in re.findall(r'<component.*?</component>', xml, re.S):
        d = re.search(r'<developer_name>([^<]*)', c) or re.search(r'<developer[^>]*>\s*<name>([^<]*)', c); n = re.search(r'<name>([^<]*)', c)
        if not (d and n and 'X-System' in c and d[1] in ('Dell', 'HP', 'Lenovo')): continue
        for name in re.split(r'\s*,\s*' + (r'|\s*/\s*' if d[1] == 'Dell' else ''), n[1].strip()):
            name = re.sub(r'\s*-? ?China.*$|\s+(Next Gen )?(AI )?PC( [A-Z]\d\d)?$|\s+[A-Z]\d\d$', '', re.sub(r'\s+', ' ', name)).strip()
            name = re.sub(r'\s+(Notebook|Desktop|Notebook Next Gen|Mobile Workstation|Desktop Next Gen)( AI)?( PC)?$', '', name)
            if len(name) < 6 or re.search(r'\dx\d|/|[Ff]amily|Dock|Thin Client|TPM|coreboot|^D\d|_|^[A-Z]{2}\d+$|Thunderbolt|\bFW\b|ThinkEdge|PRC|\bQT\b', name) or not re.search(r'\d', name): continue
            if d[1] == 'Lenovo' and not re.fullmatch(r'(ThinkPad|ThinkCentre|ThinkStation|Yoga( Pro)?|Legion)( neo)? [A-Z]?\d{1,3}[a-z]{0,2}(-\d\d)?( (Pro|Carbon|Nano|Yoga|2-in-1|Ultra|SFF|Tower|Tiny|Detachable|Extreme|Titanium))* ?(Gen ?\d+|[0-9A-Z]{6,8})?( AMD)?', name): continue
            if d[1] == 'Dell' and re.match(r'(1[3-8]|Pro|Tower|Slim|Micro|Plus)\b', name): name = 'Dell ' + name
            kind = 'all-in-one' if re.search('AIO|All-in-One|M\\d\\da', name) else 'desktop' if re.search('OptiPlex|Tower|Slim|Micro|ThinkCentre|ThinkStation|Desk|Precision (3(2[468]0|431|4[3-6]0|6\\d0)|5[89]\\d0|7(8|9)\\d\\d)|Inspiron 30|Vostro 30|Compact', name) else 'laptop'
            out.append((d[1] if not name.startswith('Alienware') else 'Alienware', name, kind, ''))
    for line in re.findall(r'(?:EMS|IMS|EWS|IWS|IBA|EBA)[0-9.]+",\s*// (.*)', (folder / 'msi-ec.c').read_text('utf-8')):
        first = None
        for name in re.split(r'\s+/\s+', re.sub(r'\((?!E/).*?\)', '', line).strip()):
            name = re.sub(r'\s+', ' ', name).strip().rstrip('*')
            if re.match(r'(Katana|Raider|Stealth|Cyborg|Vector|Titan|Crosshair|Prestige|Modern|Summit|Sword|Pulse|Thin|Creator|Bravo|Alpha|Delta|Venture|Claw|GF|GE|GP|GS|GL)', name) and '/' not in name and re.search(r'[A-D]?\d{1,2}[A-Z]{1,6}$', name):
                out.append(('MSI', name, 'laptop', ''))
    out += rog(folder) + samsung(folder) + boards(folder) + kernel(folder)
    for maker, kinds in NEWER.items():
        for kind, names in kinds.items(): out += [(maker, n, kind, '') for n in names]
    return sorted(set(out))

BOARD = r'(?<![A-Z0-9])(X299|[HBZQW][1-8][1-9]0|[ABX]3[2-7]0|[ABX][4-8][1-7]0|T?RX[45]0|WRX[89]0|C[246]\d\d|W\d{3})(?![0-9])'  # chipsets from 2016 on

def rog(folder):
    """ROG has a website of its own. The address holds the name: rog-strix-scar-18-2025."""
    out, all_ = [], set(re.findall(r'<loc>([^<]*)', (folder / 'rog.xml').read_text('utf-8')))
    kinds = {'laptops': 'laptop', 'gaming-handhelds': 'handheld', 'motherboards': 'motherboard', 'desktops': 'desktop'}
    for u in sorted(all_):
        m = re.fullmatch(r'https://rog\.asus\.com/([a-z-]+)/([^/]+)/([^/]+)/', u)
        if not m or m[1] not in kinds or re.search('mini-pc|case|accessor|controller|charg|sleeve|card$', u) and m[1] != 'desktops': continue
        slug = re.sub(r'-(series|model|spec)$', '', m[3]); slug = re.sub(r'^(20\d\d)-(.*)$', r'\2-\1', slug)
        words = {'rog': 'ROG', 'scar': 'SCAR', 'wifi': 'WIFI', 'nuc': 'NUC', 'x3d': 'X3D', 'btf': 'BTF', 'gt': 'GT', 'pc': 'PC', 'acrnm': 'ACRNM', 'ii': 'II', 'iii': 'III', 'xbox': 'Xbox'}
        board = m[1] == 'motherboards'
        name = ' '.join(words.get(w, w.upper() if board or re.search(r'\d', w) else w.capitalize()) for w in slug.split('-') if w)
        if board and not re.search(BOARD, name) or not name.startswith('ROG'): continue
        kind = 'mini PC' if 'NUC' in name or m[2] == 'mini-pc' else kinds[m[1]]
        out.append(('ASUS', name, kind, u + 'helpdesk/' if u + 'helpdesk/' in all_ else ''))
    return out

def samsung(folder):
    """NP750XHD-KD3UK: what comes after the dash is the colour and the country. Codes of letters only after the number are from 2020 on."""
    first = {}
    for u, code in re.findall(r'<loc>(https://www\.samsung\.com/uk/support/model/NP(\d{3}[A-Z]{3})-[^<]*)', (folder / 'samsung.xml').read_text('utf-8')): first.setdefault(code, u)
    return [('Samsung', 'NP' + code, 'laptop', u) for code, u in sorted(first.items())]

def boards(folder):
    """Motherboards the newest sensor library knows, by the names their firmware gives."""
    maker, now = {}, None
    for line in (folder / 'superio.cs').read_text('utf-8-sig').splitlines():
        if m := re.search(r'case Manufacturer\.(\w+)(?: when model == Model\.(\w+))?', line):
            if m[2]: maker[m[2]] = m[1]
            else: now = m[1]
            continue
        for x in re.findall(r'case Model\.(\w+)', line): maker.setdefault(x, now)
    ours = {'ASUS', 'ASRock', 'Gigabyte', 'MSI', 'Biostar', 'EVGA', 'Supermicro'}
    found = re.findall(r'name\.Equals\("([^"]+)"[^\n]*\n\s*return Model\.(\w+);', (folder / 'lhm-new.cs').read_text('utf-8-sig'))
    return [(maker[model], name, 'motherboard', '') for name, model in found if maker.get(model) in ours and re.search(BOARD, name.upper())]

def kernel(folder):
    """Names from the Linux kernel. It mixes in code names and laptops of every age, so only forms that are clear and recent count."""
    out = []
    forms = {   # the maker's number in hardware: maker, what a name has to look like
        '0x103c': ('HP', r'(?:HP )?((?:EliteBook|ProBook|ZBook|Elite|Dragonfly|EliteDesk|ProDesk)[A-Za-z0-9 .-]* G(?:[5-9]|1[0-2]|\d[aiq])(?: [A-Za-z0-9 .-]+)?|(?:HP )?2[45]\d (?:\d\d(?:\.\d)? inch )?G(?:[6-9]|1\d)(?: Notebook PC)?|(?:OMEN|Omen|Victus)(?: by HP)?[A-Za-z0-9 ]* \d\d-[a-z]{1,2}\d{3,4}[a-z]*)'),
        '0x1025': ('Acer', r'Acer ((?:Aspire(?! [EVR])|Nitro|Swift|Predator|TravelMate|Spin|Extensa)(?: [A-Za-z]+)? [A-Z]{1,5}\d{1,3}-[4-9]\d[A-Z]?)'),
        '0x144d': ('Samsung', r'Samsung (Galaxy Book[A-Za-z0-9 ]* \(NP\d{3}[A-Z]{3})(?:-[^)]*)?\)'),
        '0x1043': ('ASUS', r'ASUS ((?:(?:ROG|TUF|Zenbook|Vivobook|VivoBook|ExpertBook|ProArt|Strix|Zephyrus)[A-Za-z0-9 ]* )?(?:G[AUVXZ]?[6-9]\d{2}|F[AX][4-9]0[78]|FA[4-6]\d\d|[A-Z]{1,2}\d{4})[A-Z]{1,3})'),
        '0x17aa': ('Lenovo', r'(?:Lenovo )?((?:Legion|Yoga|IdeaPad|ThinkBook|LOQ|Slim)[A-Za-z0-9 +-]* \d\d[A-Z]{3}[A-Z]?\d{1,2})'),
        '0x1558': ('Clevo', r'Clevo ((?:N[HJKLPSV]|P[BCDE]|V|X)\d{2,3}[A-Z0-9_]*)'),
    }
    for vendor, name in re.findall(r'SND_PCI_QUIRK\((0x[0-9a-f]+), 0x[0-9a-f]+, "([^"]+)"', (folder / 'alc269.c').read_text('utf-8')):
        if vendor in forms and (m := re.fullmatch(forms[vendor][1], name.strip())):
            maker, n = forms[vendor][0], m[1]
            out.append((maker, n.replace('(NP', '(') + ')' if maker == 'Samsung' else re.sub(' Notebook PC$', '', n), 'desktop' if 'Desk' in n else 'laptop', ''))
    makers = {'Micro-Star International Co., Ltd.': 'MSI', 'HP': 'HP', 'Alienware': 'Alienware', 'Acer': 'Acer', 'Dell Inc.': 'Dell', 'Razer': 'Razer', 'Micro-Star International': 'MSI'}
    for block in re.findall(r'\.matches = \{(.*?)\}', (folder / 'acp6x.c').read_text('utf-8'), re.S):
        d = dict(re.findall(r'DMI_(\w+), "([^"]+)"', block)); maker = makers.get(d.get('BOARD_VENDOR') or d.get('SYS_VENDOR')); n = d.get('PRODUCT_NAME', '')
        if maker and re.search(r'[A-Za-z]{3,}.*\d', n): out.append((maker, n, 'laptop', ''))
    return out

def main():
    folder = pathlib.Path(sys.argv[1]); sources(folder)
    makers = [re.compile(m['match'], re.I) for m in json.loads((ROOT / 'computers.json').read_text('utf-8'))['makers']]
    ours = lambda name: any(m.search(name) for m in makers)
    rows = [(*k, n) for k, n in reports(folder).items() if ours(k[0]) or not re.search(r'[A-Za-z]{3}', k[0]) or re.match(r'(To be|System|Default|O\.?E\.?M|Not)', k[0], re.I) and ours(k[4])]
    fans = sorted(set(re.findall(r'name\.Equals\("([^"]+)"', (folder / 'lhm.cs').read_text('utf-8-sig'))))
    text = '\n'.join(['report\t' + '\t'.join(str(x).replace('\t', ' ') for x in r) for r in sorted(rows)] + ['official\t' + '\t'.join(r) for r in official(folder)] + ['fans\t' + f for f in fans]) + '\n'
    with open(ROOT / 'tools' / 'computers.tsv.gz', 'wb') as f, gzip.GzipFile(fileobj=f, mode='wb', mtime=0, filename='') as z: z.write(text.encode('utf-8'))
    print(len(rows), 'sets of names from reports,', sum(l.startswith('official') for l in text.splitlines()), 'names from makers,', len(fans), 'boards with named fans,', (ROOT / 'tools' / 'computers.tsv.gz').stat().st_size, 'bytes')

if __name__ == '__main__': main()
