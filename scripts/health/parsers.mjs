import { methods, CC_MAX, CC_TARGET, CRAP_MAX } from '../check-complexity.mjs';
import { SKIP_PATTERNS, language } from '../change/inventory.mjs';

export const round = (n, digits = 2) => Math.round(n * 10 ** digits) / 10 ** digits;
export const median = (values) => {
  if (!values.length) return null;
  const sorted = [...values].sort((a, b) => a - b);
  const mid = Math.floor(sorted.length / 2);
  return sorted.length % 2 ? sorted[mid] : (sorted[mid - 1] + sorted[mid]) / 2;
};

export function coberturaPackages(xml) {
  const rates = {};
  for (const m of xml.matchAll(/<package\s+name="([^"]+)"\s+line-rate="([\d.]+)"/g)) rates[m[1]] = round(Number(m[2]) * 100);
  return rates;
}

export function coberturaTotal(xml) {
  const m = /<coverage[^>]*\sline-rate="([\d.]+)"/.exec(xml);
  if (!m) throw new Error('no line-rate on <coverage>');
  return round(Number(m[1]) * 100);
}

const DETECTED = new Set(['Killed', 'Timeout']);
const UNDETECTED = new Set(['Survived', 'NoCoverage']);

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

export function complexityOffenders(xml) {
  const all = methods(xml);
  if (!all.length) throw new Error('no methods in the coverage report');
  const offenders = all.filter((m) => m.cc > CC_MAX || m.crap > CRAP_MAX);
  const worst = [...all].sort((a, b) => b.crap - a.crap).slice(0, 3)
    .map((m) => `${m.method.split('.').slice(-2).join('.')} CC ${m.cc} CRAP ${round(m.crap, 1)}`);
  return { offenders: offenders.length, methods: all.length, worst, overTarget: all.filter((m) => m.cc > CC_TARGET).length };
}

export function duplication(json) {
  const total = JSON.parse(json).statistics?.total;
  if (!total) throw new Error('no statistics.total in the jscpd report');
  return { percentage: round(total.percentage), clones: total.clones, lines: total.lines };
}

export const valeAlerts = (json) => Object.values(JSON.parse(json)).reduce((sum, alerts) => sum + alerts.length, 0);

export function aislopIssues(json) {
  const report = JSON.parse(json);
  if (!report.engines) throw new Error('no engines in the aislop report');
  return Object.values(report.engines).filter((e) => !e.skipped).reduce((sum, e) => sum + e.issues, 0);
}

export function slopwatchIssues(json) {
  const total = JSON.parse(json).totalIssues;
  if (typeof total !== 'number') throw new Error('no totalIssues in the slopwatch report');
  return total;
}

export function nugetOutdated(json) {
  const report = JSON.parse(json);
  if (report.problems?.length) throw new Error(report.problems.map((p) => p.text).join('; '));
  const ids = new Set();
  for (const project of report.projects ?? [])
    for (const framework of project.frameworks ?? [])
      for (const pkg of [...(framework.topLevelPackages ?? []), ...(framework.transitivePackages ?? [])]) ids.add(pkg.id);
  return [...ids].sort();
}

export const pnpmOutdated = (json) => Object.keys(JSON.parse(json || '{}')).sort();

export function timings(jsonl) {
  const steps = {};
  for (const line of jsonl.split('\n').filter((l) => l.trim())) {
    const entry = JSON.parse(line);
    if (entry.id && typeof entry.ms === 'number') steps[entry.id] = entry;
  }
  return steps;
}

export function skippedLines(path, source) {
  const kind = language(path);
  if (!kind) return 0;
  return source.split('\n').filter((line) => SKIP_PATTERNS[kind].some((p) => p.test(line))).length;
}

const COMMENT = /^\s*(\/\/|\/\*|\*)/;
export function commentLines(source) {
  const lines = source.split('\n').filter((l) => l.trim() !== '');
  const comments = lines.filter((l) => COMMENT.test(l)).length;
  return { comments, code: lines.length - comments };
}

export function commentCount(output) {
  const m = /(\d+) comments, (\d+) with an expiry; (\d+) failures/.exec(output);
  if (!m) throw new Error('check-comments printed no count line');
  const [, comments, expiring, failures] = m.map(Number);
  return { comments, expiring, failures };
}
