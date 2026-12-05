// The static board: one HTML file with the report inside it, so it opens from disk or from a CI artifact
// without a server. The page builds its rows with textContent; no value reaches innerHTML.
import { aiSentence } from './ai.mjs';
import { sparkline } from './trend.mjs';

export const GROUPS = [
  ['coverage', 'Coverage', 'Line coverage per .NET assembly (merged Cobertura of unit and functional tests) and of the web (Vitest).'],
  ['mutation', 'Mutation', 'Mutation score per Stryker run: killed and timed-out mutants over all valid ones.'],
  ['code', 'Code', 'Complexity gate offenders, duplication (jscpd) and comment density.'],
  ['slop', 'Anti-slop', 'Findings of the anti-slop tools, read from their machine-readable output.'],
  ['tests', 'Tests', 'Tests declared in the source and the lines that skip one, read the way the change checks read them.'],
  ['dependencies', 'Dependencies', 'Packages with a newer release. Report-only: the count moves when upstream releases, without a commit here.'],
  ['ci', 'CI', 'How long each pipeline step took in its last run, and the CI workflow on main. Report-only: runner speed is noise.'],
  ['ai', 'AI share', 'Commits on main whose message has a Co-Authored-By trailer naming an AI assistant (scripts/health/ai.mjs). Report-only: it says who wrote the changes, not how good they are.'],
  ['dora', 'Delivery (DORA, without deployment)', 'This repository never deploys. A merge or push to main stands for a deployment: frequency counts them (with green CI when GitHub answers), lead time runs from a change\'s first commit to its arrival on main, a failed change is one that a later commit reverts or names in a "Fixes: <sha>" trailer, or whose CI on main is red, and time to restore is how long main stays red. Report-only until there is enough history to set floors.'],
];

const STYLE = `
:root { --bg: #fbfbf9; --fg: #1d1d1b; --muted: #5e5e58; --line: #dcdcd4; --card: #ffffff;
  --ok: #1f6f3f; --better: #145c8a; --worse: #a3241b; --skip: #7a5b00; --report: #5e5e58; }
@media (prefers-color-scheme: dark) {
  :root { --bg: #151614; --fg: #ecece6; --muted: #a8a8a0; --line: #34352f; --card: #1d1e1b;
    --ok: #6fcf97; --better: #7cc0ef; --worse: #ff8a80; --skip: #e6c35c; --report: #a8a8a0; }
}
* { box-sizing: border-box; }
body { margin: 0; background: var(--bg); color: var(--fg); font: 16px/1.5 system-ui, sans-serif; }
main { max-width: 64rem; margin: 0 auto; padding: 1.5rem 1rem 3rem; }
h1 { font-size: 1.6rem; margin: 0 0 .25rem; }
h2 { font-size: 1.15rem; margin: 2rem 0 .25rem; }
p { margin: .25rem 0; }
.muted { color: var(--muted); }
.verdict { font-weight: 600; margin-top: 1rem; }
.verdict.fail, .worse { color: var(--worse); }
.verdict.pass, .ok { color: var(--ok); }
.better { color: var(--better); }
.skip { color: var(--skip); }
.report { color: var(--report); }
ul.failures { padding-left: 1.2rem; color: var(--worse); }
table { width: 100%; border-collapse: collapse; margin-top: .5rem; background: var(--card); }
th, td { text-align: left; padding: .45rem .6rem; border-bottom: 1px solid var(--line); vertical-align: top; }
th { font-size: .8rem; text-transform: uppercase; letter-spacing: .04em; color: var(--muted); }
td.num { font-variant-numeric: tabular-nums; white-space: nowrap; }
.modes { display: flex; flex-wrap: wrap; gap: .5rem; margin: 1rem 0 0; padding: 0; list-style: none; }
.modes li { border: 1px solid var(--line); background: var(--card); border-radius: .5rem; padding: .35rem .7rem; }
.modes b { font-variant-numeric: tabular-nums; }
.mode { font-size: .8rem; white-space: nowrap; }
.gap { color: var(--skip); }
.spark { display: block; overflow: visible; }
.spark-line { fill: none; stroke: var(--fg); stroke-width: 1.5; }
.spark-floor { fill: none; stroke: var(--muted); stroke-width: 1; stroke-dasharray: 3 2; }
.spark-end { fill: var(--fg); }
.ai { margin-top: 1rem; padding: .75rem 1rem; border-left: 3px solid var(--line); background: var(--card); }
@media (max-width: 40rem) {
  thead { display: none; }
  table, tbody, tr, td { display: block; width: 100%; }
  tr { border-bottom: 1px solid var(--line); padding: .4rem 0; }
  td { border: 0; padding: .1rem .6rem; }
  td::before { content: attr(data-label) ": "; color: var(--muted); font-size: .85rem; }
}`;

const SCRIPT = `
const report = JSON.parse(document.getElementById('health').textContent);
const groups = JSON.parse(document.getElementById('groups').textContent);
const view = JSON.parse(document.getElementById('view').textContent);
const LABELS = { ok: 'at its floor', better: 'better than its floor', worse: 'worse', skip: 'not measured', report: 'report-only' };
const el = (tag, text, cls) => { const e = document.createElement(tag); if (text !== undefined) e.textContent = text; if (cls) e.className = cls; return e; };
const show = (v, unit) => v === null || v === undefined ? '—' : unit === '%' ? v + '%' : unit ? v + ' ' + unit : String(v);
const floorText = (s) => s.floor ? ('min' in s.floor ? 'at least ' + show(s.floor.min, s.unit) : 'at most ' + show(s.floor.max, s.unit)) : s.reportOnly ? 'none' : '—';
const main = document.querySelector('main');
const verdict = el('p', report.failures.length ? report.failures.length + ' failing: something got worse or the baseline was loosened' : 'Nothing got worse than the baseline', 'verdict ' + (report.failures.length ? 'fail' : 'pass'));
main.append(verdict);
if (report.failures.length) { const ul = el('ul', undefined, 'failures'); for (const f of report.failures) ul.append(el('li', f)); main.append(ul); }
const counts = report.modes?.counts;
if (counts) {
  const ul = el('ul', undefined, 'modes');
  for (const [n, text] of [[counts.steps.blocking, 'blocking steps'], [counts.signals.threshold, 'signals held to a floor'], [counts.steps.report + counts.signals.report, 'report-only steps and signals'], [report.modes.gaps.length, 'below their expected mode']]) {
    const li = el('li'); li.append(el('b', String(n)), document.createTextNode(' ' + text)); ul.append(li);
  }
  main.append(ul);
}
if (view.ai) main.append(el('p', view.ai, 'ai'));
const SVG = 'http://www.w3.org/2000/svg';
const svg = (tag, attrs) => { const e = document.createElementNS(SVG, tag); for (const [k, v] of Object.entries(attrs)) e.setAttribute(k, v); return e; };
const spark = (s) => {
  const t = view.trend[s.id];
  if (!t) return null;
  const root = svg('svg', { viewBox: '0 0 ' + t.width + ' ' + t.height, width: t.width, height: t.height, class: 'spark', role: 'img', 'aria-label': s.name + ', last ' + t.runs + ' runs' + (t.floor ? ', dashed: its floor' : '') });
  if (t.floor) root.append(svg('path', { d: t.floor, class: 'spark-floor' }));
  root.append(svg('path', { d: t.line, class: 'spark-line' }), svg('circle', { cx: t.end[0], cy: t.end[1], r: 2, class: 'spark-end' }));
  return root;
};
const modeText = (p) => p.mode ? p.mode + (p.gap ? ', expected ' + p.expected : '') : '—';
for (const [id, title, about] of groups) {
  const rows = report.signals.filter((s) => s.group === id);
  if (!rows.length) continue;
  main.append(el('h2', title), el('p', about, 'muted'));
  const table = el('table'); const head = el('tr');
  for (const h of ['Signal', 'Value', 'Floor', 'Trend', 'Mode', 'Status', 'Detail']) head.append(el('th', h));
  table.append(el('thead')); table.tHead.append(head);
  const body = el('tbody');
  for (const s of rows) {
    const tr = el('tr');
    const mode = { mode: s.mode, expected: s.expectedMode, gap: s.modeGap };
    const cells = [['Signal', s.name], ['Value', show(s.value, s.unit), 'num'], ['Floor', floorText(s), 'num'], ['Trend', ''],
      ['Mode', modeText(mode), 'mode' + (s.modeGap ? ' gap' : '')], ['Status', LABELS[s.status] ?? s.status, s.status],
      ['Detail', [s.skip || s.detail || s.reportOnly || '', s.modeGap ? s.expectedWhy : ''].filter(Boolean).join(' ')]];
    for (const [label, text, cls] of cells) {
      const td = el('td', text, cls); td.dataset.label = label;
      if (label === 'Trend') { const chart = spark(s); if (chart) td.append(chart); else td.textContent = '—'; }
      tr.append(td);
    }
    body.append(tr);
  }
  table.append(body); main.append(table);
}
if (report.steps?.length) {
  main.append(el('h2', 'Steps of aspire do ci'), el('p', 'A blocking step fails the build; a report step prints and never fails. Each step declares its mode in scripts/verify.mjs.', 'muted'));
  const table = el('table'); const head = el('tr');
  for (const h of ['Step', 'Mode', 'Why stricter']) head.append(el('th', h));
  table.append(el('thead')); table.tHead.append(head);
  const body = el('tbody');
  for (const p of report.steps) {
    const tr = el('tr');
    for (const [label, text, cls] of [['Step', p.id + ': ' + p.name], ['Mode', modeText(p), 'mode' + (p.gap ? ' gap' : '')], ['Why stricter', p.gap ? p.why : '']]) {
      const td = el('td', text, cls); td.dataset.label = label; tr.append(td);
    }
    body.append(tr);
  }
  table.append(body); main.append(table);
}`;

const json = (value) => JSON.stringify(value).replaceAll('<', '\\u003c');

/** The parts the page draws that are not in the report: the AI sentence and each signal's sparkline. */
export function boardView(report, history) {
  const counts = report.modes?.counts;
  const floors = report.signals.filter((s) => s.floor).length;
  const ai = counts ? aiSentence(report.signals.find((s) => s.id === 'ai.assisted-commits'), { blocking: counts.steps.blocking, floors }) : null;
  const trend = {};
  for (const s of report.signals) {
    const spark = history ? sparkline(history, s.id) : null;
    if (spark) trend[s.id] = spark;
  }
  return { ai, trend };
}

/** The board; with `history` (scripts/health/trend.mjs), each signal with two runs or more gets its sparkline. */
export function renderBoard(report, history = null) {
  return `<!doctype html>
<html lang="en">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<meta name="color-scheme" content="light dark">
<title>Project health</title>
<style>${STYLE}
</style>
</head>
<body>
<main>
<h1>Project health</h1>
<p class="muted">Measured ${report.measured.replace('T', ' ').slice(0, 16)} UTC at ${report.commit.slice(0, 10)}, by <code>node scripts/health.mjs</code> against <code>health-baseline.json</code>.</p>
</main>
<script type="application/json" id="health">${json(report)}</script>
<script type="application/json" id="groups">${json(GROUPS)}</script>
<script type="application/json" id="view">${json(boardView(report, history))}</script>
<script>${SCRIPT}
</script>
</body>
</html>
`;
}
