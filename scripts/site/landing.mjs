// The pure parts of scripts/site.mjs: the landing page, the step groups it shows, the catalog's config and the
// rewrite of the catalog's links to the decisions. No file system here, so scripts/site/site.test.mjs runs them.

export const REPOSITORY = 'https://github.com/andonisan/bootstrap-2027';

// Every step of scripts/verify.mjs belongs to one group. A step with no group fails the build of the site.
export const STEP_GROUPS = [
  ['Build and tests', ['install', 'web-typecheck', 'web-test', 'web-build', 'api-restore', 'api-build', 'test-unit',
    'test-functional', 'test-chaos', 'e2e', 'loop-test', 'change-checks']],
  ['Coverage and mutation', ['api-coverage', 'mutation-api', 'mutation-web']],
  ['Architecture and analyzers', ['web-lint', 'web-fsd', 'test-architecture', 'test-analyzers', 'sonar-rules', 'complexity',
    'duplication', 'modules-diagram', 'module-coupling', 'contrast']],
  ['Anti-slop and prose', ['slopwatch', 'aislop', 'prose', 'slopcheck', 'ai-guard', 'comments', 'markdown', 'pr-template']],
  ['Security', ['semgrep', 'gitleaks', 'trivy', 'loop-lint']],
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

/**
 * The landing page. Every number on it is read from the build: the steps from `verify.mjs --list`, the signals
 * from docs/health/health.json, the floors from health-baseline.json. `tokens` is apps/web's tokens.css.
 */
export function landingPage({ steps, health, baseline, tokens, commit }) {
  const groups = groupSteps(steps);
  const floors = Object.keys(baseline.floors).length;
  const reportOnly = health.signals.filter((signal) => !signal.floor).length;
  const worse = health.failures.length;
  const groupRows = groups.map(({ name, steps: members }) =>
    `<li><strong>${escape(name)}</strong> <span class="muted">${members.length}: ${members.map((step) => `<code>${escape(step.id)}</code>`).join(' ')}</span></li>`).join('\n          ');
  const short = escape(commit.slice(0, 7));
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
    body { margin: 0; background: var(--background); color: var(--foreground); font: 16px/1.55 ui-sans-serif, system-ui, sans-serif; }
    main { max-width: 768px; margin: 0 auto; padding: 2.5rem 1rem 3rem; }
    h1 { font-size: 1.6rem; font-weight: 600; margin: 0 0 .5rem; }
    h2 { font-size: 1.15rem; font-weight: 600; margin: 0 0 .35rem; }
    p { margin: .35rem 0; }
    section { background: var(--surface); border: 1px solid var(--border); border-radius: .5rem; padding: 1rem 1.1rem; margin-top: 1rem; }
    ul { margin: .5rem 0 0; padding-left: 1.1rem; }
    li { margin: .3rem 0; }
    code { font: .85em ui-monospace, SFMono-Regular, Menlo, monospace; }
    .muted { color: var(--muted-foreground); }
    a { color: var(--foreground); text-underline-offset: .2em; }
    a:focus-visible { outline: 2px solid var(--ring); outline-offset: 2px; border-radius: .2rem; }
    nav ul { list-style: none; padding: 0; display: grid; gap: .5rem; }
    nav a { display: block; padding: .6rem .8rem; border: 1px solid var(--input); border-radius: .375rem; text-decoration: none; }
    nav a span { display: block; color: var(--muted-foreground); font-size: .875rem; }
    footer { margin-top: 1.5rem; font-size: .8rem; }
  </style>
</head>
<body>
  <main>
    <h1>Bootstrap</h1>
    <p>A working app to start a new repository from: task lists whose changes notify people through an outbox. A .NET modular monolith run by Aspire, and a React app. This site shows how its health is kept as code.</p>

    <section>
      <h2>Every check is a step</h2>
      <p><code>aspire do ci</code> runs ${steps.length} steps in parallel, the same on a laptop and in CI. A step that cannot run says SKIP, and in CI a SKIP fails.</p>
      <ul>
          ${groupRows}
      </ul>
    </section>

    <section>
      <h2>Floors that only rise</h2>
      <p><code>health-baseline.json</code> holds ${floors} floors. The health step fails when a number falls below its floor, when a number has no floor, or when the baseline is looser than in the last commit. Raising a floor is a commit; lowering one fails. In the last build ${worse === 0 ? 'nothing got worse' : `${worse} signals got worse`}, and ${reportOnly} more signals were reported without a floor.</p>
    </section>

    <section>
      <h2>DORA without deployment</h2>
      <p>The app is never deployed. A merge to <code>main</code> stands for a deployment: frequency, lead time from a change's first commit, failed changes from reverts, fix trailers and red CI, and time to restore as the time <code>main</code> stays red. They are reported, not gated, until there is enough history for a floor.</p>
    </section>

    <nav aria-label="Generated views">
      <ul>
        <li><a href="health/">Health board<span>Every signal against its floor, from the last CI run on main</span></a></li>
        <li><a href="architecture/">Architecture views<span>The LikeC4 model generated from the code</span></a></li>
        <li><a href="catalog/">Event catalog<span>The modules, their events and the decisions behind them</span></a></li>
        <li><a href="${REPOSITORY}">The repository<span>The code, the checks and the decisions</span></a></li>
      </ul>
    </nav>

    <footer class="muted">Built from <a href="${REPOSITORY}/commit/${escape(commit)}"><code>${short}</code></a>. Every number on this page is read from that build.</footer>
  </main>
</body>
</html>
`;
}
