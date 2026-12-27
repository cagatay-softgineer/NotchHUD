'use strict';
// Everything about a comparison is worked out in the browser. The server is asked once, for the groups in /v1/site.
const $ = id => document.getElementById(id);
const PARTS = ['graphics', 'single', 'multi', 'memory', 'drive'];
const WEIGHT = { graphics: .45, single: .22, multi: .15, memory: .12, drive: .06 }; // as in Bench.cs
const OWN = { graphics: 1000, single: 1000, multi: 1000, memory: 1000, drive: 1000, total: 1000 };
const EMPTY = { least: 3, pcs: 0, all: {}, gpu: [], cpu: [], games: [], listed: 0, list: [] };
let data = EMPTY, state = 'loading', lang = 'en';
const picks = { a: { kind: 'code', text: '' }, b: { kind: 'own' } };
const sort = { gpu: 'graphics', cpu: 'single' }, filter = { gpu: '', cpu: '' };
const every = { by: 'total', up: false, find: '', most: 25 };
let game = '';
const support = { show: 'all', find: '', most: 40 };

const t = (key, ...v) => (WORDS[lang][key] ?? WORDS.en[key]).replace(/\{(\d)\}/g, (_, i) => v[i]);
const num = v => v.toLocaleString(lang, { useGrouping: false });

/** An element. Text only ever goes in as text, for names come from strangers. */
function el(tag, more = {}, ...inside) {
  const e = document.createElement(tag);
  for (const [k, v] of Object.entries(more)) {
    if (k === 'w') e.style.setProperty('--w', v + '%');
    else if (k.startsWith('on')) e.addEventListener(k.slice(2), v);
    else if (k in e && k !== 'list') e[k] = v;
    else e.setAttribute(k, v);
  }
  e.append(...inside.filter(x => x != null));
  return e;
}

function total(s) {
  let sum = 0, weight = 0;
  for (const p of PARTS) if (s[p] > 0) { sum += Math.log(s[p]) * WEIGHT[p]; weight += WEIGHT[p]; }
  return weight ? Math.round(Math.exp(sum / weight)) : 0;
}

/** Reads what "Copy my result" puts on the clipboard: the same rules as Friends.cs. */
function read(text) {
  if (!text.trim()) return { why: '' };
  if (!text.includes('NHB1.')) return { why: 'noCode' };
  const m = /NHB1\.([A-Za-z0-9+/]{20,2000})\.([0-9A-F]{8})(?![0-9A-Fa-f])/.exec(text);
  if (!m) return { why: 'cutCode' };
  try {
    const bytes = Uint8Array.from(atob(m[1].padEnd(Math.ceil(m[1].length / 4) * 4, '=')), c => c.charCodeAt(0));
    let h = 2166136261;
    for (const b of bytes) h = Math.imul(h ^ b, 16777619) >>> 0;
    if (h.toString(16).toUpperCase().padStart(8, '0') !== m[2]) return { why: 'cutCode' };
    const a = JSON.parse(new TextDecoder().decode(bytes));
    const score = i => Number.isInteger(a[i]) && a[i] >= 0 && a[i] <= 100000 ? a[i] : NaN;
    const clean = s => String(s ?? '').replace(/[\p{Cc}\p{Cf}]/gu, '').trim().slice(0, 80);
    if (!Array.isArray(a) || a.length < 12) return { why: 'oldCode' };
    const s = { graphics: score(3), single: score(4), multi: score(5), memory: score(6), drive: score(7) };
    if (Object.values(s).some(Number.isNaN) || !total(s)) return { why: 'oldCode' };
    s.total = total(s);
    return { scores: s, name: `${clean(a[0])} · ${clean(a[1])}`, code: `NHB1.${m[1]}.${m[2]}` };
  } catch { return { why: 'cutCode' }; }
}

/** A listed PC as a code, so that it can be compared and linked like any other. */
function code(r) {
  const body = new TextEncoder().encode(JSON.stringify([r.gpu || t('unknown'), r.cpu || t('unknown'), r.ram, r.graphics, r.single, r.multi, r.memory, r.drive, 0, 0, 0, 0]));
  let h = 2166136261;
  for (const b of body) h = Math.imul(h ^ b, 16777619) >>> 0;
  return `NHB1.${btoa(String.fromCharCode(...body)).replace(/=+$/, '')}.${h.toString(16).toUpperCase().padStart(8, '0')}`;
}

const mids = g => Object.fromEntries(Object.entries(g.scores).map(([k, v]) => [k, v.mid]));
const pcs = n => t(n === 1 ? 'onePc' : 'nPcs', n);

/** What a choice stands for: { scores, name, note } or { why }. */
function system(p) {
  if (p.kind === 'own') return { scores: OWN, name: 'Radeon RX 570 · Ryzen 7 9800X3D' };
  if (p.kind === 'code') return read(p.text);
  if (p.kind === 'all') return data.pcs ? { scores: mids({ scores: data.all }), name: t('middleOf', data.pcs) } : { why: 'few' };
  const g = data.gpu.find(x => x.name === p.gpu), c = data.cpu.find(x => x.name === p.cpu);
  if (!g && !c) return { why: data.gpu.length || data.cpu.length ? '' : 'few' };
  const s = {};
  if (g?.scores.graphics) s.graphics = g.scores.graphics.mid;
  if (c) for (const k of ['single', 'multi', 'memory']) if (c.scores[k]) s[k] = c.scores[k].mid;
  if (g && c) { if (data.all.drive) s.drive = data.all.drive.mid; s.total = total(s); }
  return { scores: s, name: [g?.name, c?.name].filter(Boolean).join(' · '), note: t('builtFrom', [g && `${g.name}: ${pcs(g.n)}`, c && `${c.name}: ${pcs(c.n)}`].filter(Boolean).join(', ')) + (g && c && s.drive ? ' ' + t('driveMiddle') : '') };
}

// ---------------------------------------------------------------- the two choices

function drawPick(side) {
  const p = picks[side], box = $('pick-' + side);
  while (box.children.length > 1) box.lastChild.remove();
  const kinds = [['code', 'kindCode'], ['parts', 'kindParts'], ['all', 'kindAll'], ['own', 'kindOwn']];
  const kind = el('select', { onchange: e => { picks[side] = { kind: e.target.value, text: '', gpu: '', cpu: '' }; drawPick(side); changed(); box.querySelector('select').focus(); } }, ...kinds.map(([v, k]) => el('option', { value: v }, t(k))));
  kind.value = p.kind;
  box.append(el('label', {}, t('whichPc'), kind));
  if (p.kind === 'code') box.append(el('label', {}, t('pasteHere'), el('textarea', { value: p.text, spellcheck: false, placeholder: 'NotchHUD benchmark: … NHB1.…', oninput: e => { p.text = e.target.value; tell(side); changed(); } })));
  if (p.kind === 'parts' && (data.gpu.length || data.cpu.length)) for (const [k, label] of [['gpu', 'navCards1'], ['cpu', 'navCpus1']]) {
    const s = el('select', { onchange: e => { p[k] = e.target.value; tell(side); changed(); } }, el('option', { value: '' }, data[k].length ? t('choose') : t('noneYet')), ...data[k].map(x => el('option', { value: x.name }, `${x.name} (${pcs(x.n)})`)));
    s.value = p[k] ?? '';
    if (s.selectedIndex < 0) s.value = p[k] = '';
    box.append(el('label', {}, t(label), s));
  }
  box.append(el('p', { className: 'tell' }));
  tell(side);
}

function tell(side) {
  const p = picks[side], line = $('pick-' + side).querySelector('.tell'), s = system(p);
  const waiting = s.why === 'few' && state !== 'ready';
  line.classList.toggle('wrong', !!s.why && s.why !== 'few');
  line.textContent = waiting ? t(state) : s.why ? t(s.why, data.least) : s.note ?? (p.kind === 'own' ? t('ownNote') : p.kind === 'code' && s.scores ? s.name : p.kind === 'code' ? t('codeHelp') : '');
}

// ---------------------------------------------------------------- the comparison

function bar(value, top, side, mid) {
  return el('div', { className: 'bar' + (side ? ' ' + side : '') },
    el('span', { className: 'track' }, el('span', { className: 'fill', w: value ? value / top * 100 : 0 }), mid ? el('span', { className: 'mid', w: mid / top * 100 }) : null),
    el('span', { className: 'num' }, value ? num(value) : '–'));
}

const lead = (x, y) => Math.round((Math.max(x, y) / Math.min(x, y) - 1) * 100);
function gap(x, y) {
  if (!x || !y) return '–';
  const d = lead(x, y);
  return d < 2 ? t('even') : `${t(x > y ? 'pcA' : 'pcB')} +${num(d)}%`;
}

function verdict(a, b) {
  if (!a.scores || !b.scores) return t(a.scores || b.scores ? 'needOther' : 'needBoth');
  const both = PARTS.filter(p => a.scores[p] && b.scores[p]);
  if (!both.length) return t('nothingShared');
  const x = a.scores.total, y = b.scores.total, far = both.reduce((m, p) => lead(a.scores[p], b.scores[p]) > lead(a.scores[m], b.scores[m]) ? p : m);
  const d = lead(a.scores[far], b.scores[far]), who = t(a.scores[far] > b.scores[far] ? 'pcA' : 'pcB');
  const first = x && y ? (lead(x, y) < 2 ? t('sameTotal') : t('moreTotal', t(x > y ? 'pcA' : 'pcB'), num(lead(x, y)))) + ' ' : '';
  return first + (d < 2 ? t('noDifference') : t('largest', t(far), who, num(d)));
}

function drawBoard() {
  const a = system(picks.a), b = system(picks.b), all = data.pcs ? data.all : {};
  // Each part has its own scale. On one for all, a fast graphics card would leave nothing to see in the others.
  const top = p => Math.max(1, a.scores?.[p] ?? 0, b.scores?.[p] ?? 0, all[p]?.mid ?? 0) * 1.02;
  const head = (s, side) => el('div', { className: side }, el('b', { className: s.scores?.total ? '' : 'none' }, s.scores?.total ? num(s.scores.total) : '–'), el('span', {}, el('i'), `${t(side === 'a' ? 'pcA' : 'pcB')}${s.scores ? ' · ' + s.name : ''}`));
  $('board').replaceChildren(
    el('div', { className: 'totals' }, head(a, 'a'), head(b, 'b')),
    el('p', { className: 'verdict' }, verdict(a, b)),
    el('table', { className: 'duel' },
      el('thead', {}, el('tr', {}, el('th', { scope: 'col' }, t('part')), el('th', { scope: 'col' }, t('points')), el('th', { scope: 'col', className: 'gap' }, t('ahead')))),
      el('tbody', {}, ...PARTS.map(p => el('tr', {},
        el('th', { scope: 'row' }, t(p), el('small', {}, t(p + 'About'))),
        el('td', { className: 'cell' }, el('div', { className: 'bars' }, bar(a.scores?.[p], top(p), 'a', all[p]?.mid), bar(b.scores?.[p], top(p), 'b', all[p]?.mid))),
        el('td', { className: 'gap' }, gap(a.scores?.[p], b.scores?.[p])))))),
    el('div', { className: 'key' }, el('span', { className: 'a' }, el('i'), t('pcA')), el('span', { className: 'b' }, el('i'), t('pcB')), data.pcs ? el('span', {}, el('i', { className: 'stroke' }), t('middleOf', data.pcs)) : null, el('span', {}, t('ownScale'))));
  $('copy').disabled = !a.scores || !b.scores;
}

// ---------------------------------------------------------------- the lists

const few = () => el('p', { className: 'note' }, t(state === 'ready' ? 'few' : state, data.least));
const range = m => m.low != null ? `${num(m.low)}–${num(m.high)}` : '';

function table(rows, unit, first) {
  const top = Math.max(...rows.map(r => r.m.mid)) * 1.02, wide = rows.some(r => r.m.low != null);
  return el('table', { className: 'rank' },
    el('thead', {}, el('tr', {}, el('th', { scope: 'col' }, first), el('th', { scope: 'col', className: 'n' }, t('pcsHead')), el('th', { scope: 'col' }, unit), wide ? el('th', { scope: 'col', className: 'range' }, t('middleHalf')) : null)),
    el('tbody', {}, ...rows.map(r => el('tr', {}, el('th', { scope: 'row' }, r.name), el('td', { className: 'n' }, num(r.m.n)), el('td', { className: 'cell' }, bar(r.m.mid, top)), wide ? el('td', { className: 'range' }, range(r.m)) : null))));
}

function drawAllPcs() {
  const box = $('list-all');
  if (!data.list.length) return box.replaceChildren(el('p', { className: 'note' }, t(state === 'ready' ? 'noneListed' : state)));
  const body = el('div'), cols = ['gpu', 'cpu', 'ram', 'total', ...PARTS], label = { gpu: 'navCards1', cpu: 'navCpus1', total: 'total' };
  const text = (r, k) => r[k] || t('unknown'), ram = v => v ? Math.ceil(v / 2) * 2 : 0; // Windows keeps a little for itself: 31 is 32
  const fill = () => {
    const words = every.find.toLowerCase().split(/\s+/).filter(Boolean);
    const rows = data.list.filter(r => words.every(w => `${r.gpu} ${r.cpu}`.toLowerCase().includes(w)))
      .sort((x, y) => (every.up ? 1 : -1) * (every.by === 'gpu' || every.by === 'cpu' ? y[every.by].localeCompare(x[every.by], 'en', { numeric: true }) : x[every.by] - y[every.by]) || y.total - x.total);
    if (!rows.length) return body.replaceChildren(el('p', { className: 'note' }, t('noPc')));
    const head = k => el('th', { scope: 'col', className: k === 'gpu' || k === 'cpu' ? '' : 'v', 'aria-sort': every.by !== k ? 'none' : every.up === (k !== 'gpu' && k !== 'cpu') ? 'ascending' : 'descending' },
      el('button', { type: 'button', onclick: () => { every.up = every.by === k && !every.up; every.by = k; fill(); body.querySelector(`[data-k=${k}]`).focus(); }, 'data-k': k }, k === 'ram' ? 'RAM' : k === 'graphics' ? 'GPU' : t(label[k] ?? k)));
    const take = (side, r) => el('button', { type: 'button', className: side, title: t('compareAsPc', side.toUpperCase()), 'aria-label': t('compareAsPc', side.toUpperCase()), onclick: () => { picks[side] = { kind: 'code', text: code(r) }; drawPick(side); changed(); $('board').scrollIntoView({ block: 'center' }); } }, side.toUpperCase());
    body.replaceChildren(el('div', { className: 'wide' }, el('table', { className: 'every' },
      el('thead', {}, el('tr', {}, ...cols.map(head), el('th', { scope: 'col', className: 'v' }, t('compareAs')))),
      el('tbody', {}, ...rows.slice(0, every.most).map(r => el('tr', {},
        el('th', { scope: 'row' }, text(r, 'gpu')), el('td', {}, text(r, 'cpu')), el('td', { className: 'v', 'data-n': 'RAM' }, r.ram ? `${num(ram(r.ram))} GB` : '–'),
        ...cols.slice(3).map(k => el('td', { className: k === 'total' ? 'v sum' : 'v', 'data-n': k === 'graphics' ? 'GPU' : t(k) }, r[k] ? num(r[k]) : '–')),
        el('td', { className: 'v take' }, take('a', r), take('b', r))))))),
      el('div', { className: 'under' }, el('span', {}, t('shownOf', num(Math.min(every.most, rows.length)), num(Math.max(rows.length, words.length ? 0 : data.listed)))), rows.length > every.most ? el('button', { type: 'button', onclick: () => { every.most += 100; fill(); } }, t('more')) : null));
  };
  box.replaceChildren(el('div', { className: 'tools' }, el('input', { type: 'search', placeholder: t('findPc'), 'aria-label': t('findPc'), value: every.find, oninput: e => { every.find = e.target.value; every.most = 25; fill(); } })), body);
  fill();
}

function drawList(kind) {
  const box = $('list-' + kind);
  if (!data[kind].length) return box.replaceChildren(few());
  const by = kind === 'gpu' ? ['graphics', 'total'] : ['single', 'multi', 'memory', 'total'];
  const body = el('div');
  const fill = () => {
    const rows = data[kind].filter(x => x.scores[sort[kind]] && x.name.toLowerCase().includes(filter[kind].trim().toLowerCase())).map(x => ({ name: x.name, m: x.scores[sort[kind]] })).sort((x, y) => y.m.mid - x.m.mid);
    body.replaceChildren(rows.length ? table(rows, t('points'), t(kind === 'gpu' ? 'navCards1' : 'navCpus1')) : el('p', { className: 'note' }, t('noMatch')));
  };
  const buttons = by.map(s => el('button', { type: 'button', onclick: () => { sort[kind] = s; press(); fill(); } }, t(s)));
  const press = () => buttons.forEach((b, i) => b.setAttribute('aria-pressed', by[i] === sort[kind]));
  box.replaceChildren(el('div', { className: 'tools' }, ...buttons, el('input', { type: 'search', placeholder: t('find'), 'aria-label': t('find'), value: filter[kind], oninput: e => { filter[kind] = e.target.value; fill(); } })), body);
  press(); fill();
}

function drawGames() {
  const box = $('list-games');
  if (!data.games.length) return box.replaceChildren(few());
  const body = el('div');
  const fill = () => {
    const g = data.games.find(x => x.name === game) ?? data.games[0];
    body.replaceChildren(table([{ name: t('everyone'), m: g.fps }, ...g.cards.map(c => ({ name: c.name, m: c.fps }))], t('fps'), t('navCards1')), ...(g.cards.length ? [] : [el('p', { className: 'fine' }, t('noCards', data.least))]));
  };
  const s = el('select', { 'aria-label': t('navGames'), onchange: e => { game = e.target.value; fill(); } }, ...data.games.map(g => el('option', { value: g.name }, `${g.name} (${pcs(g.fps.n)})`)));
  if (game) s.value = game;
  box.replaceChildren(el('div', { className: 'tools' }, s), body);
  fill();
}

// What NotchHUD does for each game and app it knows, from support.js, which tools/make-games.py writes.
const KINDS = { Game: 'kindGame', '3D': 'k3d', 'Video editing': 'kVideo', 'Streaming and recording': 'kStream', 'Video converter': 'kEncode', 'Photo and drawing': 'kPhoto', 'Game engine': 'kEngine', CAD: 'kCad', AI: 'kAi', Browser: 'kBrowser', 'Video player': 'kPlayer', 'Calls and chat': 'kCall' };
const NOTES = { 'anti-cheat: read only': 'nAnti', 'every launcher': 'nLaunchers', 'aims for high FPS': 'nFast', 'light on hardware': 'nLight', 'encoder read from the profile in use': 'nObs' };
function drawSupport() {
  const box = $('list-support'), all = window.SUPPORT?.rows ?? [], body = el('div');
  const said = (map, v) => map[v] ? t(map[v]) : v;
  const fill = () => {
    const words = support.find.toLowerCase().split(/\s+/).filter(Boolean);
    const rows = all.filter(r => (support.show === 'all' || (support.show === 'apps') === r.app) && words.every(w => `${r.name} ${said(KINDS, r.kind)}`.toLowerCase().includes(w)));
    if (!rows.length) return body.replaceChildren(el('p', { className: 'note' }, t('noSupport')));
    const yes = (r, k) => el('td', { className: 'v', 'data-n': t({ needs: 'supNeeds', read: 'supRead', changed: 'supChanged' }[k]) }, r.has.includes(k) ? '✓' : '–');
    body.replaceChildren(el('div', { className: 'wide' }, el('table', { className: 'every support' },
      el('thead', {}, el('tr', {}, ...['supName', 'supKind', 'supRate', 'supNeeds', 'supRead', 'supChanged', 'supAdvice'].map((k, i) => el('th', { scope: 'col', className: i >= 3 && i <= 5 ? 'v' : '' }, t(k))))),
      el('tbody', {}, ...rows.slice(0, support.most).map(r => el('tr', {},
        el('th', { scope: 'row' }, r.name, r.notes.length ? el('small', {}, r.notes.map(n => said(NOTES, n)).join(', ')) : null), el('td', { 'data-n': t('supKind') }, said(KINDS, r.kind)), el('td', { className: 'cell', 'data-n': t('supRate') }, bar(r.rate, 100)),
        yes(r, 'needs'), yes(r, 'read'), yes(r, 'changed'),
        el('td', { 'data-n': t('supAdvice') }, t(!r.app ? 'advPlay' : r.tips ? 'advTips' : 'advChecks'))))))),
      el('div', { className: 'under' }, el('span', {}, t('shownOf', num(Math.min(support.most, rows.length)), num(rows.length))), rows.length > support.most ? el('button', { type: 'button', onclick: () => { support.most += 100; fill(); } }, t('more')) : null));
  };
  const shows = ['all', 'games', 'apps'], buttons = shows.map(s => el('button', { type: 'button', onclick: () => { support.show = s; support.most = 40; press(); fill(); } }, t({ all: 'supAll', games: 'supGames', apps: 'supApps' }[s])));
  const press = () => buttons.forEach((b, i) => b.setAttribute('aria-pressed', shows[i] === support.show));
  box.replaceChildren(el('div', { className: 'tools' }, ...buttons, el('input', { type: 'search', placeholder: t('supFind'), 'aria-label': t('supFind'), value: support.find, oninput: e => { support.find = e.target.value; support.most = 40; fill(); } })), body);
  press(); fill();
}

// ---------------------------------------------------------------- the address: everything behind #, which stays in the browser

function write() {
  const q = new URLSearchParams({ l: lang });
  for (const side of ['a', 'b']) {
    const p = picks[side], s = p.kind === 'code' ? read(p.text) : null;
    if (p.kind === 'own' || p.kind === 'all') q.set(side, p.kind);
    else if (s?.code) q.set(side, s.code.replaceAll('+', '-').replaceAll('/', '_'));
    else if (p.kind === 'parts') { q.set(side, 'parts'); if (p.gpu) q.set(side + 'g', p.gpu); if (p.cpu) q.set(side + 'c', p.cpu); }
  }
  return '#' + q;
}

function parse() {
  const q = new URLSearchParams(location.hash.slice(1));
  if (!q.has('l') && !q.has('a') && !q.has('b')) return false;
  if (Object.hasOwn(WORDS, q.get('l') ?? '')) lang = q.get('l');
  for (const side of ['a', 'b']) {
    const v = q.get(side);
    if (v === 'own' || v === 'all') picks[side] = { kind: v };
    else if (v === 'parts') picks[side] = { kind: 'parts', gpu: q.get(side + 'g') ?? '', cpu: q.get(side + 'c') ?? '' };
    else picks[side] = { kind: 'code', text: v ? v.replaceAll('-', '+').replaceAll('_', '/') : '' };
  }
  return true;
}

function changed() {
  drawBoard();
  $('said').textContent = '';
  history.replaceState(null, '', write());
}

function drawAll() {
  document.documentElement.lang = lang;
  document.title = t('pageTitle');
  $('lang').value = lang;
  for (const e of document.querySelectorAll('[data-t]')) e.textContent = t(e.dataset.t);
  drawPick('a'); drawPick('b'); drawBoard(); drawAllPcs(); drawList('gpu'); drawList('cpu'); drawGames(); drawSupport();
}

for (const a of document.querySelectorAll('a[href^="#"]')) a.addEventListener('click', e => {
  // The address belongs to the comparison, so the sections are only scrolled to.
  const to = $(a.getAttribute('href').slice(1));
  e.preventDefault(); to.scrollIntoView(); to.tabIndex = -1; to.focus({ preventScroll: true });
});
$('lang').addEventListener('change', e => { lang = e.target.value; drawAll(); changed(); });
$('copy').addEventListener('click', async () => {
  const link = location.origin + location.pathname + write();
  try { await navigator.clipboard.writeText(link); $('said').textContent = t('copied'); }
  catch { $('said').textContent = t('copyBy'); }
});
addEventListener('hashchange', () => { if (parse()) drawAll(); });

lang = (navigator.languages ?? ['en']).map(l => l.slice(0, 2)).find(l => Object.hasOwn(WORDS, l)) ?? 'en';
parse();
drawAll();
fetch('v1/site').then(r => { if (!r.ok) throw r.status; return r.json(); }).then(d => { data = { ...EMPTY, ...d }; state = 'ready'; }, () => { state = 'unreachable'; }).then(drawAll);
