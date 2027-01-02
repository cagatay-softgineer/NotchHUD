"""Puts the newest GeForce drivers into computers.json. Run before a release, or any time: every copy of NotchHUD fetches the file once a day.

    python tools/newest-drivers.py            shows what is new and writes it
    python tools/newest-drivers.py --check    only shows it

Asks the lookup behind nvidia.com/drivers for one card of each branch. AMD and Intel offer nothing like it, so for them NotchHUD goes by age.
"""
import datetime, json, pathlib, re, sys, urllib.parse, urllib.request

FILE = pathlib.Path(__file__).resolve().parent.parent / 'computers.json'
LOOKUP = 'https://gfwsl.geforce.com/services_toolkit/services/com/nvidia/services/AjaxDriverService.php?func=DriverManualLookup&osID=135&languageCode=1033&isWHQL=1&dch=1&sort1=0&numberOfResults=1&psfid=1&pfid='
CARDS = [(1066, 1008), (817, 755)]  # RTX 5090 and RTX 4050 Laptop; GTX 1060 and GTX 980: two cards of a branch have to agree

def newest(card):
    d = json.load(urllib.request.urlopen(LOOKUP + str(card), timeout=30))['IDS'][0]['downloadInfo']
    date = datetime.datetime.strptime(urllib.parse.unquote(d['ReleaseDateTime']), '%a %b %d, %Y').strftime('%Y-%m-%d')
    assert re.fullmatch(r'\d{3}\.\d\d', d['Version']), d['Version']
    return d['Version'], date

text = FILE.read_text('utf-8')
entries = json.loads(text)['drivers']
changed = False
for entry, cards in zip(entries, CARDS, strict=True):
    found = {newest(c) for c in cards}
    if len(found) != 1: sys.exit(f"{entry['match']}: the cards disagree, {found}. Look at it by hand.")
    version, date = found.pop()
    print(f"{entry['match']}: {entry['version']} -> {version} ({date})")
    if version != entry['version']:
        text = text.replace(f'"version": "{entry["version"]}", "date": "{entry["date"]}"', f'"version": "{version}", "date": "{date}"'); changed = True
if changed and sys.argv[1:] != ['--check']:
    text = re.sub(r'"updated": "[\d-]+"', f'"updated": "{datetime.date.today()}"', text, count=1)
    json.loads(text); FILE.write_text(text, encoding='utf-8', newline='\n'); print('written')
