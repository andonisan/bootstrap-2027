// The pure parts of scripts/site.mjs: the landing page, the step groups it shows, the catalog's config and the
// rewrite of the catalog's links to the decisions. No file system here, so scripts/site/site.test.mjs runs them.
import { aiSentence } from '../health/ai.mjs';
import { sparkline, sparklineSvg } from '../health/trend.mjs';

export const REPOSITORY = 'https://github.com/andonisan/bootstrap-2027';

// Every step of scripts/verify.mjs belongs to one group. A step with no group fails the build of the site.
export const STEP_GROUPS = [
  ['Build and tests', ['install', 'web-typecheck', 'web-test', 'web-build', 'api-restore', 'api-build', 'test-unit',
    'test-functional', 'specs', 'test-chaos', 'e2e', 'loop-test', 'change-checks']],
  ['Coverage and mutation', ['api-coverage', 'mutation-api', 'mutation-web']],
  ['Architecture and analyzers', ['web-lint', 'web-fsd', 'test-architecture', 'test-analyzers', 'sonar-rules', 'complexity',
    'duplication', 'modules-diagram', 'module-coupling', 'contrast']],
  ['Anti-slop and prose', ['slopwatch', 'aislop', 'prose', 'slopcheck', 'ai-guard', 'comments', 'markdown', 'pr-template']],
  ['Security', ['semgrep', 'gitleaks', 'trivy', 'sbom', 'loop-lint']],
  ['Model, catalog and decisions', ['model', 'decisions']],
  ['Health and public-ready', ['health', 'public-ready']],
];

/** The steps of `verify.mjs --list` sorted into STEP_GROUPS; throws on a step without a group or a group entry without a step. */
export function groupSteps(steps) {
  const ids = new Set(steps.map((step) => step.id));
  const grouped = new Set(STEP_GROUPS.flatMap(([, members]) => members));
  const loose = [...ids].filter((id) => !grouped.has(id));
  const gone = [...grouped].filter((id) => !ids.has(id));
  if (loose.length || gone.length) {
    throw new Error(`scripts/site/landing.mjs STEP_GROUPS is stale: ${loose.length ? `no group for ${loose.join(', ')}` : ''}${loose.length && gone.length ? '; ' : ''}${gone.length ? `no such step ${gone.join(', ')}` : ''}`);
  }
  return STEP_GROUPS.map(([name, members]) => ({ name, steps: steps.filter((step) => members.includes(step.id)) }));
}

const DECISION_LINK = /\]\((?:\.\.\/)+decisions\/([a-z0-9-]+\.md)\)/g;

/** The catalog's .mdx files link the decisions by their path in the repository; on the site they point at GitHub. */
export const rewriteDecisionLinks = (text) => text.replace(DECISION_LINK, `](${REPOSITORY}/blob/main/docs/decisions/$1)`);

/** EventCatalog's config for a static build under `base`. The cId is fixed so that every build is the same catalog. */
export const catalogConfig = (base) => `export default ${JSON.stringify({
  title: 'Bootstrap',
  tagline: 'The events between the modules of Bootstrap, extracted from the code by scripts/model.mjs',
  organizationName: 'Bootstrap',
  homepageLink: REPOSITORY,
  output: 'static',
  base,
  trailingSlash: false,
  cId: '6f1c2b8e-4d3a-4e5f-9a7b-2c1d0e9f8a7b',
  telemetry: false,
  linkValidation: { onBrokenLinks: 'error', onBrokenAnchors: 'error' },
}, null, 2)};\n`;

const escape = (text) => String(text).replace(/[&<>"']/g, (c) => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' })[c]);

const signalById = (health, id) => health.signals.find((signal) => signal.id === id);
const number = (value) => (value === null || value === undefined ? '-' : escape(Number.isInteger(value) ? value : Number(value).toFixed(2).replace(/\.?0+$/, '')));
const floorOf = ({ floor }) => (floor.min === undefined ? `max ${number(floor.max)}` : `min ${number(floor.min)}`) + (floor.noise ? `, noise ${number(floor.noise)}` : '');

function stat(label, value, unit = '') {
  return `<div class="card stat"><p class="label">${escape(label)}</p><p class="value">${value}${unit ? `<span>${escape(unit)}</span>` : ''}</p></div>`;
}

/**
 * The landing page. Every number on it is read from the build: the steps from `verify.mjs --list`, the signals
 * from docs/health/health.json, the floors from health-baseline.json. `tokens` is apps/web's tokens.css, so the
 * page wears the app's design system (DESIGN.md): greys, one red for what needs attention.
 */
export function landingPage({ steps, health, baseline, tokens, commit, history = null, published = {} }) {
  const groups = groupSteps(steps);
  const blocking = steps.filter((step) => (step.mode ?? 'blocking') === 'blocking').length;
  const gapOf = new Map((health.steps ?? []).filter((step) => step.gap).map((step) => [step.id, step]));
  const gaps = health.modes?.gaps ?? [];
  const ai = signalById(health, 'ai.assisted-commits');
  const sentence = aiSentence(ai, { blocking, floors: Object.keys(baseline.floors).length });
  const floors = Object.keys(baseline.floors).length;
  const floored = health.signals.filter((signal) => signal.floor);
  const reportOnly = health.signals.length - floored.length;
  const worse = health.failures.length;
  const short = escape(commit.slice(0, 7));
  const tests = signalById(health, 'tests.count');
  const duration = signalById(health, 'ci.workflow-duration');
  const dora = ['dora.deployment-frequency', 'dora.lead-time', 'dora.change-failure-rate', 'dora.time-to-restore']
    .map((id) => signalById(health, id)).filter(Boolean);
  const chip = (step) => {
    const mode = step.mode ?? 'blocking';
    const gap = gapOf.get(step.id);
    const title = gap ? ` title="${escape(`${mode}, expected ${gap.expected}: ${gap.why}`)}"` : '';
    return `<li class="mode-${escape(mode)}"${title}><code>${escape(step.id)}</code>${mode === 'blocking' ? '' : ` <small>${escape(mode)}${gap ? ` &rarr; ${escape(gap.expected)}` : ''}</small>`}</li>`;
  };
  const trend = (signal) => sparklineSvg(history ? sparkline(history, signal.id) : null, `${signal.name ?? signal.id}, last runs against its floor`);
  const gapItems = gaps.map((gap) => `<li><code>${escape(gap.key ?? gap.id)}</code> is ${escape(gap.mode)}, expected ${escape(gap.expected)}. <span class="muted">${escape(gap.why ?? '')}</span></li>`).join('');
  const groupCards = groups.map(({ name, steps: members }) => `
        <div class="card">
          <div class="card-head"><h3>${escape(name)}</h3><span class="count">${members.length}</span></div>
          <ul class="chips">${members.map(chip).join('')}</ul>
        </div>`).join('');
  const floorRows = floored.map((signal) => `
            <tr${signal.status === 'worse' ? ' class="worse"' : ''}><td>${escape(signal.name ?? signal.id ?? '')}</td><td class="num">${number(signal.value)}${signal.unit ? ` ${escape(signal.unit)}` : ''}</td><td class="num muted">${floorOf(signal)}</td><td class="trend">${trend(signal)}</td></tr>`).join('');
  const doraCards = dora.map((signal) => stat(signal.name.replace(/ \(.*\)$/, ''), number(signal.value), signal.value === null ? '' : signal.unit)).join('');
  return `<!doctype html>
<html lang="en">
<head>
  <meta charset="utf-8">
  <meta name="viewport" content="width=device-width, initial-scale=1">
  <title>Bootstrap: project health as code</title>
  <meta name="description" content="Bootstrap, a repository whose health is kept as code: every check a step of aspire do ci, floors that only rise, DORA without deployment.">
  <style>
${tokens}
    * { box-sizing: border-box; }
    html { -webkit-text-size-adjust: 100%; }
    body { margin: 0; background: var(--background); color: var(--foreground); font: 14px/1.6 ui-sans-serif, system-ui, sans-serif; }
    a { color: inherit; }
    a:focus-visible, button:focus-visible { outline: 2px solid var(--ring); outline-offset: 2px; border-radius: .375rem; }
    code { font: .8125rem/1.4 ui-monospace, SFMono-Regular, Menlo, monospace; }
    .wrap { max-width: 1024px; margin: 0 auto; padding: 0 max(16px, env(safe-area-inset-right)) 0 max(16px, env(safe-area-inset-left)); }
    header { position: sticky; top: 0; z-index: 1; background: color-mix(in srgb, var(--background) 85%, transparent); backdrop-filter: blur(8px); border-bottom: 1px solid var(--border); }
    header .wrap { display: flex; align-items: center; gap: 1rem; height: 56px; }
    .brand { display: flex; align-items: center; gap: .5rem; font-weight: 600; text-decoration: none; }
    .mark { display: grid; place-items: center; width: 24px; height: 24px; border-radius: .375rem; background: var(--primary); color: var(--primary-foreground); font-size: .75rem; }
    header nav { display: flex; gap: .25rem; margin-left: auto; }
    header nav a { padding: .375rem .625rem; border-radius: .375rem; color: var(--muted-foreground); text-decoration: none; }
    header nav a:hover { color: var(--foreground); background: var(--border); }
    .btn { display: inline-flex; align-items: center; gap: .5rem; height: 36px; padding: 0 .875rem; border-radius: .375rem; font: 500 .875rem/1 inherit; text-decoration: none; cursor: pointer; border: 1px solid transparent; }
    .btn.primary { background: var(--primary); color: var(--primary-foreground); }
    .btn.primary:hover { opacity: .9; }
    .btn.outline { border-color: var(--border); background: var(--surface); color: var(--foreground); }
    .btn.outline:hover { background: var(--border); }
    .btn.icon { width: 36px; padding: 0; justify-content: center; }
    .hero { padding: 4rem 0 2.5rem; }
    .pill { display: inline-flex; align-items: center; gap: .5rem; padding: .25rem .75rem; border: 1px solid var(--border); border-radius: 999px; background: var(--surface); font-size: .8125rem; color: var(--muted-foreground); text-decoration: none; }
    .dot { width: 8px; height: 8px; border-radius: 50%; background: var(--foreground); }
    .pill.worse .dot { background: var(--danger); }
    h1 { font-size: clamp(2rem, 5vw, 3rem); line-height: 1.1; letter-spacing: -.03em; font-weight: 700; margin: 1.25rem 0 1rem; text-wrap: balance; }
    .lead { font-size: 1.0625rem; color: var(--muted-foreground); max-width: 62ch; margin: 0; }
    .actions { display: flex; flex-wrap: wrap; gap: .5rem; margin-top: 1.75rem; }
    .grid { display: grid; gap: 1rem; }
    .stats { grid-template-columns: repeat(auto-fit, minmax(140px, 1fr)); }
    .groups { grid-template-columns: repeat(auto-fit, minmax(280px, 1fr)); }
    .links { grid-template-columns: repeat(auto-fit, minmax(220px, 1fr)); }
    .card { background: var(--surface); border: 1px solid var(--border); border-radius: .75rem; padding: 1.25rem; min-width: 0; box-shadow: 0 1px 2px color-mix(in srgb, var(--foreground) 6%, transparent); }
    .stat .label { margin: 0; font-size: .8125rem; color: var(--muted-foreground); }
    .stat .value { margin: .25rem 0 0; font-size: 1.75rem; font-weight: 600; letter-spacing: -.02em; font-variant-numeric: tabular-nums; }
    .stat .value span { font-size: .875rem; font-weight: 400; color: var(--muted-foreground); margin-left: .25rem; }
    section { padding: 3rem 0 0; }
    h2 { font-size: 1.5rem; letter-spacing: -.02em; font-weight: 600; margin: 0 0 .5rem; }
    h3 { font-size: .9375rem; font-weight: 600; margin: 0; }
    .intro { color: var(--muted-foreground); max-width: 68ch; margin: 0 0 1.25rem; }
    .intro code, td code { color: var(--foreground); }
    .card-head { display: flex; align-items: center; justify-content: space-between; gap: .5rem; margin-bottom: .75rem; }
    .count { font-size: .75rem; font-weight: 600; padding: .125rem .5rem; border-radius: 999px; background: var(--primary); color: var(--primary-foreground); }
    .chips { list-style: none; margin: 0; padding: 0; display: flex; flex-wrap: wrap; gap: .375rem; }
    .chips li { padding: .125rem .5rem; border: 1px solid var(--border); border-radius: .375rem; background: var(--background); }
    .table { padding: 0; overflow-x: auto; }
    table { width: 100%; border-collapse: collapse; }
    th, td { text-align: left; padding: .625rem 1.25rem; border-bottom: 1px solid var(--border); white-space: nowrap; }
    th { font-size: .75rem; font-weight: 500; color: var(--muted-foreground); }
    tr:last-child td { border-bottom: 0; }
    td:first-child { white-space: normal; min-width: 12rem; }
    td.num, th.num { text-align: right; font-variant-numeric: tabular-nums; }
    tr.worse td { color: var(--danger); }
    .muted { color: var(--muted-foreground); }
    .link { display: block; text-decoration: none; transition: border-color .15s; }
    .link:hover { border-color: var(--input); }
    .chips li.mode-report { border-style: dashed; }
    .chips small { color: var(--muted-foreground); }
    .spark { display: block; margin-left: auto; overflow: visible; }
    .spark-line { fill: none; stroke: var(--foreground); stroke-width: 1.5; }
    .spark-floor { fill: none; stroke: var(--muted-foreground); stroke-width: 1; stroke-dasharray: 3 2; }
    .spark-end { fill: var(--foreground); }
    td.trend { width: 136px; }
    .ai { margin: 1rem 0 0; color: var(--muted-foreground); max-width: 68ch; }
    .gaps { margin: 0; padding-left: 1.25rem; }
    .gaps li { margin: .25rem 0; }
    .link p { margin: .375rem 0 0; color: var(--muted-foreground); }
    .link h3::after { content: " \\2197"; color: var(--muted-foreground); }
    footer { margin-top: 4rem; border-top: 1px solid var(--border); padding: 1.5rem 0 2.5rem; font-size: .8125rem; color: var(--muted-foreground); }
    @media (max-width: 640px) { header nav { display: none; } th, td { padding: .625rem .75rem; } td:first-child { min-width: 0; } header .btn.outline:not(.icon) { margin-left: auto; } .hero { padding-top: 2.5rem; } }
  </style>
</head>
<body>
  <header>
    <div class="wrap">
      <a class="brand" href="./"><span class="mark" aria-hidden="true">B</span>Bootstrap</a>
      <nav aria-label="Generated views"><a href="health/">Health</a><a href="architecture/">Architecture</a><a href="catalog/">Events</a></nav>
      <a class="btn outline" href="${REPOSITORY}">GitHub</a>
      <button class="btn outline icon" type="button" id="theme" aria-label="Switch between light and dark">&#9680;</button>
    </div>
  </header>

  <main class="wrap">
    <div class="hero">
      <a class="pill${worse ? ' worse' : ''}" href="health/"><span class="dot" aria-hidden="true"></span>${worse ? `${worse} signals worse than their floor` : 'Every signal at or above its floor'} on <code>${short}</code></a>
      <h1>Project health, kept as code</h1>
      <p class="lead">Bootstrap is a working app to start a new repository from: task lists whose changes notify people through an outbox, a .NET modular monolith run by Aspire, and a React app. Every claim about its health is a check that runs, and every number below is read from the last build of <code>main</code>.</p>
      <div class="actions">
        <a class="btn primary" href="health/">Open the health board</a>
        <a class="btn outline" href="${REPOSITORY}">Read the code</a>
      </div>
    </div>

    <div class="grid stats">
      ${stat('Blocking steps', number(blocking), `of ${steps.length}`)}
      ${stat('Floors that only rise', number(floors))}
      ${stat('Tests', number(tests?.value))}
      ${stat('Commits co-written by AI', number(ai?.value), ai?.value === null || ai?.value === undefined ? '' : '%')}
      ${stat('CI on main', number(duration?.value), duration?.value === undefined ? '' : 'min')}
    </div>${sentence ? `
    <p class="ai">${escape(sentence)}</p>` : ''}

    <section>
      <h2>Every check is a step</h2>
      <p class="intro"><code>aspire do ci</code> runs ${steps.length} steps in parallel, the same on a laptop and in CI. ${blocking} of them block: a failure fails the build. ${steps.length - blocking === 0 ? 'None only reports.' : `${steps.length - blocking} only ${steps.length - blocking === 1 ? 'reports' : 'report'}, with a dashed border.`} A step that cannot run says SKIP, and in CI a SKIP fails.</p>
      <div class="grid groups">${groupCards}
      </div>
    </section>

    <section>
      <h2>Floors that only rise</h2>
      <p class="intro"><code>health-baseline.json</code> holds ${floors} floors. The health step fails when a number falls below its floor, when a number has no floor, or when the baseline is looser than in the last commit. Raising a floor is a commit; lowering one fails. In the last build ${worse === 0 ? 'nothing got worse' : `${worse} signals got worse`}, and ${reportOnly} more signals were reported without a floor.</p>
      <div class="card table">
        <table>
          <thead><tr><th>Signal</th><th class="num">Last build</th><th class="num">Floor</th><th class="num">Trend</th></tr></thead>
          <tbody>${floorRows}
          </tbody>
        </table>
      </div>
    </section>${gaps.length ? `

    <section>
      <h2>Not yet in their mode</h2>
      <p class="intro">A practice runs in one of three modes: blocking (fails the build), threshold (held to a floor) or report (measured, never fails). <code>health-baseline.json</code> names the ones meant to be stricter than they are, and why.</p>
      <ul class="gaps">${gapItems}</ul>
    </section>` : ''}

    <section>
      <h2>DORA without deployment</h2>
      <p class="intro">The app is never deployed. A merge to <code>main</code> stands for a deployment: frequency, lead time from a change's first commit, failed changes from reverts, fix trailers and red CI, and time to restore as the time <code>main</code> stays red. They are reported, not gated, until there is enough history for a floor.</p>
      <div class="grid stats">${doraCards}</div>
    </section>

    <section>
      <h2>Generated from the code</h2>
      <p class="intro">Nothing here is drawn by hand. A step fails when a view no longer matches the code.</p>
      <div class="grid links">
        <a class="card link" href="health/"><h3>Health board</h3><p>Every signal against its floor, from the last CI run on main</p></a>
        <a class="card link" href="architecture/"><h3>Architecture views</h3><p>The LikeC4 model generated from the code</p></a>
        <a class="card link" href="catalog/"><h3>Event catalog</h3><p>The modules, their events and the decisions behind them</p></a>${published.specs ? `
        <a class="card link" href="specs/"><h3>Specifications</h3><p>The Gherkin scenarios of the last build, each one run against the app</p></a>` : ''}${published.sbom ? `
        <a class="card link" href="sbom/sbom.cdx.json"><h3>Software bill of materials</h3><p>Every package in CycloneDX, checked against the licence policy</p></a>` : ''}
      </div>
    </section>

    <footer>Built from <a href="${REPOSITORY}/commit/${escape(commit)}"><code>${short}</code></a>. MIT licensed.</footer>
  </main>
  <script>
    (() => {
      const root = document.documentElement;
      const dark = () => (root.dataset.theme ?? (matchMedia('(prefers-color-scheme: dark)').matches ? 'dark' : 'light')) === 'dark';
      document.getElementById('theme').addEventListener('click', () => { root.dataset.theme = dark() ? 'light' : 'dark'; });
    })();
  </script>
</body>
</html>
`;
}
