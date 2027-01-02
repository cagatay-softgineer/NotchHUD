'use strict';
// What every page shares: the language, the menu, the release numbers. Plus the small parts of the home, download and
// supported pages. The comparison is in compare.js. Nothing here stores anything or talks to another site.
const $ = id => document.getElementById(id);
const GH = 'https://github.com/cagatay-softgineer/NotchHUD';
const LANGS = Object.keys(WORDS);
const HOME = LANGS.length && (navigator.languages ?? ['en']).map(l => l.slice(0, 2)).find(l => LANGS.includes(l)) || 'en';
// /tr/, /de/ and /es/ are the pages in that language, filled in by the server; the pages at the top are English, or the
// browser's language when it is one of these.
const PATH = (location.pathname.match(/^\/(tr|de|es)\//) ?? [])[1] ?? '';
const SLUG = location.pathname.replace(/^\/(tr|de|es)\//, '/').replace(/^\/|\.html$/g, '').replace(/^index$/, '');
let lang = PATH || HOME;
/** The language a page at that address is in when nothing behind the # says otherwise. */
const natural = l => (l === 'en' ? HOME : l);
const at = (l, slug) => (l === 'en' ? '/' : `/${l}/`) + slug;
const redraw = []; // what a page draws itself, done again when the language changes

const t = (key, ...v) => (WORDS[lang][key] ?? WORDS.en[key] ?? key).replace(/\{(\d)\}/g, (_, i) => v[i]);
const num = (v, d = 0) => v.toLocaleString(lang, { useGrouping: false, minimumFractionDigits: d, maximumFractionDigits: d });

/** An element. Text only ever goes in as text, for names come from strangers. c and w become the CSS variables --c and --w. */
function el(tag, more = {}, ...inside) {
  const e = tag.startsWith('svg:') ? document.createElementNS('http://www.w3.org/2000/svg', tag.slice(4)) : document.createElement(tag);
  for (const [k, v] of Object.entries(more)) {
    if (v == null) continue;
    if (k.startsWith('aria-') || k.startsWith('data-')) e.setAttribute(k, String(v));
    else if (k === 'w' || k === 'c' || k === 'l' || k === 'j' || k === 'h') e.style.setProperty('--' + k, typeof v === 'number' ? v + '%' : v);
    else if (k.startsWith('on')) e.addEventListener(k.slice(2), v);
    else if (k === 'className') e.setAttribute('class', v);
    else if (k in e && typeof e[k] !== 'object' && !tag.startsWith('svg:') && k !== 'list') e[k] = v;
    else if (v !== false) e.setAttribute(k, v === true ? '' : v);
  }
  e.append(...inside.flat().filter(x => x != null && x !== false));
  return e;
}

const args = () => new URLSearchParams(location.hash.slice(1));
const langHash = () => (lang === (PATH || HOME) ? '' : '#l=' + lang);

function translate() {
  document.documentElement.lang = lang;
  $('lang').value = lang;
  for (const e of document.querySelectorAll('[data-t]')) e.textContent = t(e.dataset.t);
  for (const [d, attr] of [['ta', 'aria-label'], ['talt', 'alt'], ['tph', 'placeholder'], ['td', 'content']])
    for (const e of document.querySelectorAll(`[data-${d}]`)) e.setAttribute(attr, t(e.dataset[d]));
  release();
  // Links lead to the pages in the language shown. English for someone whose browser is in another language says so behind the #.
  for (const a of document.querySelectorAll('a[href]')) {
    const m = (a.dataset.href ??= a.getAttribute('href')).match(/^\/(?:(?:tr|de|es)\/)?([\w-]*)(#[\w-]*)?$/);
    if (m) a.setAttribute('href', at(lang, m[1]) + (m[2] || (lang === natural(lang) ? '' : '#l=' + lang)));
  }
  for (const f of redraw) f();
}

// ---------------------------------------------------------------- the newest version, from release.js

function release() {
  const R = window.RELEASE;
  if (!R) return;
  const files = { setup: `NotchHUD-${R.version}-setup.exe`, portable: `NotchHUD-${R.version}-portable.exe`, zip: `NotchHUD-${R.version}-win-x64.zip` };
  const mb = k => t('mb', num(R[k], 1));
  for (const e of document.querySelectorAll('[data-release]')) {
    const k = e.dataset.release;
    if (k === 'version') e.textContent = R.version;
    else if (k === 'installer') e.textContent = t('instLine', num(R.setup, 1), R.version);
    else if (k.endsWith('File')) { const f = k.slice(0, -4); e.textContent = `${files[f]} · ${mb(f)}`; }
    else if (files[k]) e.href = `${GH}/releases/download/v${R.version}/${files[k]}`;
  }
  const line = $('release-line');
  if (line) {
    const day = new Date(R.date + 'T12:00:00').toLocaleDateString(lang, { day: 'numeric', month: 'short', year: 'numeric' });
    line.replaceChildren(t('versionLine', R.version, day) + ' · ', el('a', { href: `${GH}/releases/tag/v${R.version}` }, t('whatsNew')));
  }
}

// ---------------------------------------------------------------- the home page

function home() {
  // Links from before the site had pages, such as a shared comparison, still lead where they meant.
  const h = location.hash.slice(1), q = args();
  const old = { compare: 'compare', all: 'compare', cards: 'compare', processors: 'compare', games: 'compare', support: 'supported', privacy: 'privacy', join: 'download' };
  if (q.has('a') || q.has('b') || q.has('p')) return location.replace('compare#' + h), true;
  if (old[h]) return location.replace(old[h] + langHash()), true;

  const img = $('theme-img'), chips = [...$('themes').querySelectorAll('button')];
  for (const b of chips) b.addEventListener('click', () => {
    for (const c of chips) c.setAttribute('aria-pressed', c === b);
    img.src = `theme-${b.textContent}.webp`; img.alt = b.textContent;
  });
  $('send-link').addEventListener('click', async () => {
    try { await navigator.clipboard.writeText(location.origin + at(lang, '') + langHash()); $('sent').textContent = t('copied'); }
    catch { $('sent').textContent = t('copyBy'); }
  });
}

// ---------------------------------------------------------------- the download page

function download() {
  const steps = [...$('steps').querySelectorAll('button')];
  let at = 1;
  const show = () => steps.forEach((b, i) => {
    b.setAttribute('aria-pressed', i === at);
    if (i !== at) return;
    $('step-img').src = b.dataset.shot; $('step-img').alt = t(`w${i}t`);
    $('step-say').textContent = `${t(`w${i}t`)}: ${t(`w${i}`)}`;
  });
  steps.forEach((b, i) => b.addEventListener('click', () => { at = i; show(); }));
  redraw.push(show);
}

// ---------------------------------------------------------------- the supported page

/** A bar with its number, each part of a page on its own scale. */
function bar(value, top, c) {
  return el('div', { className: 'bar' },
    el('span', { className: 'track' }, el('span', { className: 'fill', w: value ? Math.max(2, value / top * 100) : 0, c })),
    el('span', { className: 'num' }, value ? num(value) : '–'));
}

// What NotchHUD does for each game and app it knows, from support.js, which tools/make-games.py writes.
const KINDS = { Game: 'kindGame', '3D': 'k3d', 'Video editing': 'kVideo', 'Streaming and recording': 'kStream', 'Video converter': 'kEncode', 'Photo and drawing': 'kPhoto', 'Game engine': 'kEngine', CAD: 'kCad', AI: 'kAi', Browser: 'kBrowser', 'Video player': 'kPlayer', 'Calls and chat': 'kCall' };
const NOTES = { 'anti-cheat: read only': 'nAnti', 'every launcher': 'nLaunchers', 'aims for high FPS': 'nFast', 'light on hardware': 'nLight', 'encoder read from the profile in use': 'nObs' };
const support = { show: 'all', find: '', most: 40 };

function supported() {
  const all = window.SUPPORT?.rows ?? [], points = window.SUPPORT?.points ?? [];
  const said = (map, v) => map[v] ? t(map[v]) : v;
  const box = $('list-support'), body = el('div');
  const cards = () => $('points').replaceChildren(...points.map(p => {
    const n = all.filter(r => r.has.includes(p.key)).length;
    return el('div', { className: 'card' }, el('b', {}, num(p.points)), el('span', {}, t('pt_' + p.key)), el('small', {}, t('ptCount', num(n), num(all.length))));
  }));
  const fill = () => {
    const words = support.find.toLowerCase().split(/\s+/).filter(Boolean);
    const rows = all.filter(r => (support.show === 'all' || (support.show === 'apps') === r.app) && words.every(w => `${r.name} ${said(KINDS, r.kind)}`.toLowerCase().includes(w)));
    if (!rows.length) return body.replaceChildren(el('p', { className: 'empty' }, t('noSupport')));
    const yes = (r, k) => el('td', { className: 'v' }, r.has.includes(k) ? el('span', { className: 'yes', 'aria-label': t('yes') }, '✓') : el('span', { 'aria-label': t('no') }, '–'));
    body.replaceChildren(el('div', { className: 'box' }, el('table', {},
      el('thead', {}, el('tr', {}, ...['supName', 'supKind', 'supRate', 'supNeeds', 'supRead', 'supChanged', 'supAdvice'].map((k, i) => el('th', { scope: 'col', className: i >= 3 && i <= 5 ? 'v' : '' }, t(k))))),
      el('tbody', {}, ...rows.slice(0, support.most).map(r => el('tr', {},
        el('th', { scope: 'row' }, r.name, r.notes.length ? el('small', {}, r.notes.map(n => said(NOTES, n)).join(', ')) : null),
        el('td', {}, said(KINDS, r.kind)), el('td', {}, bar(r.rate, 100, r.rate >= 80 ? 'var(--up)' : r.rate >= 55 ? 'var(--accent)' : 'var(--gold)')),
        yes(r, 'needs'), yes(r, 'read'), yes(r, 'changed'),
        el('td', {}, t(!r.app ? 'advPlay' : r.tips ? 'advTips' : 'advChecks'))))))),
      el('div', { className: 'under' }, el('span', {}, t('shownOf', num(Math.min(support.most, rows.length)), num(rows.length))), rows.length > support.most ? el('button', { type: 'button', onclick: () => { support.most += 100; fill(); } }, t('more')) : null));
  };
  const draw = () => {
    cards();
    const shows = ['all', 'games', 'apps'];
    const buttons = shows.map(s => el('button', { type: 'button', 'aria-pressed': s === support.show, onclick: () => { support.show = s; support.most = 40; buttons.forEach((b, i) => b.setAttribute('aria-pressed', shows[i] === s)); fill(); } },
      t({ all: 'supAll', games: 'supGames', apps: 'supApps' }[s]) + ' (' + num(s === 'all' ? all.length : all.filter(r => r.app === (s === 'apps')).length) + ')'));
    box.replaceChildren(el('div', { className: 'tools', role: 'group', 'aria-label': t('supKind') }, ...buttons, el('input', { type: 'search', placeholder: t('supFind'), 'aria-label': t('supFind'), value: support.find, oninput: e => { support.find = e.target.value; support.most = 40; fill(); } })), body);
    fill();
  };
  redraw.push(draw);
}

// ---------------------------------------------------------------- laptops, PCs and motherboards

// From computers.js, which NotchHUD.Tests.exe computers writes. A row: name, kind, support, processor readings (3: depends), and
// what goes into the maker's address for this model, or a whole address.
const PCKINDS = { laptop: 'kLaptop', handheld: 'kHandheld', tablet: 'kTablet', 'all-in-one': 'kAio', 'mini PC': 'kMini', desktop: 'kDesktop', motherboard: 'kBoard' };
const pcs = { brand: '', kind: '', find: '', most: 40 };

function computers() {
  const D = window.COMPUTERS ?? { kinds: [], points: [], brands: [] }, kind = i => t(PCKINDS[D.kinds[i]] ?? '');
  const count = D.brands.reduce((n, b) => n + b.rows.length, 0), mean = b => Math.round(b.rows.reduce((n, r) => n + r[2], 0) / b.rows.length);
  const q = args(); pcs.find = (q.get('q') ?? '').slice(0, 60); pcs.brand = D.brands.find(b => b.name.toLowerCase() === (q.get('b') ?? '').toLowerCase())?.name ?? '';
  const box = $('list-computers'), body = el('div', { 'aria-live': 'polite' });
  const out = (href, text) => el('a', { href, target: '_blank', rel: 'noopener noreferrer' }, text);
  const links = (b, r) => {
    const own = r[4], plain = r[0].replace(/\s*\((MS-)?[0-9A-Z-]+\)$/, '');
    if (own.startsWith('https://')) return [out(own, t('pcDrivers'))];
    if (own) return [out(b.drivers[0] + own + b.drivers[1], t('pcDrivers')), b.manual ? out(b.manual[0] + own + b.manual[1], t('pcManual')) : null];
    return [b.search ? out(b.search + encodeURIComponent(plain), t('pcSearch', b.name)) : out(b.home, t('pcHome', b.name))];
  };
  const cards = () => el('div', { className: 'brands' }, ...D.brands.map(b => el('button', { type: 'button', className: 'card', onclick: () => pick(b.name) },
    el('b', {}, b.name), el('span', {}, t('pcModels', num(b.rows.length))), el('small', {}, t('pcAverage', num(mean(b)))))));
  const fill = () => {
    const words = pcs.find.toLowerCase().split(/\s+/).filter(Boolean), k = D.kinds.indexOf(pcs.kind);
    if (!pcs.brand && !words.length && k < 0) return body.replaceChildren(cards());
    const rows = D.brands.filter(b => !pcs.brand || b.name === pcs.brand).flatMap(b => b.rows.filter(r => (k < 0 || r[1] === k) && words.every(w => `${b.name} ${r[0]}`.toLowerCase().includes(w))).map(r => [b, r]));
    if (!rows.length) return body.replaceChildren(el('p', { className: 'empty' }, t('pcNone')));
    if (words.length || !pcs.brand) rows.sort((x, y) => y[1][2] - x[1][2]);
    const brand = D.brands.find(b => b.name === pcs.brand), direct = rows.filter(([, r]) => r[4]).length;
    body.replaceChildren(el('p', { className: 'note' }, [t('pcModels', num(rows.length)), direct ? t('pcDirect', num(direct)) : ''].filter(Boolean).join(' · '), brand ? ' · ' : null, brand ? out(brand.home, t('pcHome', brand.name)) : null),
      el('div', { className: 'box' }, el('table', {},
        el('thead', {}, el('tr', {}, ...['pcModel', 'supKind', 'supRate', 'pcCpu', 'pcLinks'].map((x, i) => el('th', { scope: 'col', className: i % 2 ? 'x' : '' }, t(x))))),
        el('tbody', {}, ...rows.slice(0, pcs.most).map(([b, r]) => {
          const rate = bar(r[2], 100, r[2] >= 85 ? 'var(--up)' : r[2] >= 65 ? 'var(--accent)' : 'var(--gold)');
          if (r[3] === 3) rate.lastChild.append('+');
          return el('tr', {}, el('th', { scope: 'row' }, r[0], el('small', {}, b.name)), el('td', { className: 'x' }, kind(r[1])), el('td', { title: r[3] === 3 ? t('pcPlus') : null }, rate), el('td', { className: 'x' }, t('pcR' + r[3])), el('td', { className: 'go' }, links(b, r)));
        })))),
      el('div', { className: 'under' }, el('span', {}, t('shownOf', num(Math.min(pcs.most, rows.length)), num(rows.length))), rows.length > pcs.most ? el('button', { type: 'button', onclick: () => { pcs.most += 100; fill(); } }, t('more')) : null));
  };
  let brands;
  const pick = name => { pcs.brand = name; pcs.most = 40; brands.value = name; fill(); brands.focus(); };
  const draw = () => {
    $('points').replaceChildren(...D.points.map(p => el('div', { className: 'card' }, el('b', {}, num(p.points)), el('span', {}, t('pp_' + p.key)), el('small', {}, t('pd_' + p.key)))));
    brands = el('select', { 'aria-label': t('pcBrands'), onchange: e => pick(e.target.value) }, el('option', { value: '' }, `${t('pcAll')} (${num(count)})`), ...D.brands.map(b => el('option', { value: b.name }, `${b.name} (${num(b.rows.length)})`)));
    brands.value = pcs.brand;
    const kinds = el('select', { 'aria-label': t('supKind'), onchange: e => { pcs.kind = e.target.value; pcs.most = 40; fill(); } }, el('option', { value: '' }, t('pcAnyKind')), ...D.kinds.map((x, i) => el('option', { value: x }, kind(i))));
    kinds.value = pcs.kind;
    box.replaceChildren(el('div', { className: 'tools', role: 'group', 'aria-label': t('pcBrands') }, el('input', { type: 'search', placeholder: t('pcFind'), 'aria-label': t('pcFind'), value: pcs.find, oninput: e => { pcs.find = e.target.value; pcs.most = 40; fill(); } }), brands, kinds), body);
    fill();
  };
  redraw.push(draw);
}

// ---------------------------------------------------------------- every page

(function start() {
  const q = args();
  if (LANGS.includes(q.get('l'))) lang = q.get('l');
  const page = document.body.dataset.page;
  if (page === 'index' && home()) return;
  if (page === 'download') download();
  if (page === 'supported') supported();
  if (page === 'computers') computers();
  $('lang').addEventListener('change', e => {
    // Each language has its own address, so search engines and shared links see the same language you do.
    lang = e.target.value;
    const keep = page === 'compare' && window.address ? window.address(natural(lang)) : lang === natural(lang) ? '' : '#l=' + lang;
    location.assign(at(lang, SLUG) + keep);
  });
  const notch = $('notch'), menu = $('menu');
  menu.addEventListener('click', () => {
    const open = notch.classList.toggle('open');
    menu.setAttribute('aria-expanded', open);
    menu.setAttribute('aria-label', t(open ? 'closeMenu' : 'openMenu'));
  });
  if (page !== 'compare') translate(); // compare.js does it once it has read the address
})();
