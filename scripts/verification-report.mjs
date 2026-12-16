#!/usr/bin/env node
import { spawnSync } from 'node:child_process';
import { readdirSync, readFileSync, writeFileSync } from 'node:fs';
import { basename, join } from 'node:path';

export const NAME = 'verification report';
const MARK = /^<!-- verification-report (\{.*\}) -->$/m;
const SHA = /^[0-9a-f]{40}$/;

const HELP = `The verification report: the verdict of every step of scripts/verify.mjs in a CI run, published to the
pull request's Artifacts tab and tied to the head commit it describes. Evidence of any other commit is refused.

  node scripts/verification-report.mjs render --head <sha> --tested <sha> --timings <dir> [--run <url>] --out <file>
      the report, from every timings.jsonl under <dir>; <tested> is the commit CI checked out
  node scripts/verification-report.mjs publish <pr> --head <sha> --file <file> [--repo <owner/repo>]
      publish it as "${NAME}" tied to <head>; refuses if the pull request is closed or its head moved
  node scripts/verification-report.mjs check <pr> [--repo <owner/repo>]
      exit 1 if the pull request has no report of its head, or any artifact describes another commit`;

export function latestVerdicts(lines) {
  const verdicts = new Map();
  for (const line of lines.split('\n').filter((l) => l.trim())) {
    const { id, result, ms } = JSON.parse(line);
    verdicts.set(id, { result, ms });
  }
  return verdicts;
}

const short = (sha) => (sha ? sha.slice(0, 7) : 'none');
const seconds = (ms) => `${(ms / 1000).toFixed(1)}s`;

export function render({ steps, verdicts, head, tested, sameTree, run }) {
  if (!SHA.test(head) || !SHA.test(tested)) throw new Error('--head and --tested take a full commit id');
  const rows = steps.map((step) => ({ step, ...(verdicts.get(step.id) ?? { result: 'not run', ms: null }) }));
  const count = (result) => rows.filter((r) => r.result === result).length;
  const failed = rows.filter((r) => r.result === 'FAIL');
  const tree = sameTree ? 'the same tree as the head' : 'not the tree of the head: the head merged into its base';
  return [
    `<!-- verification-report ${JSON.stringify({ head, tested, sameTree })} -->`,
    '',
    '# Verification report',
    '',
    `Head \`${short(head)}\`, tested as \`${short(tested)}\`, ${tree}.${run ? ` [The run](${run}).` : ''}`,
    '',
    `**${count('PASS')} passed, ${failed.length} failed, ${count('SKIP')} skipped, ${count('not run')} not run**, of ${rows.length} steps.`,
    '',
    ...(failed.length ? ['Failed:', '', ...failed.map((r) => `- \`${r.step.id}\`: ${r.step.name}`), ''] : []),
    '| Stage | Step | Verdict | Time |',
    '| --- | --- | --- | --- |',
    ...rows.map((r) => `| ${r.step.stage} | \`${r.step.id}\` | ${r.result} | ${r.ms === null ? '' : seconds(r.ms)} |`),
    '',
  ].join('\n');
}

export function markOf(body) {
  const found = MARK.exec(body ?? '');
  return found ? JSON.parse(found[1]) : null;
}

export function problems({ head, artifacts }) {
  const found = [];
  for (const artifact of artifacts)
    if (artifact.commit_oid !== head)
      found.push(`"${artifact.name}" describes ${artifact.commit_oid ? `commit ${short(artifact.commit_oid)}` : 'no commit'}, not the head ${short(head)}`);
  const report = artifacts.find((a) => a.name === NAME && a.commit_oid === head);
  if (!report) return [...found, `no "${NAME}" of the head ${short(head)}`];
  const mark = markOf(report.body);
  if (!mark) found.push(`"${NAME}" has no verification-report mark: it was not written by this script`);
  else if (mark.head !== head) found.push(`"${NAME}" is tied to the head ${short(head)} but reports on ${short(mark.head)}`);
  else if (!mark.sameTree) found.push(`"${NAME}" tested the head merged into its base, not the head: rebase the branch on its base`);
  return found;
}

function option(args, name) {
  const at = args.indexOf(name);
  return at >= 0 ? args[at + 1] : undefined;
}

function required(args, name) {
  const value = option(args, name);
  if (!value) throw new Error(`${name} is required`);
  return value;
}

function git(...args) {
  const r = spawnSync('git', args, { encoding: 'utf8' });
  if (r.status !== 0) throw new Error(`git ${args.join(' ')}: ${r.stderr.trim()}`);
  return r.stdout.trim();
}

function gh(...args) {
  const r = spawnSync('gh', ['api', ...args], { encoding: 'utf8' });
  if (r.status !== 0) throw new Error(`gh api ${args.join(' ')}: ${(r.stderr || r.stdout).trim()}`);
  return JSON.parse(r.stdout || 'null');
}

function repository(args) {
  const named = option(args, '--repo') ?? process.env.GITHUB_REPOSITORY;
  if (named) return named;
  const origin = /github\.com[:/]([\w.-]+\/[\w.-]+?)(?:\.git)?$/.exec(git('remote', 'get-url', 'origin'));
  if (!origin) throw new Error('origin is not a GitHub repository: pass --repo <owner/repo>');
  return origin[1];
}

function pullOf(args) {
  const number = args[1];
  if (!/^[1-9]\d*$/.test(number ?? '')) throw new Error('give the pull request number');
  return `repos/${repository(args)}/pulls/${number}`;
}

function artifactsOf(pull) {
  const all = [];
  for (let page = 1; ; page++) {
    const batch = gh(`${pull}/artifacts?commit_oid=all&per_page=100&page=${page}`);
    all.push(...batch);
    if (batch.length < 100) return all;
  }
}

function timingsUnder(dir) {
  return readdirSync(dir, { recursive: true })
    .filter((file) => basename(String(file)) === 'timings.jsonl')
    .map((file) => readFileSync(join(dir, String(file)), 'utf8'))
    .join('\n');
}

function main(args) {
  const command = args[0];
  if (command === 'render') {
    const head = required(args, '--head');
    const tested = required(args, '--tested');
    const list = spawnSync(process.execPath, [join(import.meta.dirname, 'verify.mjs'), '--list'], { encoding: 'utf8' });
    if (list.status !== 0) throw new Error(`verify.mjs --list: ${list.stderr.trim()}`);
    const sameTree = git('rev-parse', `${head}^{tree}`) === git('rev-parse', `${tested}^{tree}`);
    const report = render({ steps: JSON.parse(list.stdout), verdicts: latestVerdicts(timingsUnder(required(args, '--timings'))), head, tested, sameTree, run: option(args, '--run') });
    writeFileSync(required(args, '--out'), report);
    console.log(`wrote the report of ${short(head)} to ${option(args, '--out')}`);
    return 0;
  }
  if (command === 'publish') {
    const pull = pullOf(args);
    const head = required(args, '--head');
    const current = gh(pull);
    if (current.state !== 'open' || current.head.sha !== head)
      throw new Error(`the pull request is ${current.state} at ${short(current.head.sha)}, not open at ${short(head)}: nothing published`);
    gh('--method', 'PUT', `${pull}/artifacts/${encodeURIComponent(NAME)}`, '-f', 'type=generic', '-f', `commit_oid=${head}`, '-F', `body=@${required(args, '--file')}`);
    console.log(`published "${NAME}" for ${short(head)} to ${current.html_url}`);
    return 0;
  }
  if (command === 'check') {
    const pull = pullOf(args);
    const head = gh(pull).head.sha;
    const found = problems({ head, artifacts: artifactsOf(pull) });
    for (const problem of found) console.error(`FAIL ${problem}`);
    if (!found.length) console.log(`every artifact describes the head ${short(head)}, and "${NAME}" is among them`);
    return found.length ? 1 : 0;
  }
  console.error(HELP);
  return 2;
}

if (import.meta.main) {
  if (process.argv.includes('--help')) {
    console.log(HELP);
    process.exit(0);
  }
  try {
    process.exitCode = main(process.argv.slice(2));
  } catch (error) {
    console.error(`verification-report: ${error.message}`);
    process.exitCode = 2;
  }
}
