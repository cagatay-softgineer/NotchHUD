'use strict';
// The comparison: up to eight PCs, worked out in the browser. The server is asked once, for the groups in /v1/site.
// What is compared lives behind the # of the address, which browsers never send to a server.
const PARTS = ['graphics', 'single', 'multi', 'memory', 'drive'];
const WEIGHT = { graphics: .45, single: .22, multi: .15, memory: .12, drive: .06 }; // as in Bench.cs
const OWN = { graphics: 1000, single: 1000, multi: 1000, memory: 1000, drive: 1000, total: 1000 };
const COLORS = ['#4c9aff', '#f08a4b', '#7ee0b8', '#e37bd6', '#f5c542', '#a98bff', '#ff7a7a', '#c4ccd6'];
const MAX = 8;
const EMPTY = { least: 3, pcs: 0, all: {}, gpu: [], cpu: [], games: [], listed: 0, list: [] };
let data = EMPTY, state = 'loading';
let picks = [];           // what was chosen: { kind: 'code', text } | { kind: 'own' } | { kind: 'all' } | { kind: 'parts', gpu, cpu }, each with its colour c
let base = 0, focus = -1, view = 'overview', order = 'total', adding = false, find = '';
const every = { by: 'total', up: false, find: '', most: 25 };
const sort = { gpu: 'graphics', cpu: 'single' }, filter = { gpu: '', cpu: '' };
let game = '';

function total(s) {
  let sum = 0, weight = 0;
  for (const p of PARTS) if (s[p] > 0) { sum += Math.log(s[p]) * WEIGHT[p]; weight += WEIGHT[p]; }
  return weight ? Math.round(Math.exp(sum / weight)) : 0;
}

/** Reads what "Copy my result" puts on the clipboard: the same rules as Friends.cs. */
function read(text) {
  if (!text.trim()) return { why: 'noCode' };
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
    return { scores: s, gpu: clean(a[0]), cpu: clean(a[1]), ram: Number.isInteger(a[2]) ? a[2] : 0, code: `NHB1.${m[1]}.${m[2]}` };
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
const pcsWord = n => t(n === 1 ? 'onePc' : 'nPcs', num(n));
const short = s => String(s).replace(/^(NVIDIA|AMD|Intel(\(R\))?)\s+/i, '').replace(/^GeForce\s+/, '').replace(/^Radeon\s+(?=RX)/, '').replace(/\s+GPU$/, '').replace(/^Core(\(TM\))?\s+/, '');

/** What a choice stands for: { scores, gpu, cpu, ram } or { why }. */
function system(p) {
  if (p.kind === 'own') return { scores: OWN, gpu: 'Radeon RX 570', cpu: 'Ryzen 7 9800X3D', ram: 32, note: t('ownShort') };
  if (p.kind === 'code') return read(p.text);
  if (p.kind === 'all') return data.pcs ? { scores: { ...mids({ scores: data.all }), total: total(mids({ scores: data.all })) }, gpu: t('middleShort'), cpu: pcsWord(data.pcs) } : { why: 'few' };
  const g = data.gpu.find(x => x.name === p.gpu), c = data.cpu.find(x => x.name === p.cpu);
  if (!g && !c) return { why: 'few' };
  const s = {};
  if (g?.scores.graphics) s.graphics = g.scores.graphics.mid;
  if (c) for (const k of ['single', 'multi', 'memory']) if (c.scores[k]) s[k] = c.scores[k].mid;
  if (g && c) { if (data.all.drive) s.drive = data.all.drive.mid; s.total = total(s); }
  return { scores: s, gpu: g?.name ?? t('anyCard'), cpu: c?.name ?? t('anyCpu'), note: t('middleShort') };
}

const id = p => p.kind === 'code' ? read(p.text).code ?? p.text : `${p.kind}|${p.gpu ?? ''}|${p.cpu ?? ''}`;
const has = p => picks.some(x => id(x) === id(p));

/** The PCs on the desk, each with its colour and short names. */
function shown() {
  return picks.map((p, i) => ({ ...system(p), i, c: p.c })).filter(x => x.scores).map(x => ({ ...x, gs: short(x.gpu), cs: short(x.cpu) }));
}

function add(p) {
  if (picks.length >= MAX || has(p)) return false;
  const used = new Set(picks.map(x => x.c));
  picks.push({ ...p, c: COLORS.find(c => !used.has(c)) });
  changed();
  return true;
}
function drop(i) {
  const was = picks[base];
  picks.splice(i, 1);
  base = Math.max(0, picks.indexOf(was));
  focus = -1;
  changed();
}

// ---------------------------------------------------------------- the desk

const svg = body => el('svg:svg', { className: 'i', viewBox: '0 0 24 24', 'aria-hidden': 'true' }, ...body);
const path = d => el('svg:path', { d });
const icons = {
  star: () => svg([path('M12 3l2.7 5.6 6.1.9-4.4 4.3 1 6.1L12 17l-5.4 2.9 1-6.1-4.4-4.3 6.1-.9z')]),
  x: () => svg([path('M6 6l12 12M18 6L6 18')]),
  plus: () => svg([path('M12 5v14M5 12h14')]),
};

function drawDesk() {
  const list = shown(), bp = list.find(x => x.i === base) ?? list[0];
  if (bp) base = bp.i;
  const on = x => (focus === x.i ? 'on' : null);
  const pick = i => () => { focus = focus === i ? -1 : i; drawDesk(); };

  $('slots').replaceChildren(el('span', { 'aria-hidden': 'true' }, ...Array.from({ length: MAX }, (_, i) => el('i', { c: picks[i]?.c }))), t('slots', num(picks.length), num(MAX)));

  const tray = $('tray');
  tray.className = 'tray' + (focus >= 0 ? ' dim' : '');
  tray.replaceChildren(...list.map(x => el('div', { className: 'pc ' + (on(x) ?? ''), c: x.c },
    el('button', { type: 'button', className: 'who', 'aria-pressed': focus === x.i, onclick: pick(x.i) },
      el('i', { className: 'dot' }), el('span', {}, el('b', {}, x.gs), el('small', {}, x.cs + (x.note ? ' · ' + x.note : ''))), el('strong', {}, x.scores.total ? num(x.scores.total) : '–')),
    el('button', { type: 'button', className: 'icon star', 'aria-pressed': base === x.i, 'aria-label': t('makeBase', x.gs), title: t('baseTip'), onclick: () => { base = x.i; changed(); } }, icons.star()),
    el('button', { type: 'button', className: 'icon', 'aria-label': t('takeOut', x.gs), onclick: () => drop(x.i) }, icons.x()))),
    el('button', { type: 'button', className: 'add', 'aria-expanded': adding, 'aria-controls': 'adder', disabled: picks.length >= MAX,
      onclick: () => { adding = !adding; drawAdder(); drawDesk(); if (adding) $('find-shared').focus(); } }, icons.plus(), picks.length >= MAX ? t('eightMost') : t('addPc')));

  $('views').replaceChildren(...[['overview', 'vOverview'], ['parts', 'vParts'], ['gaps', 'vGaps'], ['table', 'vTable']].map(([v, k]) =>
    el('button', { type: 'button', 'aria-pressed': view === v, onclick: () => { view = v; changed(); } }, t(k))));
  $('order').replaceChildren(t('orderLabel'), ...['total', ...PARTS].map(k => el('button', { type: 'button', 'aria-pressed': order === k, onclick: () => { order = k; changed(); } }, t(k === 'total' ? 'total' : k + 'Short'))));
  $('base-name').textContent = bp ? `${bp.gs} · ${bp.cs}` : '–';

  const v = k => x => x.scores[k] ?? 0;
  const ordered = [...list].sort((a, b) => v(order)(b) - v(order)(a));
  const facts = [];
  if (ordered.length && v(order)(ordered[0])) {
    const top = ordered[0];
    facts.push(el('li', { c: top.c }, el('i'), el('b', {}, t('leads', top.gs)), ' ', el('span', {}, order === 'total' ? t('leadsTotal', num(top.scores.total)) : t('leadsPart', t(order + 'Short').toLowerCase(), num(top.scores[order])))));
    if (list.length > 1) {
      let wide = null, ratio = 0;
      for (const k of PARTS) { const vs = list.map(v(k)).filter(Boolean); if (vs.length > 1 && Math.max(...vs) / Math.min(...vs) > ratio) { ratio = Math.max(...vs) / Math.min(...vs); wide = k; } }
      if (wide) facts.push(el('li', {}, el('i'), el('b', {}, t('differsMost', t(wide + 'Short'))), ' ', el('span', {}, t('timesHere', num(ratio, 1)))));
      if (bp.scores.total) facts.push(el('li', { c: bp.c }, el('i'), el('b', {}, t('against', bp.gs)), ' ', el('span', {}, t('fasterSlower', num(list.filter(x => x.scores.total > bp.scores.total).length), num(list.filter(x => x.scores.total && x.scores.total < bp.scores.total).length)))));
    }
  }
  $('facts').replaceChildren(...facts);

  const box = $('view');
  if (!list.length) box.replaceChildren(el('p', { className: 'nothing' }, t(state === 'loading' && picks.length ? 'loading' : 'nothingYet')));
  else box.replaceChildren(({ overview, parts, gaps, table: heat })[view](list, ordered, bp, on, pick));
  $('copy').disabled = !list.length;
}

const pct = (x, y) => Math.round((x / y - 1) * 100);
const signed = n => (n > 0 ? '+' : n < 0 ? '−' : '±') + num(Math.abs(n)) + '%';

function overview(list, ordered, bp, on, pick) {
  const top = Math.max(1, ...list.map(x => x.scores[order] ?? 0));
  const rank = el('ol', { className: 'rank' + (focus >= 0 ? ' dim' : '') }, ...ordered.map((x, n) => {
    const val = x.scores[order], b = bp.scores[order];
    const d = x.i === bp.i ? el('small', { className: 'is-base' }, t('baselineWord')) : val && b ? el('small', { className: val >= b ? 'up' : 'down' }, signed(pct(val, b))) : null;
    return el('li', { className: on(x), c: x.c }, el('button', { type: 'button', onclick: pick(x.i), 'aria-pressed': focus === x.i },
      el('span', { className: 'n' }, num(n + 1)), el('span', { className: 'nm' }, el('b', {}, x.gs), ' ', el('span', {}, x.cs)),
      el('span', { className: 'val' }, el('i', { w: val ? Math.max(3, val / top * 100) : 0 }), el('b', {}, val ? num(val) : '–', d))));
  }));

  // The shape: each axis runs from just under the slowest to the fastest PC here, on a log scale.
  const cx = 180, cy = 170, R = 125, ang = i => (-90 + i * 72) * Math.PI / 180;
  const pt = (i, r) => `${(cx + Math.cos(ang(i)) * R * r).toFixed(1)},${(cy + Math.sin(ang(i)) * R * r).toFixed(1)}`;
  const span = Object.fromEntries(PARTS.map(k => { const vs = list.map(x => x.scores[k]).filter(Boolean).map(Math.log); return [k, [Math.min(...vs), Math.max(...vs)]]; }));
  const scaled = (x, k) => { const s = x.scores[k]; if (!s) return 0.05; const [lo, hi] = span[k]; return hi - lo < 1e-6 ? 0.8 : 0.2 + 0.8 * (Math.log(s) - lo) / (hi - lo); };
  const back = [...list.filter(x => x.i !== focus), ...list.filter(x => x.i === focus)];
  const chart = el('svg:svg', { className: 'radar', viewBox: '0 0 360 340', role: 'img', 'aria-label': t('shapeLabel') },
    ...[0.25, 0.5, 0.75, 1].map(r => el('svg:polygon', { points: PARTS.map((_, i) => pt(i, r)).join(' '), fill: 'none', stroke: '#2a2b33' })),
    ...PARTS.map((k, i) => { const lx = cx + Math.cos(ang(i)) * (R + 18);
      return [el('svg:line', { x1: cx, y1: cy, x2: (cx + Math.cos(ang(i)) * R).toFixed(1), y2: (cy + Math.sin(ang(i)) * R).toFixed(1), stroke: '#2a2b33' }),
        el('svg:text', { x: lx.toFixed(1), y: (cy + Math.sin(ang(i)) * (R + 18) + 4).toFixed(1), 'text-anchor': Math.abs(lx - cx) < 8 ? 'middle' : lx > cx ? 'start' : 'end' }, t(k + 'Short'))]; }).flat(),
    ...back.map(x => el('svg:polygon', { points: PARTS.map((k, i) => pt(i, scaled(x, k))).join(' '), fill: x.c, stroke: x.c, 'stroke-linejoin': 'round',
      'fill-opacity': focus < 0 ? .08 : focus === x.i ? .28 : .02, 'stroke-opacity': focus >= 0 && focus !== x.i ? .25 : 1, 'stroke-width': focus === x.i ? 3 : 2 })));
  return el('div', { className: 'overview' },
    el('div', {}, el('p', { className: 'say' }, t('rankSay', (order === 'total' ? t('total') : t(order + 'Short')).toLowerCase())), rank),
    el('figure', {}, chart, el('figcaption', {}, t('shapeSay'))));
}

function parts(list, ordered, bp, on) {
  return el('div', { className: 'parts' }, ...PARTS.map(k => {
    const rows = [...list].filter(x => x.scores[k]).sort((a, b) => b.scores[k] - a.scores[k]), top = rows[0]?.scores[k] ?? 1;
    return el('div', {}, el('h3', {}, t(k + 'Short')), el('p', { className: 'what' }, t(k + 'About')),
      el('div', { className: 'bars' + (focus >= 0 ? ' dim' : '') }, ...rows.map(x => el('div', { className: on(x), c: x.c, title: `${x.gpu} · ${x.cpu}` },
        el('i', { w: Math.max(2, x.scores[k] / top * 100) }), el('b', {}, num(x.scores[k]))))),
      rows.length ? el('p', { className: 'best' }, t('best'), ' ', el('b', {}, rows[0].gs)) : el('p', { className: 'best' }, '–'));
  }));
}

function gaps(list, ordered, bp, on) {
  const cols = [...PARTS, 'total'];
  return el('div', { className: 'gaps' }, el('p', { className: 'say' }, t('gapSay')), el('div', { className: focus >= 0 ? 'dim' : '' },
    el('div', { className: 'row head', 'aria-hidden': 'true' }, el('span', {}, 'PC'), ...cols.map(k => el('span', {}, k === 'total' ? t('total') : t(k + 'Short')))),
    ...ordered.map(x => el('div', { className: 'row ' + (on(x) ?? '') + (x.i === bp.i ? ' mine' : '') },
      el('span', { className: 'nm' }, el('i', { className: 'dot', c: x.c }), el('span', {}, el('b', {}, x.gs), ' ', el('em', {}, x.cs))),
      ...cols.map(k => {
        const a = x.scores[k], b = bp.scores[k], label = `${k === 'total' ? t('total') : t(k + 'Short')}: `;
        if (x.i === bp.i) return el('span', { className: 'cell' }, el('b', { className: 'is-base' }, k === 'total' ? t('baselineWord') : '·'));
        if (!a || !b) return el('span', { className: 'cell' }, el('b', {}, '–'));
        const n = pct(a, b), w = Math.min(50, Math.abs(n) / 2);
        return el('span', { className: 'cell', title: label + signed(n) }, el('i', { l: n >= 0 ? 50 : 50 - w, w, c: n >= 0 ? '#3f8f75' : '#a0524a' }), el('b', { j: n >= 0 ? 'flex-end' : 'flex-start' }, signed(n)));
      })))));
}

function heat(list, ordered, bp, on) {
  const cols = [...PARTS, 'total'], top = Object.fromEntries(cols.map(k => [k, Math.max(1, ...list.map(x => x.scores[k] ?? 0))]));
  return el('div', {}, el('div', { className: 'box' }, el('table', { className: 'heat' },
    el('thead', {}, el('tr', {}, el('th', { scope: 'col' }, 'PC'), ...cols.map(k => el('th', { scope: 'col', className: 'v' }, k === 'total' ? t('total') : t(k + 'Short'))))),
    el('tbody', { className: focus >= 0 ? 'dim' : '' }, ...ordered.map(x => el('tr', { className: on(x) },
      el('th', { scope: 'row' }, el('span', { className: 'nm' }, el('i', { className: 'dot', c: x.c }), el('span', {}, x.gpu, el('small', {}, x.cpu + (x.ram ? ` · ${num(Math.ceil(x.ram / 2) * 2)} GB` : ''))))),
      ...cols.map(k => { const s = x.scores[k], r = s ? s / top[k] : 0;
        return el('td', { className: r > .999 && list.length > 1 ? 'top' : null }, el('span', { h: (0.04 + 0.30 * r).toFixed(2) }, s ? num(s) : '–')); })))))),
    el('p', { className: 'note' }, t('heatSay')));
}

// ---------------------------------------------------------------- adding a PC

function drawAdder() {
  const box = $('adder');
  box.hidden = !adding;
  if (!adding) return;
  const words = find.toLowerCase().split(/\s+/).filter(Boolean);
  const rows = data.list.filter(r => words.every(w => `${r.gpu} ${r.cpu}`.toLowerCase().includes(w)));
  $('found').replaceChildren(...(rows.length ? rows.slice(0, 60).map(r => { const p = { kind: 'code', text: code(r) }, inIt = has(p);
    return el('button', { type: 'button', disabled: inIt || picks.length >= MAX, onclick: () => { add(p); drawAdder(); } },
      el('span', {}, r.gpu || t('unknown'), ' · ', el('em', {}, r.cpu || t('unknown'))), el('b', {}, num(r.total)), el('i', {}, inIt ? t('inIt') : t('add'))); })
    : [el('p', { className: 'note' }, t(state === 'ready' ? (data.list.length ? 'noPc' : 'noneListed') : state))]));
  $('add-all').disabled = !data.pcs || has({ kind: 'all' });
  $('add-own').disabled = has({ kind: 'own' });
  for (const k of ['gpu', 'cpu']) {
    const s = $('pick-' + k), was = s.value;
    s.replaceChildren(el('option', { value: '' }, data[k].length ? t(k === 'gpu' ? 'anyCard' : 'anyCpu') : t('noneYet')), ...data[k].map(x => el('option', { value: x.name }, `${x.name} (${pcsWord(x.n)})`)));
    s.value = was; if (s.selectedIndex < 0) s.value = '';
    s.disabled = !data[k].length;
  }
  $('add-parts').disabled = !$('pick-gpu').value && !$('pick-cpu').value;
  $('parts-why').textContent = data.gpu.length || data.cpu.length ? '' : t(state === 'ready' ? 'few' : state, num(data.least));
}

function wire() {
  $('find-shared').addEventListener('input', e => { find = e.target.value; drawAdder(); });
  $('paste-add').addEventListener('click', () => {
    const r = read($('paste').value), why = $('paste-why');
    why.classList.toggle('wrong', !!r.why);
    if (r.why) return why.textContent = t(r.why);
    const p = { kind: 'code', text: r.code };
    if (has(p)) { why.textContent = t('already'); return; }
    add(p); $('paste').value = ''; why.textContent = t('added', short(r.gpu)); drawAdder();
  });
  $('add-all').addEventListener('click', () => { add({ kind: 'all' }); drawAdder(); });
  $('add-own').addEventListener('click', () => { add({ kind: 'own' }); drawAdder(); });
  for (const k of ['gpu', 'cpu']) $('pick-' + k).addEventListener('change', () => { $('add-parts').disabled = !$('pick-gpu').value && !$('pick-cpu').value; });
  $('add-parts').addEventListener('click', () => { add({ kind: 'parts', gpu: $('pick-gpu').value, cpu: $('pick-cpu').value }); drawAdder(); });
  $('again').addEventListener('click', () => { picks = []; base = 0; focus = -1; adding = true; changed(); drawAdder(); $('find-shared').focus(); });
  $('copy').addEventListener('click', async () => {
    try { await navigator.clipboard.writeText(location.origin + location.pathname + write()); $('said').textContent = t('copied'); }
    catch { $('said').textContent = t('copyBy'); }
  });
  addEventListener('hashchange', () => { if (parse()) { translate(); drawAdder(); } });
}

// ---------------------------------------------------------------- the lists under the desk

const few = () => el('p', { className: 'empty' }, t(state === 'ready' ? 'few' : state, num(data.least)));
const range = m => m.low != null ? `${num(m.low)}–${num(m.high)}` : '';

function table(rows, unit, first) {
  const top = Math.max(...rows.map(r => r.m.mid)) * 1.02, wide = rows.some(r => r.m.low != null);
  return el('div', { className: 'box' }, el('table', {},
    el('thead', {}, el('tr', {}, el('th', { scope: 'col' }, first), el('th', { scope: 'col', className: 'v' }, t('pcsHead')), el('th', { scope: 'col' }, unit), wide ? el('th', { scope: 'col', className: 'v' }, t('middleHalf')) : null)),
    el('tbody', {}, ...rows.map(r => el('tr', {}, el('th', { scope: 'row' }, r.name), el('td', { className: 'v' }, num(r.m.n)), el('td', {}, bar(r.m.mid, top)), wide ? el('td', { className: 'v' }, range(r.m)) : null)))));
}

function drawAllPcs() {
  const box = $('list-all');
  if (!data.list.length) return box.replaceChildren(el('p', { className: 'empty' }, t(state === 'ready' ? 'noneListed' : state)));
  const body = el('div'), cols = ['gpu', 'cpu', 'ram', 'total', ...PARTS];
  const text = (r, k) => r[k] || t('unknown'), ram = v => v ? Math.ceil(v / 2) * 2 : 0; // Windows keeps a little for itself: 31 is 32
  const fill = () => {
    const words = every.find.toLowerCase().split(/\s+/).filter(Boolean);
    const rows = data.list.filter(r => words.every(w => `${r.gpu} ${r.cpu}`.toLowerCase().includes(w)))
      .sort((x, y) => (every.up ? 1 : -1) * (every.by === 'gpu' || every.by === 'cpu' ? y[every.by].localeCompare(x[every.by], 'en', { numeric: true }) : x[every.by] - y[every.by]) || y.total - x.total);
    if (!rows.length) return body.replaceChildren(el('p', { className: 'empty' }, t('noPc')));
    const label = k => ({ gpu: t('navCards1'), cpu: t('navCpus1'), ram: 'RAM', total: t('total') })[k] ?? t(k + 'Short');
    const head = k => el('th', { scope: 'col', className: k === 'gpu' || k === 'cpu' ? '' : 'v', 'aria-sort': every.by !== k ? 'none' : every.up === (k !== 'gpu' && k !== 'cpu') ? 'ascending' : 'descending' },
      el('button', { type: 'button', 'data-k': k, onclick: () => { every.up = every.by === k && !every.up; every.by = k; fill(); body.querySelector(`[data-k=${k}]`).focus(); } }, label(k)));
    const take = r => { const p = { kind: 'code', text: code(r) }, inIt = has(p);
      return el('button', { type: 'button', className: 'take', 'aria-pressed': inIt, disabled: !inIt && picks.length >= MAX, 'aria-label': t(inIt ? 'takeOut' : 'putIn', short(r.gpu || t('unknown'))),
        onclick: () => { if (inIt) drop(picks.findIndex(x => id(x) === id(p))); else add(p); } }, t(inIt ? 'remove' : 'add')); };
    body.replaceChildren(el('div', { className: 'box' }, el('table', {},
      el('thead', {}, el('tr', {}, ...cols.map(head), el('th', { scope: 'col', className: 'v' }, el('span', { className: 'hide' }, t('deskLabel'))))),
      el('tbody', {}, ...rows.slice(0, every.most).map(r => { const inIt = has({ kind: 'code', text: code(r) }), c = picks.find(x => id(x) === id({ kind: 'code', text: code(r) }))?.c;
        return el('tr', {},
          el('th', { scope: 'row' }, el('span', { className: 'nm' }, el('i', { className: 'dot', c: inIt ? c : '#34353e' }), ' ', text(r, 'gpu'))), el('td', {}, text(r, 'cpu')), el('td', { className: 'v' }, r.ram ? `${num(ram(r.ram))} GB` : '–'),
          ...cols.slice(3).map(k => el('td', { className: k === 'total' ? 'v sum' : 'v' }, r[k] ? num(r[k]) : '–')),
          el('td', { className: 'v' }, take(r))); })))),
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
    body.replaceChildren(rows.length ? table(rows, t('points'), t(kind === 'gpu' ? 'navCards1' : 'navCpus1')) : el('p', { className: 'empty' }, t('noMatch')));
  };
  const buttons = by.map(s => el('button', { type: 'button', onclick: () => { sort[kind] = s; press(); fill(); } }, s === 'total' ? t('total') : t(s + 'Short')));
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
    body.replaceChildren(table([{ name: t('everyone'), m: g.fps }, ...g.cards.map(c => ({ name: c.name, m: c.fps }))], t('fps'), t('navCards1')), ...(g.cards.length ? [] : [el('p', { className: 'note' }, t('noCards', num(data.least)))]));
  };
  const s = el('select', { 'aria-label': t('gamesTitle'), onchange: e => { game = e.target.value; fill(); } }, ...data.games.map(g => el('option', { value: g.name }, `${g.name} (${pcsWord(g.fps.n)})`)));
  if (game) s.value = game;
  box.replaceChildren(el('div', { className: 'tools' }, s), body);
  fill();
}

// ---------------------------------------------------------------- the address

/** What goes behind the #, for a page whose own language is mine. */
function write(mine = PATH || HOME) {
  const q = new URLSearchParams();
  if (lang !== mine) q.set('l', lang);
  for (const p of picks) {
    if (p.kind === 'own' || p.kind === 'all') q.append('p', p.kind);
    else if (p.kind === 'parts') q.append('p', ['parts', p.gpu, p.cpu].join('~'));
    else { const r = read(p.text); if (r.code) q.append('p', r.code.replaceAll('+', '-').replaceAll('/', '_')); }
  }
  if (base) q.set('base', base);
  if (view !== 'overview') q.set('v', view);
  if (order !== 'total') q.set('o', order);
  const s = q.toString();
  return s ? '#' + s : '';
}
window.address = write;

function parse() {
  const q = args();
  if (![...q.keys()].length) return false;
  if (LANGS.includes(q.get('l'))) lang = q.get('l');
  const one = v => v === 'own' || v === 'all' ? { kind: v } : v.startsWith('parts~') ? { kind: 'parts', gpu: v.split('~')[1] ?? '', cpu: v.split('~')[2] ?? '' } : { kind: 'code', text: v.replaceAll('-', '+').replaceAll('_', '/') };
  // p is this page's; a and b are from when the page held two PCs.
  const old = { own: 'own', all: 'all' };
  const list = q.has('p') ? q.getAll('p').map(one) : ['a', 'b'].filter(s => q.get(s)).map(s => q.get(s) === 'parts' ? { kind: 'parts', gpu: q.get(s + 'g') ?? '', cpu: q.get(s + 'c') ?? '' } : old[q.get(s)] ? { kind: q.get(s) } : one(q.get(s)));
  if (q.has('p') || q.has('a') || q.has('b')) {
    picks = [];
    for (const p of list.slice(0, MAX)) if (!has(p) && (p.kind !== 'code' || read(p.text).code)) picks.push({ ...p, c: COLORS[picks.length] });
  }
  base = Math.min(Math.max(0, parseInt(q.get('base') ?? '0', 10) || 0), Math.max(0, picks.length - 1));
  view = ['overview', 'parts', 'gaps', 'table'].includes(q.get('v')) ? q.get('v') : 'overview';
  order = ['total', ...PARTS].includes(q.get('o')) ? q.get('o') : 'total';
  return true;
}

window.changed = function changed() {
  drawDesk();
  if (state === 'ready') drawAllPcs();
  $('said').textContent = '';
  history.replaceState(null, '', location.pathname + write());
};
const changed = window.changed;

redraw.push(() => { drawDesk(); drawAdder(); drawAllPcs(); drawList('gpu'); drawList('cpu'); drawGames(); });
const chosen = () => /(^|[#&])(p|a|b)=/.test(location.hash);
if (!parse() || !chosen()) picks = [{ kind: 'own', c: COLORS[0] }];
wire();
translate();
fetch('/v1/site').then(r => { if (!r.ok) throw r.status; return r.json(); }).then(d => {
  data = { ...EMPTY, ...d }; state = 'ready';
  // Someone who came without a comparison sees the listed PCs next to the reference one.
  if (!chosen() && picks.length === 1 && picks[0].kind === 'own') for (const r of data.list.slice(0, MAX - 1)) picks.push({ kind: 'code', text: code(r), c: COLORS[picks.length] });
}, () => { state = 'unreachable'; }).then(() => { translate(); history.replaceState(null, '', location.pathname + write()); });
