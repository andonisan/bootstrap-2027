#!/usr/bin/env node
import { spawnSync } from 'node:child_process';
import { existsSync, mkdirSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';
import { fileURLToPath } from 'node:url';

export const MAX_BLOCKS = 3;

const HELP = `The agent's Stop hook: it does not let the agent finish while a check of what it changed fails.

  node scripts/agent/stop.mjs < hook-input.json

.claude/settings.json runs it when the agent is about to stop. It reads the paths changed against the
merge base with origin/main (committed, staged, unstaged and untracked), picks the steps of
scripts/verify.mjs those paths need (STEPS_FOR, cheapest first) and runs them one by one with --step.
  exit 0   nothing changed, or every step passed: the agent may stop
  exit 2   a step failed: its name and the end of its output go to stderr, and the agent tries again
After ${MAX_BLOCKS} blocks in a row in one session it lets the agent stop and says, in systemMessage, which
step still fails: a person looks at it. The count lives in .verify/stop-hook/, which git ignores.`;

const TAIL = 40;

export const ALWAYS = ['agent-text', 'agent-settings', 'change-checks'];
export const STEPS_FOR = [
  [/^docs\/(decisions|practices)\//, ['decisions', 'practices']],
  [/(^|\/)GLOSSARY\.md$/, ['glossary']],
  [/^scripts\//, ['loop-test']],
  [/^apps\/web\//, ['web-lint', 'web-typecheck', 'web-test']],
  [/^(src|tests)\/|\.(cs|csproj|props|targets)$/, ['api-build', 'test-unit-small']],
];

export function stepsFor(paths) {
  if (!paths.length) return [];
  const steps = [...ALWAYS];
  for (const [pattern, ids] of STEPS_FOR)
    if (paths.some((path) => pattern.test(path))) steps.push(...ids.filter((id) => !steps.includes(id)));
  return steps;
}

const git = (root, ...args) => {
  const r = spawnSync('git', args, { cwd: root, encoding: 'utf8' });
  return r.status === 0 ? r.stdout : null;
};

export function changedPaths(root) {
  const base = git(root, 'rev-parse', '--verify', '-q', 'origin/main') ? git(root, 'merge-base', 'HEAD', 'origin/main')?.trim() : 'HEAD';
  const diff = git(root, 'diff', '--name-only', '-z', base ?? 'HEAD');
  const untracked = git(root, 'ls-files', '-z', '--others', '--exclude-standard');
  if (diff === null || untracked === null) throw new Error(`git could not list the changes against ${base ?? 'HEAD'}`);
  return [...new Set(`${diff}${untracked}`.split('\0').filter(Boolean))].sort();
}

export function firstFailure(root, steps, runStep) {
  for (const id of steps) {
    const { ok, output } = runStep(root, id);
    if (!ok) return { id, output: output.trimEnd().split('\n').slice(-TAIL).join('\n') };
  }
  return null;
}

export function verifyStep(root, id) {
  const r = spawnSync(process.execPath, [join(root, 'scripts/verify.mjs'), '--step', id], { cwd: root, encoding: 'utf8', maxBuffer: 64 * 1024 * 1024 });
  return { ok: r.status === 0, output: `${r.stdout ?? ''}${r.stderr ?? ''}` };
}

export function verdict(failure, blocksBefore) {
  if (!failure) return { code: 0, blocks: 0 };
  const blocks = blocksBefore + 1;
  const rerun = `node scripts/verify.mjs --step ${failure.id}`;
  if (blocks > MAX_BLOCKS)
    return { code: 0, blocks: 0, stdout: JSON.stringify({ systemMessage: `The step ${failure.id} still fails after ${MAX_BLOCKS} tries; the agent stopped anyway. Run \`${rerun}\` to see why.` }) };
  return { code: 2, blocks, stderr: `The step ${failure.id} fails on what you changed (try ${blocks} of ${MAX_BLOCKS}). Fix the code, never the check, and run \`${rerun}\` until it passes.\n\n${failure.output}\n` };
}

function readInput() {
  try {
    const text = readFileSync(0, 'utf8');
    return text.trim() ? JSON.parse(text) : {};
  } catch {
    return {};
  }
}

export function main({ root, input, runStep = verifyStep }) {
  const session = String(input.session_id ?? 'default').replace(/[^\w.-]/g, '_');
  const stateDir = join(root, '.verify', 'stop-hook');
  const stateFile = join(stateDir, `${session}.json`);
  const blocksBefore = existsSync(stateFile) ? JSON.parse(readFileSync(stateFile, 'utf8')).blocks ?? 0 : 0;
  const result = verdict(firstFailure(root, stepsFor(changedPaths(root)), runStep), blocksBefore);
  if (result.blocks) {
    mkdirSync(stateDir, { recursive: true });
    writeFileSync(stateFile, JSON.stringify({ blocks: result.blocks }));
  } else {
    rmSync(stateFile, { force: true });
  }
  return result;
}

if (process.argv[1] === fileURLToPath(import.meta.url)) {
  if (process.argv.includes('--help')) {
    console.log(HELP);
    process.exit(0);
  }
  try {
    const result = main({ root: process.env.CLAUDE_PROJECT_DIR ?? process.cwd(), input: readInput() });
    if (result.stdout) console.log(result.stdout);
    if (result.stderr) process.stderr.write(result.stderr);
    process.exit(result.code);
  } catch (error) {
    console.error(`stop.mjs: ${error.message}`);
    process.exit(1);
  }
}
