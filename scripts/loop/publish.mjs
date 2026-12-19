#!/usr/bin/env node
import { spawnSync } from 'node:child_process';
import { existsSync, lstatSync, readdirSync, readFileSync } from 'node:fs';
import { join, relative } from 'node:path';
import { DONE_SCHEMA, issueDir, parseIssue, STAGES, validate } from './lib.mjs';

export const STATUS_LABELS = ['status:needs-refinement', 'status:holding', 'status:reviewed'];
export const PROTECTED = [/^\.github\//, /^\.conductor\//, /^\.agents\//, /^\.claude\//, /^scripts\/(loop|change|agent)\//,
  /^scripts\/(check-change|check-agent-settings|lint-loop|verify)\.mjs$/, /^src\/Bootstrap\.AppHost\/CiPipeline\.cs$/, /^(quality\.config\.json|mise\.toml|\.yamllint\.yaml)$/];
const MAX_BYTES = 65_536;

export function latestRecords(dir) {
  const history = join(dir, 'history');
  if (!existsSync(history)) return {};
  const latest = {};
  for (const file of readdirSync(history).filter((f) => f.endsWith('.done.json')).sort()) {
    const { ok, why } = validate(DONE_SCHEMA, join(history, file));
    if (!ok) throw new Error(`history/${file} does not match the schema: ${why}`);
    const record = JSON.parse(readFileSync(join(history, file), 'utf8'));
    latest[record.stage] = record;
  }
  return latest;
}

export function statusLabel(result) {
  if (result.refine === 'gaps') return 'status:needs-refinement';
  if (result.retro === 'next') return 'status:reviewed';
  return 'status:holding';
}

function checkedFile(root, issue, file) {
  const folder = `.loop/${issue}/`;
  if (!file.startsWith(folder) || !/^[a-z0-9-]+\.md$/.test(file.slice(folder.length))) throw new Error(`${file} is not a file of ${folder}`);
  const stat = lstatSync(join(root, file));
  if (!stat.isFile()) throw new Error(`${file} is not a regular file`);
  if (stat.size > MAX_BYTES) throw new Error(`${file} is over ${MAX_BYTES} bytes`);
  return file;
}

export function plan({ root, issue, title, result, records, changed = [] }) {
  const guarded = changed.filter((path) => PROTECTED.some((p) => p.test(path)));
  if (guarded.length) throw new Error(`the branch changes protected paths, which a person changes: ${guarded.join(', ')}`);
  const proposals = STAGES.flatMap((stage) => (records[stage]?.proposals ?? []).map((p) => ({ ...p, file: checkedFile(root, issue, p.file) })));
  const of = (type) => proposals.filter((p) => p.type === type);
  const reviewed = result.retro === 'next';
  const branch = `loop/${issue}`;
  const commands = [];
  for (const p of of('issue-body')) commands.push(['gh', 'issue', 'edit', String(issue), '--body-file', p.file]);
  for (const p of of('issue-comment')) commands.push(['gh', 'issue', 'comment', String(issue), '--body-file', p.file]);
  for (const p of reviewed ? of('pull-request-body') : []) {
    commands.push(['git', 'push', 'origin', `HEAD:refs/heads/${branch}`]);
    commands.push(['gh', 'pr', 'create', '--draft', '--head', branch, '--title', title, '--body-file', p.file]);
  }
  for (const p of of('review-comment'))
    commands.push(reviewed ? ['gh', 'pr', 'comment', branch, '--body-file', p.file] : ['gh', 'issue', 'comment', String(issue), '--body-file', p.file]);
  const label = statusLabel(result);
  commands.push(['gh', 'issue', 'edit', String(issue), '--add-label', label, '--remove-label', STATUS_LABELS.filter((l) => l !== label).join(',')]);
  return commands;
}

const HELP = `The only step that writes to the tracker. It reads what the run proposed (its done records and
result.json), checks every file it would publish, and prints the commands. --apply runs them with the
person's credential. Run it in the issue's worktree. It refuses a branch that changes what judges the
loop (PROTECTED), whatever its seam says.

  node scripts/loop/publish.mjs <issue> [--apply]`;

if (import.meta.main) {
  if (process.argv.includes('--help')) {
    console.log(HELP);
    process.exit(0);
  }
  try {
    const [issueText, flag] = process.argv.slice(2);
    const issue = parseIssue(issueText);
    const root = process.cwd();
    const dir = issueDir(issue, root);
    const result = JSON.parse(readFileSync(join(dir, 'result.json'), 'utf8'));
    const { title } = JSON.parse(readFileSync(join(dir, 'issue.json'), 'utf8'));
    const changed = spawnSync('git', ['diff', '--name-only', '-z', `${result.base}...HEAD`], { cwd: root, encoding: 'utf8' });
    if (changed.status !== 0) throw new Error(`cannot diff the branch against ${result.base}: ${changed.stderr}`);
    const commands = plan({ root, issue, title, result, records: latestRecords(dir), changed: changed.stdout.split('\0').filter(Boolean) });
    console.log(`${flag === '--apply' ? 'publishing' : 'would publish (add --apply to run)'} for #${issue}, from ${relative(root, dir)}:`);
    for (const [cmd, ...args] of commands) {
      console.log(`  ${cmd} ${args.map((a) => (/[\s,]/.test(a) ? JSON.stringify(a) : a)).join(' ')}`);
      if (flag !== '--apply') continue;
      const r = spawnSync(cmd, args, { cwd: root, stdio: 'inherit' });
      if (r.status !== 0) throw new Error(`${cmd} ${args[0]} failed; nothing after it was written`);
    }
  } catch (error) {
    console.error(`publish.mjs: ${error.message}`);
    process.exit(1);
  }
}
