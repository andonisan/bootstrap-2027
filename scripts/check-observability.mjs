#!/usr/bin/env node
// Observability as code, checked: the telemetry catalog, the Grafana dashboards and their provisioning,
// the Prometheus config, the alert rules and their tests, and the collector config.
//
//   - Every query in a dashboard, an alert or a rule test may use only the metrics and labels that
//     observability/telemetry-catalog.json declares (the functional tests prove the API emits them).
//   - Every alert has a rule test where it fires and one where it stays silent.
//   - promtool checks the config, the rules and the dashboard queries, and runs the rule tests; the
//     collector validates its own config. Each runs as a CLI when on the PATH (mise install), else in
//     its pinned container (the tags in src/Bootstrap.AppHost/Observability.cs), else it is skipped.
//
// Exit 0 when everything passed, 1 on a failure, 3 when something was skipped (the reason is the last
// line). With CI set, a skip exits 1, as in scripts/verify.mjs.
import { spawnSync } from 'node:child_process';
import { existsSync, mkdirSync, readdirSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { join, relative } from 'node:path';
import { fileURLToPath } from 'node:url';
import { parse } from 'yaml';

const ROOT = fileURLToPath(new URL('..', import.meta.url));
const OBS = join(ROOT, 'observability');
const OUT = join(ROOT, '.verify', 'observability');
const APPHOST = join(ROOT, 'src/Bootstrap.AppHost/Observability.cs');

const failures = [];
const skips = [];
const fail = (where, message) => failures.push(`${where}: ${message}`);
const rel = (path) => relative(ROOT, path);
const filesIn = (dir, suffix) => (existsSync(dir) ? readdirSync(dir).filter((f) => f.endsWith(suffix)).sort().map((f) => join(dir, f)) : []);

function readJson(path) {
  try {
    return JSON.parse(readFileSync(path, 'utf8'));
  } catch (error) {
    fail(rel(path), `not valid JSON: ${error.message}`);
    return null;
  }
}

function readYaml(path) {
  try {
    return parse(readFileSync(path, 'utf8'));
  } catch (error) {
    fail(rel(path), `not valid YAML: ${error.message}`);
    return null;
  }
}

// --- The catalog, and the Prometheus series each metric becomes -------------------------------------

const UNIT_SUFFIX = { s: 'seconds', ms: 'milliseconds', By: 'bytes', '1': 'ratio' };
const TYPE_SUFFIXES = { counter: ['_total'], histogram: ['_bucket', '_count', '_sum'], gauge: [''], updowncounter: [''] };

function loadCatalog() {
  const path = join(OBS, 'telemetry-catalog.json');
  const catalog = readJson(path);
  const series = new Map();
  if (!catalog) return series;
  const resourceLabels = catalog.resourceLabels ?? [];
  for (const metric of catalog.metrics ?? []) {
    const suffixes = TYPE_SUFFIXES[metric.type];
    const unit = /^\{.*\}$/.test(metric.unit ?? '{}') ? null : UNIT_SUFFIX[metric.unit];
    if (!suffixes) fail(rel(path), `${metric.name}: unknown type "${metric.type}"`);
    else if (unit === undefined) fail(rel(path), `${metric.name}: unit "${metric.unit}" has no Prometheus suffix here; add it to UNIT_SUFFIX`);
    else {
      let base = metric.name.replace(/[^a-zA-Z0-9_:]/g, '_');
      if (unit && !base.endsWith(`_${unit}`)) base += `_${unit}`;
      for (const suffix of suffixes) {
        const labels = new Set([...(metric.labels ?? []), ...resourceLabels, ...(suffix === '_bucket' ? ['le'] : [])]);
        if (series.has(base + suffix)) fail(rel(path), `${base + suffix} is declared twice`);
        series.set(base + suffix, labels);
      }
    }
  }
  if (!Array.isArray(catalog.spans) || catalog.spans.length === 0) fail(rel(path), 'declares no spans');
  return series;
}

// --- PromQL: the metrics and labels a query uses ----------------------------------------------------

const PROMQL_WORDS = new Set(['sum', 'min', 'max', 'avg', 'group', 'stddev', 'stdvar', 'count', 'count_values', 'bottomk', 'topk',
  'quantile', 'limitk', 'limit_ratio', 'by', 'without', 'on', 'ignoring', 'group_left', 'group_right', 'and', 'or', 'unless',
  'bool', 'offset', 'atan2', 'inf', 'nan', 'Inf', 'NaN']);

/** Replaces Grafana's variables with values PromQL accepts, so promtool can parse the query. */
const withoutGrafanaVariables = (expr) => expr.replace(/\$__(rate_interval|interval|range)\b/g, '5m');

function usage(expr) {
  const metrics = new Set();
  const labels = [];
  let rest = withoutGrafanaVariables(expr).replace(/"(?:[^"\\]|\\.)*"|'(?:[^'\\]|\\.)*'/g, '""').replace(/\[[^\]]*\]/g, '');
  rest = rest.replace(/([a-zA-Z_:][\w:]*)?\s*\{([^}]*)\}/g, (_, metric, matchers) => {
    if (metric) metrics.add(metric);
    for (const [, label] of matchers.matchAll(/([a-zA-Z_]\w*)\s*(?:=~|!~|!=|=)/g)) labels.push({ label, metric });
    return ' ';
  });
  rest = rest.replace(/\b(by|without|on|ignoring|group_left|group_right)\s*\(([^)]*)\)/g, (_, _clause, list) => {
    for (const label of list.split(',').map((l) => l.trim()).filter(Boolean)) labels.push({ label, metric: null });
    return ' ';
  });
  for (const [, word] of rest.matchAll(/(?<![\w.:])([a-zA-Z_:][\w:]*)(?![\w:]|\s*\()/g)) if (!PROMQL_WORDS.has(word)) metrics.add(word);
  return { metrics, labels };
}

function checkQuery(where, expr, catalog) {
  if (typeof expr !== 'string' || !expr.trim()) return fail(where, 'empty query');
  const { metrics, labels } = usage(expr);
  if (metrics.size === 0) fail(where, `"${expr}" queries no metric`);
  for (const metric of metrics) if (!catalog.has(metric)) fail(where, `${metric} is not in observability/telemetry-catalog.json`);
  const known = [...metrics].filter((m) => catalog.has(m));
  for (const { label, metric } of labels) {
    const owners = metric ? [metric].filter((m) => catalog.has(m)) : known;
    if (owners.length && !owners.some((m) => catalog.get(m).has(label))) fail(where, `label ${label} is not declared for ${owners.join(', ')}`);
  }
}

// --- Grafana --------------------------------------------------------------------------------------

function provisionedDatasources() {
  const uids = new Set();
  for (const path of filesIn(join(OBS, 'grafana/provisioning/datasources'), '.yml')) {
    for (const source of readYaml(path)?.datasources ?? []) {
      if (!source.uid) fail(rel(path), `datasource ${source.name} has no uid, so dashboards cannot name it`);
      else uids.add(source.uid);
    }
  }
  if (uids.size === 0) fail('observability/grafana/provisioning/datasources', 'provisions no datasource');
  return uids;
}

const flatten = (panels) => (panels ?? []).flatMap((panel) => [panel, ...flatten(panel.panels)]);
const NO_QUERY_PANELS = new Set(['row', 'text', 'alertlist', 'dashlist', 'news']);

function checkDashboards(catalog) {
  const datasources = provisionedDatasources();
  const queries = [];
  const uids = new Set();
  const dashboards = filesIn(join(OBS, 'grafana/dashboards'), '.json');
  if (dashboards.length === 0) fail('observability/grafana/dashboards', 'holds no dashboard');
  for (const path of dashboards) {
    const dashboard = readJson(path);
    if (!dashboard) continue;
    const where = rel(path);
    if (!dashboard.uid || !dashboard.title) fail(where, 'needs a uid and a title');
    if (uids.has(dashboard.uid)) fail(where, `uid ${dashboard.uid} is used by another dashboard`);
    uids.add(dashboard.uid);
    const ids = new Set();
    const panels = flatten(dashboard.panels);
    if (panels.length === 0) fail(where, 'has no panels');
    for (const panel of panels) {
      const at = `${where} panel ${panel.id} "${panel.title}"`;
      if (ids.has(panel.id)) fail(at, 'repeats a panel id');
      ids.add(panel.id);
      if (NO_QUERY_PANELS.has(panel.type)) continue;
      if (!panel.targets?.length) fail(at, 'has no query');
      for (const target of panel.targets ?? []) {
        const uid = target.datasource?.uid ?? panel.datasource?.uid;
        if (!datasources.has(uid)) fail(at, `datasource uid "${uid}" is not provisioned`);
        checkQuery(at, target.expr, catalog);
        queries.push({ where: `${at} ${target.refId}`, expr: withoutGrafanaVariables(target.expr ?? '') });
      }
    }
  }
  return queries;
}

// --- Prometheus rules and their tests ---------------------------------------------------------------

function checkRules(catalog) {
  const alerts = new Map();
  const files = filesIn(join(OBS, 'prometheus/rules'), '.rules.yml');
  if (files.length === 0) fail('observability/prometheus/rules', 'holds no *.rules.yml');
  for (const path of files) {
    for (const group of readYaml(path)?.groups ?? []) {
      for (const rule of group.rules ?? []) {
        const name = rule.alert ?? rule.record;
        const where = `${rel(path)} ${name}`;
        checkQuery(where, rule.expr, catalog);
        if (!rule.alert) continue;
        if (alerts.has(rule.alert)) fail(where, 'is defined twice');
        if (!['page', 'ticket'].includes(rule.labels?.severity)) fail(where, 'needs labels.severity: page or ticket');
        if (!rule.annotations?.summary) fail(where, 'needs annotations.summary');
        alerts.set(rule.alert, { fires: false, silent: false });
      }
    }
  }
  return { alerts, files };
}

function checkRuleTests(catalog, { alerts, files }) {
  const tests = filesIn(join(OBS, 'prometheus/rules'), '.rules.test.yml');
  const covered = new Set();
  for (const path of tests) {
    const suite = readYaml(path);
    for (const ruleFile of suite?.rule_files ?? []) covered.add(join(OBS, 'prometheus/rules', ruleFile));
    for (const test of suite?.tests ?? []) {
      const where = `${rel(path)} "${test.name}"`;
      for (const input of test.input_series ?? []) checkQuery(where, input.series, catalog);
      for (const check of test.alert_rule_test ?? []) {
        const alert = alerts.get(check.alertname);
        if (!alert) fail(where, `tests ${check.alertname}, which no rule defines`);
        else if (check.exp_alerts?.length) alert.fires = true;
        else alert.silent = true;
      }
    }
  }
  for (const file of files) if (!covered.has(file)) fail(rel(file), 'no *.rules.test.yml lists it in rule_files');
  for (const [name, { fires, silent }] of alerts) {
    if (!fires) fail(name, 'has no rule test where it fires');
    if (!silent) fail(name, 'has no rule test where it stays silent');
  }
  return tests;
}

// --- The tools: CLI, else container, else skip ------------------------------------------------------

const quiet = (cmd, args) => spawnSync(cmd, args, { encoding: 'utf8', timeout: 30_000 }).status === 0;
const containers = ['docker', 'podman'].find((cli) => quiet(cli, ['info'])) ?? null;

function tag(constant) {
  const tags = Object.fromEntries([...readFileSync(APPHOST, 'utf8').matchAll(/(\w+Tag)\s*=\s*"([^"]+)"/g)].map(([, name, value]) => [name, value]));
  if (!tags[constant]) throw new Error(`${rel(APPHOST)} has no ${constant}`);
  return tags[constant];
}

function tool(cli, image, entrypoint, env = {}) {
  if (quiet(cli, ['--version'])) {
    return (args) => spawnSync(cli, args, { cwd: ROOT, stdio: 'inherit', env: { ...process.env, ...env } }).status === 0;
  }
  if (!containers) return null;
  const envArgs = Object.entries(env).flatMap(([key, value]) => ['-e', `${key}=${value}`]);
  return (args) => spawnSync(containers, ['run', '--rm', '-v', `${ROOT}:/work:Z`, '-w', '/work', ...envArgs, '--entrypoint', entrypoint, image, ...args],
    { cwd: ROOT, stdio: 'inherit' }).status === 0;
}

function runPromtool(queries, tests) {
  const promtool = tool('promtool', `docker.io/prom/prometheus:${tag('PrometheusTag')}`, 'promtool');
  if (!promtool) return skips.push('no promtool CLI and no container runtime: config, rules and rule tests not run through promtool');
  mkdirSync(OUT, { recursive: true });
  const dashboardRules = join(OUT, 'dashboard-queries.rules.yml');
  const rules = queries.map(({ expr }, i) => ({ record: `dashboard:query_${i}:check`, expr }));
  writeFileSync(dashboardRules, JSON.stringify({ groups: [{ name: 'dashboard-queries', rules }] }, null, 2));
  const steps = [
    ['check', 'config', '--lint-fatal', 'observability/prometheus/prometheus.yml'],
    ['check', 'rules', '--lint-fatal', ...filesIn(join(OBS, 'prometheus/rules'), '.rules.yml').map(rel)],
    ['check', 'rules', rel(dashboardRules)],
    ['test', 'rules', ...tests.map(rel)],
  ];
  for (const args of steps) if (!promtool(args)) fail('promtool', `promtool ${args.join(' ')} failed`);
  rmSync(OUT, { recursive: true, force: true });
}

function runCollectorValidate() {
  const env = { OTEL_EXPORTER_OTLP_ENDPOINT: 'https://host.docker.internal:4317', ASPIRE_API_KEY: 'check', PROMETHEUS_URL: 'http://prometheus:9090' };
  const collector = tool('otelcol-contrib', `docker.io/otel/opentelemetry-collector-contrib:${tag('CollectorTag')}`, '/otelcol-contrib', env);
  if (!collector) return skips.push('no otelcol-contrib CLI and no container runtime: the collector config was not validated');
  if (!collector(['validate', '--config=observability/otel-collector/config.yaml'])) fail('otel-collector', 'otelcol-contrib validate failed');
}

const catalog = loadCatalog();
const queries = checkDashboards(catalog);
const tests = checkRuleTests(catalog, checkRules(catalog));
runPromtool(queries, tests);
runCollectorValidate();

for (const failure of failures) console.error(`FAIL ${failure}`);
if (failures.length) process.exit(1);
console.log(`observability: ${catalog.size} catalog series, ${queries.length} dashboard queries, ${tests.length} rule test file(s)`);
if (skips.length) {
  console.log(`SKIP ${skips.join('; ')}`);
  process.exit(process.env.CI ? 1 : 3);
}
console.log('PASS observability as code');
