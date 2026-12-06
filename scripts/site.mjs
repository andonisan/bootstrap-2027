#!/usr/bin/env node
// The public site, for GitHub Pages: a dashboard at the root that renders the build's data and embeds the LikeC4
// views and the event catalog, which also keep their own paths next to the health board and the contracts.
// The pages job of .github/workflows/ci.yml runs it on main, after `aspire do ci`; on a laptop it runs after
// `aspire do ci` or `node scripts/health.mjs`, which write docs/health/.
//
//   node scripts/site.mjs [--health <dir>] [--out <dir>] [--base <path>] [--history <url or file>]
//   --health <dir>   the board and health.json (default: docs/health)
//   --reports <dir>  .verify/ of the same build, for the Gherkin report and the SBOM (default: .verify; skipped when absent)
//   --history <src>  the history.json published last, which this run extends (default: none, a history of one run);
//                    a missing or unreadable one starts a new history
//   --out <dir>      where the site goes (default: _site, which git ignores)
//   --base <path>    the path the site is served under (default: /bootstrap-2027/)
//
// Exit 1 when a part is missing or fails to build, when the catalog has a broken link, or when a file of the
// site holds a local path or a name of scripts/public-ready/config.json.
import { spawnSync } from 'node:child_process';
import { cpSync, existsSync, mkdirSync, mkdtempSync, readdirSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { homedir, tmpdir } from 'node:os';
import { dirname, extname, join, resolve } from 'node:path';
import { readDecisions } from './check-decisions.mjs';
import { readPractices } from './check-practices.mjs';
import { namePattern } from './check-public-ready.mjs';
import { renderBoard } from './health/board.mjs';
import { glossaryPath, glossaryTerms } from './model/glossary.mjs';
import { appendRun, emptyHistory, parseHistory } from './health/trend.mjs';
import { catalogConfig, rewriteDecisionLinks } from './site/catalog.mjs';
import { dashboardPage } from './site/dashboard.mjs';
import { parseFeature } from './site/gherkin.mjs';
import { supplyChain } from './site/supply.mjs';

const ROOT = resolve(import.meta.dirname, '..');
// At least a week old on 2026-12-05 (5.21.1 was not). Its dependencies resolve as of the same date, so every build
// installs the same tree without a lockfile in the repository.
const EVENTCATALOG = { core: '5.19.1', before: '2026-11-28T00:00:00Z' };
const TEXT = new Set(['.html', '.js', '.mjs', '.css', '.json', '.txt', '.xml', '.svg', '.md', '.map', '.webmanifest']);
const CATALOG_WORK = 'bootstrap-catalog-';
const QUIET = { ...process.env, EVENTCATALOG_TELEMETRY_DISABLED: '1', DO_NOT_TRACK: '1', NO_UPDATE_NOTIFIER: '1' };

function options(argv) {
  const opts = { health: join(ROOT, 'docs/health'), out: join(ROOT, '_site'), base: '/bootstrap-2027/', history: null, reports: join(ROOT, '.verify') };
  for (let i = 0; i < argv.length; i += 1) {
    if (['--health', '--out', '--base', '--history', '--reports'].includes(argv[i]) && argv[i + 1]) opts[argv[i].slice(2)] = argv[++i];
    else throw new Error(`unknown or incomplete option ${argv[i]}`);
  }
  if (!opts.base.startsWith('/') || !opts.base.endsWith('/')) throw new Error(`--base must start and end with /: ${opts.base}`);
  return { ...opts, health: resolve(opts.health), out: resolve(opts.out), reports: resolve(opts.reports) };
}

function sh(cmd, args, { cwd = ROOT, env = QUIET, capture = false } = {}) {
  const r = spawnSync(cmd, args, { cwd, env, encoding: 'utf8', maxBuffer: 64 << 20, stdio: capture ? 'pipe' : 'inherit' });
  if (r.status !== 0) throw new Error(`${cmd} ${args.join(' ')} failed${r.error ? `: ${r.error.message}` : ` with exit ${r.status}`}`);
  return r.stdout;
}

const readJson = (file) => JSON.parse(readFileSync(file, 'utf8'));

/** The number of terms in each module's GLOSSARY.md, by module name; a module without one is left out. */
const glossaryTermCounts = (model) => Object.fromEntries(model.modules.filter((m) => m.project && existsSync(join(ROOT, glossaryPath(m))))
  .map((m) => [m.name, glossaryTerms(readFileSync(join(ROOT, glossaryPath(m)), 'utf8')).length]));

const walk = (dir) => readdirSync(dir, { withFileTypes: true, recursive: true })
  .filter((entry) => entry.isFile()).map((entry) => join(entry.parentPath, entry.name));

/** The Gherkin living document and the SBOM with its licence verdicts, when this build produced them. */
function reports(from, to) {
  const parts = [
    [join(from, 'specs/specs.html'), join(to, 'specs/index.html')],
    [join(from, 'sbom/sbom.cdx.json'), join(to, 'sbom/sbom.cdx.json')],
    [join(from, 'sbom/licenses.json'), join(to, 'sbom/licenses.json')],
  ].filter(([source]) => existsSync(source));
  for (const [source, target] of parts) {
    mkdirSync(dirname(target), { recursive: true });
    cpSync(source, target);
  }
  return { specs: parts.some(([, target]) => target.endsWith('specs/index.html')), sbom: parts.some(([, target]) => target.endsWith('sbom.cdx.json')) };
}

function health(from, to) {
  for (const file of ['index.html', 'health.json']) {
    if (!existsSync(join(from, file))) throw new Error(`${join(from, file)} is missing: run aspire do ci or node scripts/health.mjs first`);
  }
  cpSync(from, to, { recursive: true });
  return readJson(join(from, 'health.json'));
}

function architecture(to, base) {
  sh('pnpm', ['exec', 'likec4', 'build', 'docs/architecture', '-o', to, '--base', `${base}architecture/`]);
}

function catalog(to, base) {
  const work = mkdtempSync(join(tmpdir(), CATALOG_WORK));
  try {
    cpSync(join(ROOT, 'docs/catalog'), work, { recursive: true });
    for (const file of walk(work).filter((f) => /\.mdx?$/.test(f))) writeFileSync(file, rewriteDecisionLinks(readFileSync(file, 'utf8')));
    writeFileSync(join(work, 'package.json'), `${JSON.stringify({ name: 'bootstrap-catalog', private: true, type: 'module', dependencies: { '@eventcatalog/core': EVENTCATALOG.core } }, null, 2)}\n`);
    writeFileSync(join(work, 'eventcatalog.config.js'), catalogConfig(`${base}catalog/`));
    sh('npm', ['install', `--before=${EVENTCATALOG.before}`, '--no-audit', '--no-fund', '--loglevel=error'], { cwd: work });
    sh(join(work, 'node_modules/.bin/eventcatalog'), ['build'], { cwd: work });
    cpSync(join(work, 'dist'), to, { recursive: true });
  } finally {
    rmSync(work, { recursive: true, force: true });
  }
}

/** The OpenAPI and AsyncAPI documents of docs/contracts, copied to contracts/ for download, and parsed for the dashboard. */
function contracts(to) {
  const files = { openApi: 'openapi.json', asyncApi: 'asyncapi.json' };
  mkdirSync(to, { recursive: true });
  return Object.fromEntries(Object.entries(files).map(([key, name]) => {
    const from = join(ROOT, 'docs/contracts', name);
    if (!existsSync(from)) throw new Error(`docs/contracts/${name} is missing: run node scripts/model.mjs`);
    cpSync(from, join(to, name));
    return [key, readJson(from)];
  }));
}

/** The history published last, or an empty one when there is none yet or it can't be read; never a failure. */
async function previousHistory(source) {
  if (!source) return emptyHistory();
  try {
    if (!/^https?:\/\//.test(source)) return existsSync(source) ? parseHistory(readFileSync(source, 'utf8')) : emptyHistory();
    const response = await fetch(source, { signal: AbortSignal.timeout(15_000), headers: { accept: 'application/json' } });
    if (!response.ok) {
      console.log(`site: no history at ${source} (HTTP ${response.status}); it starts with this run`);
      return emptyHistory();
    }
    return parseHistory(await response.text());
  } catch (error) {
    console.log(`site: could not read the history at ${source} (${error.message}); it starts with this run`);
    return emptyHistory();
  }
}

/** The decisions' frontmatter, as the dashboard lists them; one that does not parse is left to the decisions step. */
const decisions = () => readDecisions(ROOT).filter((decision) => !decision.error).map(({ file, data }) => ({
  file, id: data.id, title: data.title, status: data.status, date: data.date, enforcedBy: data['enforced-by'] ?? [], tags: data.tags ?? [], modules: data.modules ?? [],
}));

/** The practice sheets' frontmatter, as the dashboard lists them; one that does not parse is left to the practices step. */
const practices = () => readPractices(ROOT).filter((practice) => !practice.error).map(({ file, data }) => ({
  file, id: data.id, title: data.title, decisions: data.decisions ?? [], rules: data.rules ?? [], steps: data.steps ?? [], unenforcedReason: data['unenforced-reason'],
}));

function features() {
  const dir = 'tests/Bootstrap.Specs/Features';
  return readdirSync(join(ROOT, dir)).filter((name) => name.endsWith('.feature')).sort()
    .map((name) => ({ ...parseFeature(readFileSync(join(ROOT, dir, name), 'utf8')), file: `${dir}/${name}` }));
}

/** The packages and their licences, from the SBOM this build published; null without one. */
function supply(out, published) {
  if (!published.sbom) return null;
  const summary = join(out, 'sbom/licenses.json');
  return supplyChain({
    sbom: readJson(join(out, 'sbom/sbom.cdx.json')),
    summary: existsSync(summary) ? readJson(summary) : null,
    policy: readJson(join(ROOT, 'license-policy.json')),
  });
}

/** Nothing private leaves the laptop: no local path, no name that check-public-ready forbids. */
function leaks(out) {
  const paths = [ROOT, homedir(), CATALOG_WORK].map((p) => p.replace(/\/+$/, ''));
  const names = readJson(join(ROOT, 'scripts/public-ready/config.json')).names.map((name) => [name, namePattern(name)]);
  const found = [];
  for (const file of walk(out).filter((f) => TEXT.has(extname(f)))) {
    const text = readFileSync(file, 'utf8');
    for (const p of paths) if (text.includes(p)) found.push(`${file.slice(out.length + 1)}: a local path`);
    for (const [name, pattern] of names) if (pattern.test(text)) found.push(`${file.slice(out.length + 1)}: "${name}"`);
  }
  return found;
}

async function main() {
  const opts = options(process.argv.slice(2));
  rmSync(opts.out, { recursive: true, force: true });
  mkdirSync(opts.out, { recursive: true });
  const report = health(opts.health, join(opts.out, 'health'));
  const history = appendRun(await previousHistory(opts.history), report);
  writeFileSync(join(opts.out, 'health/history.json'), `${JSON.stringify(history)}\n`);
  writeFileSync(join(opts.out, 'health/index.html'), renderBoard(report, history));
  architecture(join(opts.out, 'architecture'), opts.base);
  catalog(join(opts.out, 'catalog'), opts.base);
  const published = reports(opts.reports, opts.out);
  const model = readJson(join(ROOT, 'docs/model/model.json'));
  writeFileSync(join(opts.out, 'index.html'), dashboardPage({
    published,
    contracts: contracts(join(opts.out, 'contracts')),
    model,
    glossaries: glossaryTermCounts(model),
    decisions: decisions(),
    practices: practices(),
    features: features(),
    supply: supply(opts.out, published),
    steps: JSON.parse(sh('node', ['scripts/verify.mjs', '--list'], { capture: true })),
    health: report,
    history,
    baseline: readJson(join(ROOT, 'health-baseline.json')),
    tokens: readFileSync(join(ROOT, 'apps/web/src/app/styles/tokens.css'), 'utf8'),
    commit: process.env.GITHUB_SHA ?? sh('git', ['rev-parse', 'HEAD'], { capture: true }).trim(),
    builtOn: new Date().toISOString(),
  }));
  const found = leaks(opts.out);
  if (found.length) throw new Error(`the site holds private text:\n  ${found.slice(0, 20).join('\n  ')}`);
  console.log(`site: ${opts.out}, served under ${opts.base}`);
}

try {
  await main();
} catch (error) {
  console.error(`site: ${error.message}`);
  process.exit(1);
}
