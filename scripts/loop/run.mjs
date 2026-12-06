#!/usr/bin/env node
import { spawnSync } from 'node:child_process';
import { existsSync, mkdtempSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { basename, dirname, join, resolve } from 'node:path';
import { issueDir, parseIssue, withoutCredentials } from './lib.mjs';

const HELP = `Runs the issue loop for one issue: context (reads the tracker), the Conductor flow (no tracker
credential), then shows what publish would write. Nothing reaches the tracker without publish --apply.

  node scripts/loop/run.mjs <issue> [--base <ref>] [--worktree <dir>] [--from <issue.json>] [--dry-run]`;
if (process.argv.includes('--help')) {
  console.log(HELP);
  process.exit(0);
}

const HERE = import.meta.dirname;
const FLOW = join(HERE, '..', '..', '.conductor', 'workflows', 'issue-loop.yaml');

function sh(cmd, args, opts = {}) {
  const r = spawnSync(cmd, args, { encoding: 'utf8', stdio: ['ignore', 'pipe', 'inherit'], ...opts });
  if (r.status !== 0) throw new Error(`${cmd} ${args.join(' ')} failed (${r.status ?? r.error?.code})`);
  return r.stdout.trim();
}

function options(argv) {
  const opts = { issue: parseIssue(argv[0]), base: null, worktree: null, from: null, dryRun: false };
  for (let i = 1; i < argv.length; i += 1) {
    if (argv[i] === '--dry-run') opts.dryRun = true;
    else if (['--base', '--worktree', '--from'].includes(argv[i]) && argv[i + 1]) opts[argv[i].slice(2)] = argv[++i];
    else throw new Error(`unknown or incomplete option ${argv[i]}`);
  }
  return opts;
}

function agentEnv() {
  const gitConfig = join(mkdtempSync(join(tmpdir(), 'loop-git-')), 'config');
  const name = sh('git', ['config', 'user.name']);
  const email = sh('git', ['config', 'user.email']);
  writeFileSync(gitConfig, `[user]\n\tname = ${name}\n\temail = ${email}\n`);
  return { ...withoutCredentials(process.env, { keepModel: true }), GIT_CONFIG_GLOBAL: gitConfig, GH_CONFIG_DIR: mkdtempSync(join(tmpdir(), 'loop-gh-')) };
}

try {
  const opts = options(process.argv.slice(2));
  const root = sh('git', ['rev-parse', '--show-toplevel']);
  const baseRef = opts.base ?? (spawnSync('git', ['rev-parse', '--verify', '-q', 'origin/main']).status === 0 ? 'origin/main' : 'main');
  const base = sh('git', ['rev-parse', '--verify', `${baseRef}^{commit}`]);
  const worktree = resolve(opts.worktree ?? join(dirname(root), `${basename(root)}-loop-${opts.issue}`));
  if (!existsSync(worktree)) sh('git', ['worktree', 'add', '-q', '-b', `loop/${opts.issue}`, worktree, base]);
  sh(process.execPath, [join(HERE, 'context.mjs'), String(opts.issue), ...(opts.from ? ['--from', resolve(opts.from)] : [])], { cwd: worktree });
  const flow = spawnSync('conductor', ['--silent', 'run', FLOW, '-i', `issue=${opts.issue}`, '-i', `worktree=${worktree}`, '-i', `base=${base}`, ...(opts.dryRun ? ['--dry-run'] : [])],
    { cwd: worktree, env: agentEnv(), encoding: 'utf8', stdio: ['ignore', 'pipe', 'inherit'] });
  if (flow.status !== 0) throw new Error(`conductor exited ${flow.status ?? flow.error?.code}`);
  if (opts.dryRun) process.stdout.write(flow.stdout);
  else {
    writeFileSync(join(issueDir(opts.issue, worktree), 'result.json'), flow.stdout);
    spawnSync(process.execPath, [join(HERE, 'publish.mjs'), String(opts.issue)], { cwd: worktree, stdio: 'inherit' });
  }
} catch (error) {
  console.error(`run.mjs: ${error.message}`);
  process.exit(1);
}
