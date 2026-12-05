// Readers for the reports the pipeline leaves behind. Each takes the report's text and returns numbers;
// none of them touches the disk, so the tests feed them fixtures.
import { methods, CC_MAX, CRAP_MAX } from '../check-complexity.mjs';
import { SKIP_PATTERNS, language } from '../change/inventory.mjs';

export const round = (n, digits = 2) => Math.round(n * 10 ** digits) / 10 ** digits;
export const median = (values) => {
  if (!values.length) return null;
  const sorted = [...values].sort((a, b) => a - b);
  const mid = Math.floor(sorted.length / 2);
  return sorted.length % 2 ? sorted[mid] : (sorted[mid - 1] + sorted[mid]) / 2;
};

/** Line coverage per package (assembly) of a Cobertura report, in percent. */
export function coberturaPackages(xml) {
  const rates = {};
  for (const m of xml.matchAll(/<package\s+name="([^"]+)"\s+line-rate="([\d.]+)"/g)) rates[m[1]] = round(Number(m[2]) * 100);
  return rates;
}

/** Line coverage of the whole Cobertura report, in percent. */
export function coberturaTotal(xml) {
  const m = /<coverage[^>]*\sline-rate="([\d.]+)"/.exec(xml);
  if (!m) throw new Error('no line-rate on <coverage>');
  return round(Number(m[1]) * 100);
}

const DETECTED = new Set(['Killed', 'Timeout']);
const UNDETECTED = new Set(['Survived', 'NoCoverage']);

/** Mutation score of a mutation-testing-report-schema report (Stryker.NET and StrykerJS): detected / (detected + undetected). */
export function mutationScore(json) {
  const report = typeof json === 'string' ? JSON.parse(json) : json;
  const counts = { detected: 0, undetected: 0, survived: 0, noCoverage: 0 };
  for (const file of Object.values(report.files ?? {}))
    for (const mutant of file.mutants ?? []) {
      if (DETECTED.has(mutant.status)) counts.detected += 1;
      else if (UNDETECTED.has(mutant.status)) {
        counts.undetected += 1;
        if (mutant.status === 'Survived') counts.survived += 1;
        else counts.noCoverage += 1;
      }
    }
  const total = counts.detected + counts.undetected;
  if (!total) throw new Error('no valid mutants in the report');
  return { score: round((counts.detected / total) * 100), ...counts };
}

/** Methods over the complexity gate's limits, worst CRAP first. */
export function complexityOffenders(xml) {
  const all = methods(xml);
  if (!all.length) throw new Error('no methods in the coverage report');
  const offenders = all.filter((m) => m.cc > CC_MAX || m.crap > CRAP_MAX);
  const worst = [...all].sort((a, b) => b.crap - a.crap).slice(0, 3)
    .map((m) => `${m.method.split('.').slice(-2).join('.')} CC ${m.cc} CRAP ${round(m.crap, 1)}`);
  return { offenders: offenders.length, methods: all.length, worst };
}

/** jscpd's JSON report: duplicated lines in percent. */
export function duplication(json) {
  const total = JSON.parse(json).statistics?.total;
  if (!total) throw new Error('no statistics.total in the jscpd report');
  return { percentage: round(total.percentage), clones: total.clones, lines: total.lines };
}

/** Vale's --output=JSON: alerts per file. */
export const valeAlerts = (json) => Object.values(JSON.parse(json)).reduce((sum, alerts) => sum + alerts.length, 0);

/** aislop scan --json: the issues of every engine that ran. */
export function aislopIssues(json) {
  const report = JSON.parse(json);
  if (!report.engines) throw new Error('no engines in the aislop report');
  return Object.values(report.engines).filter((e) => !e.skipped).reduce((sum, e) => sum + e.issues, 0);
}

/** slopwatch analyze -o json. */
export function slopwatchIssues(json) {
  const total = JSON.parse(json).totalIssues;
  if (typeof total !== 'number') throw new Error('no totalIssues in the slopwatch report');
  return total;
}

/** dotnet list package --outdated --format json: the distinct packages with a newer version. */
export function nugetOutdated(json) {
  const report = JSON.parse(json);
  if (report.problems?.length) throw new Error(report.problems.map((p) => p.text).join('; '));
  const ids = new Set();
  for (const project of report.projects ?? [])
    for (const framework of project.frameworks ?? [])
      for (const pkg of [...(framework.topLevelPackages ?? []), ...(framework.transitivePackages ?? [])]) ids.add(pkg.id);
  return [...ids].sort();
}

/** pnpm outdated -r --format json: an object keyed by package name. */
export const pnpmOutdated = (json) => Object.keys(JSON.parse(json || '{}')).sort();

/** The timings file the pipeline appends to, one JSON object per line: { id, result, ms }. The last line per step wins. */
export function timings(jsonl) {
  const steps = {};
  for (const line of jsonl.split('\n').filter((l) => l.trim())) {
    const entry = JSON.parse(line);
    if (entry.id && typeof entry.ms === 'number') steps[entry.id] = entry;
  }
  return steps;
}

/** Lines of a test file that skip a test, by the patterns the change checks use. */
export function skippedLines(path, source) {
  const kind = language(path);
  if (!kind) return 0;
  return source.split('\n').filter((line) => SKIP_PATTERNS[kind].some((p) => p.test(line))).length;
}

const COMMENT = /^\s*(\/\/|\/\*|\*)/;
/** Comment and code lines of a source file, the way the comment budget counts them. */
export function commentLines(source) {
  const lines = source.split('\n').filter((l) => l.trim() !== '');
  const comments = lines.filter((l) => COMMENT.test(l)).length;
  return { comments, code: lines.length - comments };
}

/** The last line of check-comments.mjs: "... N code lines and M comment lines added; budget B". */
export function commentBudget(output) {
  const m = /(\d+) code lines and (\d+) comment lines added; budget (\d+)/.exec(output);
  if (!m) throw new Error('check-comments printed no budget line');
  const [, code, comments, budget] = m.map(Number);
  return { code, comments, budget, used: round((comments / budget) * 100) };
}
