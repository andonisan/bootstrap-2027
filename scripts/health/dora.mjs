// DORA's four keys for a repository that never deploys: a merge or push to main stands for a deployment.
// docs/decisions/2026-12-05-health-and-dora-without-deployment.md says how each one is adapted.
import { spawnSync } from 'node:child_process';
import { median, round } from './parsers.mjs';

const HOUR = 3_600_000;
const DAY = 24 * HOUR;
const FIELD = '\x1f';
const RECORD = '\x1e';

function git(root, ...args) {
  const r = spawnSync('git', args, { cwd: root, encoding: 'utf8', maxBuffer: 256 << 20 });
  if (r.status !== 0) throw new Error(`git ${args[0]}: ${r.stderr.trim()}`);
  return r.stdout;
}

const records = (out) => out.split(RECORD).map((r) => r.replace(/^\n/, '')).filter(Boolean).map((r) => r.split(FIELD));

/** Every change that reached the ref through its first parents: a merge with its branch's commits, or a commit pushed straight. */
export function readHistory(root, ref) {
  const log = git(root, 'log', '--first-parent', `--format=%H${FIELD}%P${FIELD}%aI${FIELD}%cI${FIELD}%B${RECORD}`, ref);
  return records(log).map(([sha, parents, authored, committed, message]) => {
    const [first, second] = parents.split(' ');
    const members = second
      ? records(git(root, 'log', `--format=%H${FIELD}%aI${FIELD}%B${RECORD}`, `${first}..${second}`))
        .map(([memberSha, memberAuthored, memberMessage]) => ({ sha: memberSha, authored: Date.parse(memberAuthored), message: memberMessage }))
      : [];
    return { sha, merge: Boolean(second), committed: Date.parse(committed), authored: Date.parse(authored), message, members };
  }).reverse();
}

const REFERENCES = [/This reverts commit ([0-9a-f]{7,40})/g, /^Fixes:\s*([0-9a-f]{7,40})\b/gim];

/** The changes a later change reverted or fixed, by the sha a revert or a `Fixes:` trailer names, with when it was fixed. */
export function fixedByGit(changes) {
  const fixed = new Map();
  for (const change of changes) {
    const messages = [change.message, ...change.members.map((m) => m.message)];
    for (const message of messages)
      for (const pattern of REFERENCES)
        for (const [, ref] of message.matchAll(pattern)) {
          const broken = changes.find((c) => c !== change && (c.sha.startsWith(ref) || c.members.some((m) => m.sha.startsWith(ref))));
          if (broken && !fixed.has(broken.sha)) fixed.set(broken.sha, change.committed);
        }
  }
  return fixed;
}

/** The stretches during which main's CI stayed red, from the first red run to the next green one, in ms. */
export function redStretches(runs) {
  const done = runs.filter((r) => ['success', 'failure'].includes(r.conclusion))
    .sort((a, b) => Date.parse(a.created_at) - Date.parse(b.created_at));
  const stretches = [];
  let redSince = null;
  for (const run of done) {
    if (run.conclusion === 'failure') redSince ??= Date.parse(run.updated_at);
    else if (redSince !== null) {
      stretches.push(Date.parse(run.updated_at) - redSince);
      redSince = null;
    }
  }
  return { stretches, redNow: redSince !== null };
}

const signal = (id, name, unit, value, detail) => ({ id, group: 'dora', name, unit, direction: null, value, detail, source: '' });

/** The four keys over the last `windowDays`. `runs` are main's push runs of the CI workflow, or null when GitHub is not reachable. */
export function dora(changes, runs, { now = Date.now(), windowDays = 90 } = {}) {
  const since = now - windowDays * DAY;
  const recent = changes.filter((c) => c.committed >= since);
  const source = runs ? 'git first-parent history of main, and its GitHub Actions runs' : 'git first-parent history of main';
  const start = Math.max(since, changes[0]?.committed ?? now);
  const weeks = Math.max(1, (now - start) / (7 * DAY));

  const green = runs ? new Set(runs.filter((r) => r.conclusion === 'success').map((r) => r.head_sha)) : null;
  const deployed = green ? recent.filter((c) => green.has(c.sha)) : recent;
  const frequency = signal('dora.deployment-frequency', 'Deployment frequency (merges to main)', 'per week', round(deployed.length / weeks),
    `${deployed.length} ${green ? 'merges or pushes with green CI' : 'merges or pushes, CI status unknown'} in ${round(weeks, 1)} weeks`);

  const leads = recent.map((c) => (c.committed - Math.min(c.authored, ...c.members.map((m) => m.authored))) / HOUR);
  const lead = signal('dora.lead-time', 'Lead time for changes (first commit to main)', 'h', leads.length ? round(median(leads)) : null,
    leads.length ? `median of ${leads.length} changes; longest ${round(Math.max(...leads))} h` : 'no change in the window');

  const fixed = fixedByGit(changes);
  const red = runs ? new Set(runs.filter((r) => r.conclusion === 'failure').map((r) => r.head_sha)) : new Set();
  const failed = recent.filter((c) => fixed.has(c.sha) || red.has(c.sha));
  const failure = signal('dora.change-failure-rate', 'Change failure rate (reverted, fixed or red on main)', '%',
    recent.length ? round((failed.length / recent.length) * 100) : null, `${failed.length} of ${recent.length} changes`);

  let restores;
  let restoreDetail;
  if (runs) {
    const { stretches, redNow } = redStretches(runs.filter((r) => Date.parse(r.created_at) >= since));
    restores = stretches.map((ms) => ms / HOUR);
    restoreDetail = `${stretches.length} red stretches of main's CI${redNow ? '; main is red now' : ''}`;
  } else {
    restores = recent.filter((c) => fixed.has(c.sha)).map((c) => (fixed.get(c.sha) - c.committed) / HOUR);
    restoreDetail = `${restores.length} changes reverted or fixed, from the change to its fix`;
  }
  const restore = signal('dora.time-to-restore', 'Time to restore main', 'h', restores.length ? round(median(restores)) : null,
    restores.length ? `median; ${restoreDetail}` : `nothing to restore: ${restoreDetail}`);

  return [frequency, lead, failure, restore].map((s) => ({ ...s, source }));
}
