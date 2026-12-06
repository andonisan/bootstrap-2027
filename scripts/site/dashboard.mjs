// The dashboard at the root of the public site: one page with a sidebar and a view per subject, every view
// rendered here from the build's data. No file system, so scripts/site/site.test.mjs runs it.
import { aiSentence } from '../health/ai.mjs';
import { GROUPS as SIGNAL_GROUPS } from '../health/board.mjs';
import { sparkline, sparklineSvg } from '../health/trend.mjs';
import { glossaryPath } from '../model/glossary.mjs';
import { REPOSITORY } from './catalog.mjs';
import { casesOf } from './gherkin.mjs';
import { SCRIPT, STYLE } from './shell.mjs';

// Every step of scripts/verify.mjs belongs to one group. A step with no group fails the build of the site.
export const STEP_GROUPS = [
  ['Build and tests', ['install', 'web-typecheck', 'web-test', 'web-build', 'api-restore', 'api-build', 'test-unit',
    'test-functional', 'specs', 'test-chaos', 'e2e', 'loop-test', 'change-checks']],
  ['Coverage and mutation', ['api-coverage', 'mutation-api', 'mutation-web']],
  ['Architecture and analyzers', ['web-lint', 'web-fsd', 'test-architecture', 'test-analyzers', 'sonar-rules', 'complexity',
    'duplication', 'modules-diagram', 'module-coupling', 'contrast']],
  ['Anti-slop and prose', ['slopwatch', 'aislop', 'prose', 'slopcheck', 'ai-guard', 'comments', 'markdown', 'pr-template']],
  ['Security', ['semgrep', 'gitleaks', 'trivy', 'sbom', 'loop-lint']],
  ['Model, catalog and decisions', ['model', 'decisions', 'practices', 'flags']],
  ['Health and public-ready', ['health', 'public-ready']],
];

/** The steps of `verify.mjs --list` sorted into STEP_GROUPS; throws on a step without a group or a group entry without a step. */
export function groupSteps(steps) {
  const ids = new Set(steps.map((step) => step.id));
  const grouped = new Set(STEP_GROUPS.flatMap(([, members]) => members));
  const loose = [...ids].filter((id) => !grouped.has(id));
  const gone = [...grouped].filter((id) => !ids.has(id));
  if (loose.length || gone.length) {
    throw new Error(`scripts/site/dashboard.mjs STEP_GROUPS is stale: ${loose.length ? `no group for ${loose.join(', ')}` : ''}${loose.length && gone.length ? '; ' : ''}${gone.length ? `no such step ${gone.join(', ')}` : ''}`);
  }
  return STEP_GROUPS.map(([name, members]) => ({ name, steps: steps.filter((step) => members.includes(step.id)) }));
}

const NAV = [
  [null, [['overview', 'Overview']]],
  ['Quality', [['pipeline', 'Pipeline'], ['signals', 'Signals'], ['delivery', 'Delivery']]],
  ['Design', [['architecture', 'Architecture'], ['events', 'Events'], ['contracts', 'Contracts'], ['flags', 'Flags'], ['decisions', 'Decisions'], ['practices', 'Practices']]],
  ['Behaviour', [['specs', 'Specifications']]],
  ['Supply chain', [['supply-chain', 'SBOM']]],
];
const DORA = ['dora.deployment-frequency', 'dora.lead-time', 'dora.change-failure-rate', 'dora.time-to-restore'];
const HOW_TO_REPORT = 'Run <code>aspire do ci</code>, then <code>node scripts/site.mjs</code> again.';
const HTTP_METHODS = ['get', 'put', 'post', 'delete', 'patch', 'options', 'head', 'trace'];

const escape = (text) => String(text).replace(/[&<>"']/g, (c) => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' })[c]);
const number = (value) => (value === null || value === undefined ? '-' : escape(Number.isInteger(value) ? value : Number(value).toFixed(2).replace(/\.?0+$/, '')));
const withUnit = (value, unit) => (value === null || value === undefined ? '-' : `${number(value)}${unit === '%' ? '%' : unit ? ` ${escape(unit)}` : ''}`);
const plural = (n, one, many = `${one}s`) => `${number(n)} ${n === 1 ? one : many}`;
const modeOf = (step) => step.mode ?? 'blocking';
const code = (text) => `<code>${escape(text)}</code>`;
const tags = (items, render = escape) => items.map((item) => `<span class="tag">${render(item)}</span>`).join('');
const stepLinks = (ids) => ids.map((id) => `<a class="tag" href="#pipeline">${code(id)}</a>`).join('');

function stat(label, value, unit = '', extra = '') {
  return `<div class="card stat"><p class="label">${escape(label)}</p><p class="value">${value}${unit ? `<span>${escape(unit)}</span>` : ''}</p>${extra}</div>`;
}

function table(head, rows, attrs = '') {
  const cells = head.map((h) => (h.endsWith('#') ? `<th class="num">${escape(h.slice(0, -1))}</th>` : `<th>${escape(h)}</th>`)).join('');
  return `<div class="card table"${attrs}><table><thead><tr>${cells}</tr></thead><tbody>${rows.join('')}</tbody></table></div>`;
}

function filters({ search, chips = [], set = 'mode' }) {
  const input = search ? `<input type="search" placeholder="${escape(search)}" aria-label="${escape(search)}">` : '';
  const buttons = chips.map(([value, label], i) => `<button class="chip" type="button" data-set="${set}" data-chip="${escape(value)}" aria-pressed="${i === 0}">${escape(label)}</button>`).join('');
  return `<div class="filters">${input}${buttons}<span class="shown" data-count aria-live="polite"></span></div>`;
}

function embed(src, title, open) {
  return `<p class="actions"><a class="btn" href="${src}">${escape(open)}</a></p>
      <div class="embed" hidden><iframe data-src="${src}" title="${escape(title)}" loading="lazy"></iframe></div>`;
}

/** `path:line` of the model as a link to that line of the file on GitHub, at the commit the site was built from. */
function source(at, commit) {
  if (!at) return '<span class="muted">-</span>';
  const [path, line] = at.split(':');
  const href = `${REPOSITORY}/blob/${encodeURIComponent(commit)}/${encodeURI(path)}${line ? `#L${encodeURIComponent(line)}` : ''}`;
  return `<a href="${escape(href)}" title="${escape(path)}">${code(`${path.split('/').pop()}${line ? `:${line}` : ''}`)}</a>`;
}

function view(id, title, body) {
  return `
      <section class="view" id="${id}" data-view data-title="${escape(title)}" aria-labelledby="${id}-title">
        <h1 id="${id}-title" tabindex="-1">${escape(title)}</h1>${body}
      </section>`;
}

/** Every operation of an OpenAPI document: method, path, tag, name, summary and response codes. */
function httpOperations(document) {
  return Object.entries(document?.paths ?? {}).flatMap(([path, item]) => HTTP_METHODS.filter((method) => item[method]).map((method) => {
    const operation = item[method];
    return { method: method.toUpperCase(), path, tag: operation.tags?.[0] ?? 'Untagged', id: operation.operationId ?? '', summary: operation.summary ?? '', responses: Object.keys(operation.responses ?? {}) };
  }));
}

/** Every channel of an AsyncAPI 3 document, with the modules that send on it and the ones that receive from it (the operations' tags). */
function eventChannels(document) {
  const operations = Object.values(document?.operations ?? {});
  const modulesOf = (name, action) => [...new Set(operations.filter((o) => o.action === action && o.channel?.$ref === `#/channels/${name}`)
    .flatMap((o) => (o.tags ?? []).map((t) => t.name)))];
  return Object.entries(document?.channels ?? {}).map(([name, channel]) => {
    const message = document.components?.messages?.[name];
    const payload = document.components?.schemas?.[name];
    return { name, address: channel.address ?? '', summary: message?.summary ?? '', senders: modulesOf(name, 'send'), receivers: modulesOf(name, 'receive'), fields: Object.keys(payload?.properties ?? {}) };
  });
}

/** What every view reads, worked out once from the data scripts/site.mjs gathered. */
function context(data) {
  const { steps, health, baseline, commit, builtOn = new Date().toISOString(), history = null, published = {}, model = {}, decisions = [], practices = [], features = [], supply = null, contracts = {}, glossaries = {} } = data;
  const signals = health.signals ?? [];
  const byId = new Map(signals.map((signal) => [signal.id, signal]));
  const blocking = steps.filter((step) => modeOf(step) === 'blocking').length;
  const floors = Object.keys(baseline.floors).length;
  const scenarios = features.flatMap((feature) => feature.scenarios);
  return {
    steps, health, commit, builtOn, history, published, decisions, practices, features, supply, signals, byId, blocking, floors, scenarios, glossaries,
    operations: httpOperations(contracts.openApi), channels: eventChannels(contracts.asyncApi),
    groups: groupSteps(steps),
    gapOf: new Map((health.steps ?? []).filter((step) => step.gap).map((step) => [step.id, step])),
    gaps: health.modes?.gaps ?? [],
    worse: (health.failures ?? []).length,
    floored: signals.filter((signal) => signal.floor),
    short: escape(commit.slice(0, 7)),
    cases: scenarios.reduce((sum, scenario) => sum + casesOf(scenario), 0),
    model: Object.fromEntries(['resources', 'resourceReferences', 'modules', 'relationships', 'endpoints', 'domainEvents', 'integrationEvents', 'handlers', 'featureFlags']
      .map((key) => [key, model[key] ?? []])),
    trend: (signal) => sparklineSvg(history ? sparkline(history, signal.id) : null, `${signal.name ?? signal.id}, last runs against its floor`),
  };
}

const statusLine = (c) => (c.worse ? `${plural(c.worse, 'signal')} worse than ${c.worse === 1 ? 'its' : 'their'} floor` : 'Every signal at or above its floor');

function square(step, c) {
  const mode = modeOf(step);
  const gap = c.gapOf.get(step.id);
  const failed = c.byId.get(`ci.step.${step.id}`)?.detail === 'FAIL';
  const label = `${step.id}: ${step.name ?? ''} (${mode}${gap ? `, expected ${gap.expected}` : ''}${failed ? ', failed in the last run' : ''})`;
  return `<li><a class="sq mode-${escape(mode)}${gap ? ' gap' : ''}${failed ? ' failed' : ''}" href="#pipeline" title="${escape(label)}" aria-label="${escape(label)}"></a></li>`;
}

function strip(c) {
  const groups = c.groups.map(({ name, steps }) => `<div><p>${escape(name)}</p><ul>${steps.map((step) => square(step, c)).join('')}</ul></div>`).join('');
  const legend = [['', 'Blocking: a failure fails the build'], [' mode-report', 'Report: measured, never fails'], [' mode-report gap', 'Below the mode it is meant to reach']]
    .map(([cls, text]) => `<li><span class="sq${cls}" aria-hidden="true"></span>${text}</li>`).join('');
  return `<div class="card"><div class="strip">${groups}</div><ul class="legend">${legend}</ul></div>`;
}

function viewCards(c) {
  const { model, supply } = c;
  const frequency = c.byId.get(DORA[0]);
  const accepted = supply?.exceptions.filter((e) => e.accept).length;
  const cards = [
    ['pipeline', 'Pipeline', `${plural(c.steps.length, 'step')}, ${number(c.blocking)} blocking`],
    ['signals', 'Signals', `${plural(c.signals.length, 'signal')}, ${number(c.floored.length)} with a floor`],
    ['delivery', 'Delivery', frequency ? `${withUnit(frequency.value, frequency.unit)} merged to main` : 'Not measured in this build'],
    ['architecture', 'Architecture', `${plural(model.modules.length, 'module')}, ${plural(model.resources.length, 'resource')}`],
    ['events', 'Events', `${plural(model.integrationEvents.length + model.domainEvents.length, 'event')}, ${plural(model.handlers.length, 'handler')}`],
    ['contracts', 'Contracts', `${plural(c.operations.length, 'HTTP endpoint')}, ${plural(c.channels.length, 'integration event')}`],
    ['flags', 'Flags', `${plural(model.featureFlags.length, 'feature flag')}, each with its kind, and a release flag with a day to be removed by`],
    ['decisions', 'Decisions', plural(c.decisions.length, 'decision')],
    ['practices', 'Practices', `${plural(c.practices.length, 'practice')}, each with the reason behind it`],
    ['specs', 'Specifications', `${plural(c.scenarios.length, 'scenario')}, ${plural(c.cases, 'case')} with their examples`],
    ['supply-chain', 'SBOM', supply ? `${plural(supply.summary?.components ?? supply.packages.length, 'package')}, ${plural(accepted, 'accepted exception')}` : 'Not in this build'],
  ];
  return cards.map(([id, title, line]) => `<a class="card link" href="#${id}"><h3>${title}</h3><p>${line}</p></a>`).join('');
}

function overview(c) {
  const ai = c.byId.get('ai.assisted-commits');
  const tests = c.byId.get('tests.count');
  const duration = c.byId.get('ci.workflow-duration');
  const sentence = aiSentence(ai, { blocking: c.blocking, floors: c.floors });
  const measured = (signal) => signal?.value !== null && signal?.value !== undefined;
  const gapItems = c.gaps.map((gap) => `<li>${code(gap.key ?? gap.id)} is ${escape(gap.mode)}, expected ${escape(gap.expected)}. <span class="muted">${escape(gap.why ?? '')}</span></li>`).join('');
  return view('overview', 'Overview', `
        <p class="intro">Bootstrap is a working app to start a new repository from: task lists whose changes notify people through an outbox, a .NET modular monolith run by Aspire, and a React app. Every number here is read from the last build of <code>main</code>.</p>
        <p class="${c.worse ? 'danger' : ''}"><strong>${statusLine(c)}</strong> on <a href="${REPOSITORY}/commit/${escape(encodeURIComponent(c.commit))}"><code>${c.short}</code></a>.</p>
        <div class="grid stats">
          ${stat('Blocking steps', number(c.blocking), `of ${c.steps.length}`)}
          ${stat('Floors that only rise', number(c.floors))}
          ${stat('Tests', number(tests?.value))}
          ${stat('Commits co-written by AI', number(ai?.value), measured(ai) ? '%' : '')}
          ${stat('CI on main', number(duration?.value), measured(duration) ? duration.unit : '')}
        </div>${sentence ? `
        <p class="intro" style="margin-top:1rem">${escape(sentence)}</p>` : ''}
        <h2 id="strip-title">The pipeline, one square per step</h2>
        <p class="intro"><code>aspire do ci</code> runs ${plural(c.steps.length, 'step')} in parallel, the same on a laptop and in CI. A step that cannot run says SKIP, and in CI a SKIP fails.</p>
        ${strip(c)}${c.gaps.length ? `
        <h2>Not yet in their mode</h2>
        <p class="intro">A practice runs in one of three modes: blocking (fails the build), threshold (held to a floor) or report (measured, never fails). <code>health-baseline.json</code> names the ones meant to be stricter than they are, and why.</p>
        <ul class="list">${gapItems}</ul>` : ''}
        <h2>The views</h2>
        <div class="grid cards">${viewCards(c)}</div>`);
}

function pipeline(c) {
  const row = (step) => {
    const mode = modeOf(step);
    const gap = c.gapOf.get(step.id);
    const last = c.byId.get(`ci.step.${step.id}`);
    const result = last?.detail && last.detail !== 'PASS' ? ` <small${last.detail === 'FAIL' ? ' class="danger"' : ''}>${escape(last.detail)}</small>` : '';
    return `<tr data-row data-tags="${escape(mode)}${gap ? ' gap' : ''}"><td>${code(step.id)}<small>${escape(step.name ?? '')}</small></td>`
      + `<td><span class="tag mode-${escape(mode)}">${escape(mode)}</span>${gap ? `<small title="${escape(gap.why ?? '')}">expected ${escape(gap.expected)}</small>` : ''}</td>`
      + `<td class="wrap">${(step.dependsOn ?? []).length ? tags(step.dependsOn, code) : '<span class="muted">nothing</span>'}</td>`
      + `<td class="num">${last ? withUnit(last.value, last.unit) : '<span class="muted">not timed</span>'}${result}</td></tr>`;
  };
  const groups = c.groups.map(({ name, steps }) => `
        <div data-group>
          <h2>${escape(name)} <span class="muted small">${steps.length}</span></h2>
          ${table(['Step', 'Mode', 'Depends on', 'Last run#'], steps.map(row))}
        </div>`).join('');
  const chips = [['', 'All'], ['blocking', 'Blocking'], ['report', 'Report'], ...(c.gapOf.size ? [['gap', 'Below expected mode']] : [])];
  return view('pipeline', 'Pipeline', `
        <p class="intro">The steps of <code>aspire do ci</code>, from <code>scripts/verify.mjs</code>. ${number(c.blocking)} of ${number(c.steps.length)} block: a failure fails the build. The last column is how long each step took in the build this page comes from.</p>
        <div data-filter>
          ${filters({ search: 'Search steps', chips })}${groups}
        </div>`);
}

function signalRow(signal, c) {
  const floor = signal.floor
    ? `${signal.floor.min === undefined ? 'max' : 'min'} ${withUnit(signal.floor.min ?? signal.floor.max, signal.unit)}${signal.floor.noise ? `<small>noise ${number(signal.floor.noise)}</small>` : ''}`
    : '<span class="muted">none</span>';
  const gap = signal.modeGap ? `<small title="${escape(signal.expectedWhy ?? '')}">expected ${escape(signal.expectedMode)}</small>` : '';
  const kind = `${signal.floor ? 'floor' : 'report'}${signal.status === 'worse' ? ' worse' : ''}`;
  return `<tr data-row data-tags="${kind}"${signal.status === 'worse' ? ' class="worse"' : ''}><td>${escape(signal.name ?? signal.id)}${signal.detail ? `<small>${escape(signal.detail)}</small>` : ''}</td>`
    + `<td class="num">${withUnit(signal.value, signal.unit)}${signal.status === 'worse' ? '<small>worse than its floor</small>' : signal.status === 'better' ? '<small>better than its floor</small>' : ''}</td>`
    + `<td class="num">${floor}</td><td><span class="tag mode-${escape(signal.mode ?? '')}">${escape(signal.mode ?? '-')}</span>${gap}</td>`
    + `<td>${c.trend(signal) || '<span class="muted">-</span>'}</td><td class="wrap muted">${escape(signal.source ?? '')}</td></tr>`;
}

function signalsView(c) {
  const known = new Set(SIGNAL_GROUPS.map(([id]) => id));
  const extra = [...new Set(c.signals.map((signal) => signal.group))].filter((id) => !known.has(id)).map((id) => [id, id ?? 'Other', '']);
  const groups = [...SIGNAL_GROUPS, ...extra].map(([id, title, about]) => {
    const rows = c.signals.filter((signal) => signal.group === id);
    return rows.length ? `
        <div data-group>
          <h2>${escape(title)} <span class="muted small">${rows.length}</span></h2>
          <p class="intro">${escape(about)}</p>
          ${table(['Signal', 'Value#', 'Floor#', 'Mode', 'Trend', 'Source'], rows.map((signal) => signalRow(signal, c)))}
        </div>` : '';
  }).join('');
  return view('signals', 'Signals', `
        <p class="intro"><code>health-baseline.json</code> holds ${plural(c.floors, 'floor')}. The health step fails when a number falls below its floor, when a number has no floor, or when the baseline is looser than in the last commit. In this build ${c.worse === 0 ? 'nothing got worse' : `${plural(c.worse, 'signal')} got worse`}, and ${number(c.signals.length - c.floored.length)} more ${c.signals.length - c.floored.length === 1 ? 'signal was' : 'signals were'} reported without a floor. The dashed line of a trend is the floor.</p>
        <div data-filter>
          ${filters({ search: 'Search signals', chips: [['', 'All'], ['floor', 'With a floor'], ['report', 'Report only'], ['worse', 'Worse']] })}${groups}
        </div>
        <p class="actions"><a class="btn" href="health/">Open the board of this build</a><a class="btn" href="health/history.json">history.json</a></p>`);
}

function delivery(c) {
  const card = (signal) => stat(signal.name ?? signal.id, number(signal.value), signal.value === null || signal.value === undefined ? '' : signal.unit,
    `${c.trend(signal)}<p class="muted small">${escape(signal.detail ?? '')}</p>`);
  const cards = (ids) => ids.map((id) => c.byId.get(id)).filter(Boolean).map(card).join('');
  const dora = cards(DORA);
  const rest = cards(['ci.workflow-duration', 'ai.assisted-commits', 'ai.assisted-commits.recent']);
  return view('delivery', 'Delivery', `
        <p class="intro">The app is never deployed. A merge to <code>main</code> stands for a deployment: frequency, lead time from a change's first commit, failed changes from reverts, fix trailers and red CI, and time to restore as the time <code>main</code> stays red. They are reported, not gated, until there is enough history for a floor.</p>
        ${dora ? `<div class="grid cards">${dora}</div>` : '<p>This build did not measure the DORA signals.</p>'}${rest ? `
        <h2>CI duration and AI share</h2>
        <p class="intro">How long the CI workflow takes on <code>main</code>, and the share of commits with a Co-Authored-By trailer that names an AI assistant. Both are reported and never gated.</p>
        <div class="grid cards">${rest}</div>` : ''}`);
}

function architecture(c) {
  const { model, commit, glossaries } = c;
  const endpointsOf = (name) => model.endpoints.filter((endpoint) => endpoint.module === name);
  const references = (name) => {
    const to = new Map();
    for (const ref of model.resourceReferences.filter((r) => r.from === name)) to.set(ref.to, [...(to.get(ref.to) ?? []), ref.kind]);
    return [...to].map(([target, kinds]) => `<span class="tag">${code(target)} <span class="muted">${escape(kinds.join(', '))}</span></span>`).join('') || '<span class="muted">none</span>';
  };
  const glossaryLink = (m) => (m.project ? `<a href="${escape(`${REPOSITORY}/blob/main/${encodeURI(glossaryPath(m))}`)}" title="The module's GLOSSARY.md">${escape(m.name)}</a>` : escape(m.name));
  const terms = (m) => (glossaries[m.name] === undefined ? '' : `<small>${number(glossaries[m.name])} ${glossaries[m.name] === 1 ? 'term' : 'terms'}</small>`);
  const resources = model.resources.map((r) => `<tr><td>${code(r.name)}${r.parent ? `<small>in ${escape(r.parent)}</small>` : ''}</td><td>${escape(r.type ?? '')}</td><td class="wrap">${references(r.name)}</td><td>${source(r.at, commit)}</td></tr>`);
  const modules = model.modules.map((m) => `<tr><td>${glossaryLink(m)}<small>schema ${escape(m.schema ?? '-')}</small>${terms(m)}</td><td class="wrap">${tags(m.tables ?? [], code)}</td>`
    + `<td>${m.outbox ? `outbox ${code(m.outbox)}` : ''}${m.outbox && m.inbox ? '<br>' : ''}${m.inbox ? `inbox ${code(m.inbox)}` : ''}</td>`
    + `<td class="num">${number(endpointsOf(m.name).length)}</td><td>${source(m.at, commit)}</td></tr>`);
  const relationships = model.relationships.map((r) => `<tr><td>${escape(r.upstream)} &rarr; ${escape(r.downstream)}</td><td>${escape(r.pattern ?? '')}</td><td>${code(r.publishedLanguage ?? '-')}</td><td class="wrap">${tags(r.events ?? [], code)}</td><td>${source(r.at, commit)}</td></tr>`);
  const endpoints = model.endpoints.map((e) => `<tr><td>${code(`${e.method} ${e.route}`)}</td><td>${escape(e.module ?? '')}</td><td class="wrap">${tags(e.writes ?? [], code) || '<span class="muted">reads only</span>'}</td><td>${source(e.at, commit)}</td></tr>`);
  const empty = model.resources.length + model.modules.length === 0;
  return view('architecture', 'Architecture', `
        <p class="intro">Extracted from the code by <code>node scripts/model.mjs</code> into <code>docs/model/model.json</code>. The <code>model</code> step fails when the code and the model differ.</p>${empty ? `
        <p>This build has no model.</p>` : `
        <div class="grid stats">
          ${stat('Resources', number(model.resources.length))}${stat('Modules', number(model.modules.length))}${stat('Endpoints', number(model.endpoints.length))}${stat('Module relationships', number(model.relationships.length))}
        </div>
        <h2>Resources of the AppHost</h2>
        <p class="intro">What <code>aspire start</code> runs, and what each resource waits for or references.</p>
        ${table(['Resource', 'Type', 'References', 'Declared at'], resources)}
        <h2>Modules</h2>
        <p class="intro">Each module is a context and links to its <code>GLOSSARY.md</code>, written by hand next to its code: the words of its domain and what each one means. <code>GLOSSARY-MAP.md</code>, at the root of the repository, lists them and the events between them.</p>
        ${table(['Module', 'Tables', 'Messaging', 'Endpoints#', 'Declared at'], modules)}
        <h2>Relationships between modules</h2>
        ${table(['Upstream to downstream', 'Pattern', 'Published language', 'Events', 'Declared at'], relationships)}
        <h2>Endpoints</h2>
        ${table(['Endpoint', 'Module', 'Writes', 'Declared at'], endpoints)}`}
        <h2>The LikeC4 views</h2>
        <p class="intro">The same model drawn by LikeC4, a tool of its own with its own navigation.</p>
        ${embed('architecture/', 'Architecture views, by LikeC4', 'Open full view')}`);
}

function events(c) {
  const { model, commit } = c;
  const named = (items) => tags(items.map((item) => item.name ?? item), code) || '<span class="muted">none</span>';
  const integration = model.integrationEvents.map((e) => {
    const handlers = model.handlers.filter((h) => h.event === e.name);
    return `<tr><td class="wide">${code(e.name)}<small>${escape(e.summary ?? '')}</small></td><td>${escape(e.owner ?? '')}</td><td class="wrap">${named(e.mappedFrom ?? [])}</td>`
      + `<td class="wrap">${handlers.map((h) => `<span class="tag">${code(h.name)} <span class="muted">${escape(h.module ?? '')}</span></span>`).join('') || '<span class="muted">none</span>'}</td><td>${source(e.at, commit)}</td></tr>`;
  });
  const domain = model.domainEvents.map((e) => `<tr><td>${code(e.name)}</td><td>${escape(e.module ?? '')}</td><td class="wrap">${named(e.raisedBy ?? [])}</td><td>${e.mapsTo ? code(e.mapsTo.name) : '<span class="muted">stays in the module</span>'}</td><td>${source(e.at, commit)}</td></tr>`);
  const handlers = model.handlers.map((h) => `<tr><td class="wide">${code(h.name)}<small>${escape(h.summary ?? '')}</small></td><td>${escape(h.module ?? '')}</td><td>${code(h.event ?? '')}</td>`
    + `<td class="wrap">${(h.effects ?? []).map((effect) => `<span class="tag">${escape(effect.kind)} ${code(effect.target)}</span>`).join('') || '<span class="muted">none</span>'}</td><td>${source(h.at, commit)}</td></tr>`);
  const empty = model.integrationEvents.length + model.domainEvents.length === 0;
  return view('events', 'Events', `
        <p class="intro">Modules talk through events. A module raises a domain event, maps it to an integration event and publishes it through its outbox, and another module's handler reacts. All of it is read from the code.</p>${empty ? `
        <p>This build has no events in its model.</p>` : `
        <h2>Integration events</h2>
        ${table(['Event', 'Published by', 'Mapped from', 'Handled by', 'Declared at'], integration)}
        <h2>Domain events</h2>
        ${table(['Event', 'Module', 'Raised by', 'Published as', 'Declared at'], domain)}
        <h2>Handlers</h2>
        ${table(['Handler', 'Module', 'Event', 'Side effects', 'Declared at'], handlers)}`}
        <h2>The event catalog</h2>
        <p class="intro">The same events as pages of EventCatalog, with each event's schema and the decisions behind it.</p>
        ${embed('catalog/', 'Event catalog, by EventCatalog', 'Open the catalog')}`);
}

function contractsView(c) {
  const responses = (codes) => tags(codes, code) || '<span class="muted">none</span>';
  const modules = (names) => tags(names) || '<span class="muted">none</span>';
  const byTag = [...new Set(c.operations.map((o) => o.tag))].map((tag) => {
    const rows = c.operations.filter((o) => o.tag === tag).map((o) => `<tr><td>${code(`${o.method} ${o.path}`)}${o.id ? `<small>${escape(o.id)}</small>` : ''}</td>`
      + `<td class="wrap wide">${escape(o.summary) || '<span class="muted">no summary</span>'}</td><td class="wrap">${responses(o.responses)}</td></tr>`);
    return `
        <h3 style="margin:1rem 0 .375rem">${escape(tag)} <span class="muted small">${rows.length}</span></h3>
        ${table(['Endpoint', 'Summary', 'Responses'], rows)}`;
  }).join('');
  const events = c.channels.map((e) => `<tr><td class="wide">${code(e.name)}<small>${escape(e.summary)}</small></td>`
    + `<td>${modules(e.senders)}</td><td>${modules(e.receivers)}</td><td class="wrap">${tags(e.fields, code) || '<span class="muted">none</span>'}</td></tr>`);
  return view('contracts', 'Contracts', `
        <p class="intro">The contracts of the app, generated from the code and committed in <code>docs/contracts/</code>. ASP.NET Core writes the OpenAPI document on a Release build of the API. <code>node scripts/model.mjs</code> writes the AsyncAPI document of the integration events from the model. The <code>model</code> step validates both against their specification and fails when the committed files differ from what the code gives.</p>
        <div class="grid stats">
          ${stat('HTTP endpoints', number(c.operations.length))}${stat('Integration events', number(c.channels.length))}
        </div>
        <h2>HTTP API</h2>
        <p class="intro">The endpoints by tag, one tag per module, with the status codes the code declares or returns.</p>
        <p class="actions"><a class="btn" href="contracts/openapi.json" download>Download openapi.json</a></p>${byTag || `
        <p>This build has no OpenAPI document.</p>`}
        <h2>Integration events</h2>
        <p class="intro">There is no broker. The sending module writes each event to its outbox table, and a dispatcher in the same process calls the handlers of the receiving modules.</p>
        <p class="actions"><a class="btn" href="contracts/asyncapi.json" download>Download asyncapi.json</a></p>${events.length ? `
        ${table(['Event', 'Sent by', 'Received by', 'Payload'], events)}` : `
        <p>This build has no AsyncAPI document.</p>`}`);
}

function gherkinSteps(steps) {
  const grid = (rows) => `<div class="table"><table><thead><tr>${rows[0].map((cell) => `<th>${escape(cell)}</th>`).join('')}</tr></thead><tbody>${rows.slice(1).map((r) => `<tr>${r.map((cell) => `<td>${escape(cell)}</td>`).join('')}</tr>`).join('')}</tbody></table></div>`;
  const items = steps.map((step) => `<li><span class="kw">${escape(step.keyword)}</span> ${escape(step.text)}${step.doc ? `<pre>${escape(step.doc.join('\n'))}</pre>` : ''}${step.table ? grid(step.table) : ''}</li>`).join('');
  return { grid, list: `<ol class="steps">${items}</ol>` };
}

function specs(c) {
  const scenario = (s) => {
    const { grid, list } = gherkinSteps(s.steps);
    const cases = casesOf(s);
    return `<details><summary>${escape(s.name)}${s.outline ? `<small>${plural(cases, 'example')}</small>` : ''}${s.tags.length ? `<small>${escape(s.tags.map((tag) => `@${tag}`).join(' '))}</small>` : ''}</summary>`
      + `${s.description ? `<p class="muted">${escape(s.description)}</p>` : ''}${list}${s.examples.map((rows) => `<div class="steps">${grid(rows)}</div>`).join('')}</details>`;
  };
  const feature = (f) => `
        <div class="card">
          <h3>${escape(f.name)}</h3>
          <p class="muted small">${code(f.file ?? '')} &middot; ${plural(f.scenarios.length, 'scenario')}</p>
          <p>${escape(f.description)}</p>${f.background?.steps.length ? `
          <p class="label">Before every scenario</p>${gherkinSteps(f.background.steps).list}` : ''}
          ${f.scenarios.map(scenario).join('')}
        </div>`;
  return view('specs', 'Specifications', `
        <p class="intro">The behaviour of the app in plain language: the Gherkin files of <code>tests/Bootstrap.Specs/Features</code>. The <code>specs</code> step runs every scenario against the app with Reqnroll. ${plural(c.features.length, 'feature')}, ${plural(c.scenarios.length, 'scenario')}, ${plural(c.cases, 'case')} when each example row counts as one.</p>
        ${c.published.specs ? '<p class="actions" style="margin-bottom:1rem"><a class="btn" href="specs/">Open the run report of this build</a></p>' : `<p class="muted">This build has no run report. ${HOW_TO_REPORT}</p>`}${c.features.map(feature).join('') || `
        <p>This build read no feature file.</p>`}`);
}

function supplyChain(c) {
  const { supply } = c;
  if (!supply) {
    return view('supply-chain', 'Software bill of materials', `
        <p class="intro">Every package the repository installs, in CycloneDX, with each licence checked against <code>license-policy.json</code>.</p>
        <p>This build has no SBOM, so there is nothing to list. ${HOW_TO_REPORT} The <code>sbom</code> step alone is <code>node scripts/verify.mjs --step sbom</code>.</p>`);
  }
  const counted = supply.summary?.licenses ?? supply.packages.reduce((all, p) => ({ ...all, [p.license || 'unknown']: (all[p.license || 'unknown'] ?? 0) + 1 }), {});
  const distribution = Object.entries(counted).sort((a, b) => b[1] - a[1] || a[0].localeCompare(b[0]));
  const top = Math.max(1, ...distribution.map(([, n]) => n));
  const bars = distribution.map(([name, n]) => `<li>${code(name)}<span class="bar" aria-hidden="true"><span style="width:${((n / top) * 100).toFixed(1)}%"></span></span><span class="num">${number(n)}</span></li>`).join('');
  const total = supply.summary?.components ?? supply.packages.length;
  const findings = supply.summary?.findings ?? [];
  const exceptionRows = (list) => list.map((e) => `<tr><td>${code(e.packages)}<small>${plural(e.used, 'package')} in this build</small></td><td class="wrap">${code(e.license ?? '')}</td><td class="wrap wide">${escape(e.reason ?? '')}</td></tr>`);
  const accepted = supply.exceptions.filter((e) => e.accept);
  const unread = supply.exceptions.filter((e) => !e.accept);
  const ecosystems = [...new Set(supply.packages.map((p) => p.ecosystem))].filter(Boolean).sort();
  const rows = supply.packages.map((p) => `<tr data-row data-tags="${escape(p.ecosystem)}"><td>${escape(p.name)}</td><td>${escape(p.version)}</td><td>${escape(p.ecosystem)}</td><td>${p.license ? code(p.license) : '<span class="danger">unknown</span>'}${p.fromPolicy ? '<small>from the policy</small>' : ''}</td></tr>`);
  return view('supply-chain', 'Software bill of materials', `
        <p class="intro">Every package the repository installs, read by Trivy into a CycloneDX file. <code>scripts/check-licenses.mjs</code> checks each licence against <code>license-policy.json</code>: an unknown licence fails the build, and so does an exception that matches nothing.</p>
        <div class="grid stats">
          ${stat('Packages', number(total))}${stat('Licences', number(distribution.length))}${stat('Accepted exceptions', number(accepted.length))}${stat('Licence findings', number(findings.length))}
        </div>${findings.length ? `
        <ul class="list danger">${findings.map((finding) => `<li>${escape(finding)}</li>`).join('')}</ul>` : ''}
        <p class="actions"><a class="btn" href="sbom/sbom.cdx.json" download>Download sbom.cdx.json</a>${supply.summary ? '<a class="btn" href="sbom/licenses.json">licenses.json</a>' : ''}</p>
        <h2>Licences</h2>
        <p class="intro">Packages per licence expression, as the SBOM states it.</p>
        <div class="card"><ul class="bars">${bars}</ul></div>${accepted.length ? `
        <h2>Licences outside the allowed list, accepted with a reason</h2>
        ${table(['Packages', 'Licence', 'Reason'], exceptionRows(accepted))}` : ''}${unread.length ? `
        <h2>Licences the SBOM could not read, stated by the policy</h2>
        ${table(['Packages', 'Licence', 'Reason'], exceptionRows(unread))}` : ''}
        <h2>Packages</h2>
        <div data-filter>
          ${filters({ search: 'Search packages', set: 'ecosystem', chips: ecosystems.length > 1 ? [['', 'All'], ...ecosystems.map((e) => [e, e])] : [] })}
          ${table(['Package', 'Version', 'Ecosystem', 'Licence'], rows)}
        </div>`);
}

const daysLeft = (removeBy, today) => Math.round((Date.parse(removeBy) - Date.parse(today)) / 86_400_000);

// Where each kind keeps its state (docs/decisions/2026-12-06-flags-managed-from-a-screen.md).
const FLAG_STATE = {
  Release: 'configuration of each deploy',
  Experiment: 'configuration of each deploy',
  Ops: 'SQL Server, set on the admin screen: off or on',
  Permission: 'SQL Server, set on the admin screen: off, on, or on for roles, users and a share',
};

function removeByCell(f, today) {
  if (!f.removeBy) return '<td class="num"><span class="muted">none</span><small>kept while its feature is</small></td>';
  const left = daysLeft(f.removeBy, today);
  return `<td class="num">${escape(f.removeBy)}<small${left < 0 ? ' class="danger"' : ''}>${left < 0 ? `${plural(-left, 'day')} past` : `${plural(left, 'day')} left`}</small></td>`;
}

function flagsView(c) {
  const { model, commit } = c;
  const today = c.builtOn.slice(0, 10);
  const rows = model.featureFlags.map((f) => {
    const kind = f.kind ?? 'Release';
    return `<tr><td class="wide">${code(f.key)}<small>${escape(f.description ?? '')}</small></td><td>${escape(f.owner ?? '')}</td>`
      + `<td>${escape(kind)}<small>${escape(FLAG_STATE[kind] ?? '')}</small></td>${removeByCell(f, today)}`
      + `<td class="wrap">${tags(f.endpoints ?? [], code) || '<span class="muted">none</span>'}</td><td>${source(f.at, commit)}</td></tr>`;
  });
  return view('flags', 'Feature flags', `
        <p class="intro">A flag lets a piece of the app be merged and deployed turned off. Each one is declared in its module with an owner and a kind (Pete Hodgson's four: release, ops, experiment and permission), read from the code into the model. A release flag has a day to be removed by, and the <code>flags</code> step fails the day after; the other kinds live as long as what they switch. A release or experiment flag takes its state from the configuration of each deploy; an ops or permission flag, from SQL Server, where an admin sets it on the <code>/admin/flags</code> screen, with a version against lost updates and an audit of who changed what. While a flag is off, the endpoints it guards answer 404, as if they did not exist, and the web hides what they serve. The kill switch <code>FeatureFlags:ForceOff:&lt;key&gt;</code> in configuration turns a flag off whatever its state says and wherever it is kept.</p>${model.featureFlags.length ? `
        ${table(['Flag', 'Owner', 'Kind, and where its state is', 'Remove by#', 'Endpoints it hides while off', 'Declared at'], rows)}` : `
        <p>This build has no feature flag.</p>`}`);
}

function decisionsView(c) {
  const counts = new Map();
  for (const tag of c.decisions.flatMap((d) => d.tags ?? [])) counts.set(tag, (counts.get(tag) ?? 0) + 1);
  const chips = [['', 'All'], ...[...counts].sort((a, b) => a[0].localeCompare(b[0])).map(([tag, n]) => [tag, `${tag} ${n}`])];
  const rows = c.decisions.map((d) => `<tr data-row data-tags="${escape((d.tags ?? []).join(' '))}"><td class="wide"><a href="${escape(`${REPOSITORY}/blob/main/${encodeURI(d.file ?? '')}`)}">${escape(d.title ?? d.id)}</a><small>${escape(d.date ?? '')}${(d.modules ?? []).length ? ` &middot; ${escape(d.modules.join(', '))}` : ''}</small></td>`
    + `<td${d.status === 'accepted' ? '' : ' class="muted"'}>${escape(d.status ?? '')}</td><td class="wrap">${tags(d.tags ?? [])}</td>`
    + `<td class="wrap">${stepLinks(d.enforcedBy ?? []) || '<span class="muted">no step</span>'}</td></tr>`);
  return view('decisions', 'Decisions', `
        <p class="intro">The decisions behind the repository, from the frontmatter of <code>docs/decisions/</code>. Each one names the steps of the pipeline that enforce it, and the <code>decisions</code> step fails when one names a step that does not exist.</p>${c.decisions.length ? `
        <div data-filter>
          ${filters({ search: 'Search decisions', set: 'tag', chips })}
          ${table(['Decision', 'Status', 'Tags', 'Enforced by'], rows)}
        </div>` : `
        <p>This build read no decision.</p>`}`);
}

function practicesView(c) {
  const link = (file, text) => `<a href="${escape(`${REPOSITORY}/blob/main/${encodeURI(file ?? '')}`)}">${escape(text)}</a>`;
  const titles = new Map(c.decisions.map((d) => [d.id, d]));
  const rows = c.practices.map((p) => `<tr data-row><td class="wide">${link(p.file, p.title ?? p.id)}</td>`
    + `<td class="wrap">${(p.decisions ?? []).map((id) => (titles.has(id) ? link(titles.get(id).file, titles.get(id).title ?? id) : escape(id))).join('<br>')}</td>`
    + `<td class="wrap">${tags((p.rules ?? []).map(code), (item) => item)}</td>`
    + `<td class="wrap">${stepLinks(p.steps ?? []) || `<span class="muted">${escape(p.unenforcedReason ?? 'no step')}</span>`}</td></tr>`);
  return view('practices', 'Practices', `
        <p class="intro">Why the repository does each thing the way it does, one sheet per practice in <code>docs/practices/</code>: its essence, the problem it solves here, its cost, when not to apply it and where it comes from. Each one cites its decision and the rules and steps that enforce it, and the <code>practices</code> step fails when an accepted decision has no sheet.</p>${c.practices.length ? `
        <div data-filter>
          ${filters({ search: 'Search practices' })}
          ${table(['Practice', 'Decision', 'Rules', 'Enforced by'], rows)}
        </div>` : `
        <p>This build read no practice.</p>`}`);
}

function sidebar() {
  const group = ([label, links], i) => `
        <div class="nav-group">${label ? `<p class="nav-label" id="nav-${i}">${label}</p>` : ''}
          <ul${label ? ` aria-labelledby="nav-${i}"` : ''}>${links.map(([id, text]) => `<li><a href="#${id}"${id === 'overview' ? ' aria-current="page"' : ''}>${text}</a></li>`).join('')}</ul>
        </div>`;
  return `<nav class="side" aria-label="Views">${NAV.map(group).join('')}
      </nav>`;
}

/**
 * The dashboard. Every number on it is read from the build: the steps from `verify.mjs --list`, the signals from
 * health.json, the floors from health-baseline.json, the model, the contracts, the decisions, the feature files and the SBOM.
 * `tokens` is apps/web's tokens.css, so the page wears the app's design system (DESIGN.md).
 */
export function dashboardPage(data) {
  const c = context(data);
  return `<!doctype html>
<html lang="en">
<head>
  <meta charset="utf-8">
  <meta name="viewport" content="width=device-width, initial-scale=1, viewport-fit=cover">
  <title>Bootstrap: project health as code</title>
  <meta name="description" content="Bootstrap, a repository whose health is kept as code: the pipeline, the signals and their floors, the architecture, the events, the contracts, the specifications, the SBOM and the decisions of its last build.">
  <style>
${data.tokens}${STYLE}
  </style>
</head>
<body>
  <header class="top">
    <a class="brand" href="#overview"><span class="mark" aria-hidden="true">B</span>Bootstrap</a>
    <a class="pill${c.worse ? ' worse' : ''}" href="#signals"><span class="dot" aria-hidden="true"></span>${c.worse ? `${number(c.worse)} worse` : 'Floors hold'} <code>${c.short}</code></a>
    <a class="btn" href="${REPOSITORY}">GitHub</a>
    <button class="btn icon" type="button" id="theme" aria-label="Switch between light and dark">&#9680;</button>
  </header>
  <div class="shell">
    ${sidebar()}
    <main class="main">${[overview, pipeline, signalsView, delivery, architecture, events, contractsView, flagsView, decisionsView, practicesView, specs, supplyChain].map((render) => render(c)).join('')}
      <footer>Built from <a href="${REPOSITORY}/commit/${escape(encodeURIComponent(c.commit))}"><code>${c.short}</code></a>. MIT licensed.</footer>
    </main>
  </div>
  <script>${SCRIPT}
  </script>
</body>
</html>
`;
}
