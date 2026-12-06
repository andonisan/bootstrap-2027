import { median, round } from './parsers.mjs';

const HOUR = 3_600_000;
const DAY = 24 * HOUR;
export const COMMIT_JOB = 'commit stage';

const signal = (id, name, unit, direction, value, detail, source) => ({ id, group: 'pipeline', name, unit, direction, value, detail, source });
const skipped = (id, name, unit, direction, source, reason) => ({ ...signal(id, name, unit, direction, null, '', source), skip: reason });

const minutes = (job) => (Date.parse(job.completed_at) - Date.parse(job.started_at)) / 60_000;

export function commitStage(jobs, where) {
  const name = 'Commit stage on GitHub Actions (build, small tests, analyzers, lint)';
  const source = `the "${COMMIT_JOB}" job of ci.yml, ${where}`;
  if (!jobs) return skipped('stage.commit-minutes', name, 'min', 'max', source, 'GitHub Actions did not answer');
  const job = jobs.find((j) => j.name === COMMIT_JOB && j.conclusion === 'success' && j.started_at && j.completed_at);
  return job
    ? signal('stage.commit-minutes', name, 'min', 'max', round(minutes(job), 1), `job ${job.id}`, source)
    : skipped('stage.commit-minutes', name, 'min', 'max', source, `no green "${COMMIT_JOB}" job ${where}`);
}

export function flakiness(runs, { last = 50 } = {}) {
  const source = 'GitHub Actions runs of ci.yml on main (run_attempt)';
  const done = (runs ?? []).filter((r) => r.status === 'completed' && ['success', 'failure'].includes(r.conclusion))
    .sort((a, b) => Date.parse(b.created_at) - Date.parse(a.created_at)).slice(0, last);
  if (!done.length) {
    const reason = runs ? 'no completed run of ci.yml on main yet' : 'GitHub Actions did not answer';
    return [skipped('flaky.reruns', 'Runs on main that needed a rerun', '%', 'max', source, reason),
      skipped('flaky.passed-on-retry', 'Runs on main that failed and then passed when rerun', '', 'max', source, reason)];
  }
  const rerun = done.filter((r) => (r.run_attempt ?? 1) > 1);
  const passed = rerun.filter((r) => r.conclusion === 'success');
  return [
    signal('flaky.reruns', 'Runs on main that needed a rerun', '%', 'max', round((rerun.length / done.length) * 100),
      `${rerun.length} of the last ${done.length} runs had more than one attempt`, source),
    signal('flaky.passed-on-retry', 'Runs on main that failed and then passed when rerun', '', 'max', passed.length,
      `${passed.length} of the last ${done.length} runs: ${passed.slice(0, 5).map((r) => `${r.id} (attempt ${r.run_attempt})`).join(', ') || 'none'}`, source),
  ];
}

export function branches(changes, active, { now = Date.now(), windowDays = 90 } = {}) {
  const source = 'git: first-parent merges into main, and the branches of origin not merged into it';
  const since = now - windowDays * DAY;
  const lives = changes.filter((c) => c.merge && c.committed >= since && c.members.length)
    .map((c) => (c.committed - Math.min(...c.members.map((m) => m.authored))) / HOUR);
  const direct = changes.filter((c) => !c.merge && c.committed >= since).length;
  const ages = active.map((b) => (now - b.firstAuthored) / HOUR);
  const all = [...lives, ...ages];
  return [
    signal('branches.active', 'Branches on origin not merged into main', '', 'max', active.length,
      active.length ? active.slice(0, 8).map((b) => `${b.name} (${round((now - b.firstAuthored) / DAY, 1)} d)`).join(', ') : 'none', source),
    signal('branches.median-life', 'Median life of a branch (merged in the last 90 days, or still open)', 'h', 'max', all.length ? round(median(all)) : 0,
      `${lives.length} merged and ${ages.length} open branches; ${direct} commits pushed straight to main${all.length ? `; longest ${round(Math.max(...all))} h` : ''}`, source),
  ];
}
