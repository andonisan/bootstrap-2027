#!/usr/bin/env node
import { spawnSync } from 'node:child_process';
import { existsSync, readFileSync } from 'node:fs';
import { join, relative, resolve } from 'node:path';

const GITLEAKS_IMAGE = 'docker.io/zricethezav/gitleaks:v8.30.1';

const SEPARATOR = new Set([' ', '\t', '.', '_', '-']);

export function namePattern(name) {
  const words = name.trim().toLowerCase().split(/\s+/);
  const matchesAt = (text, start) => {
    let at = start;
    for (const [i, word] of words.entries()) {
      if (i > 0 && SEPARATOR.has(text[at]) && !text.startsWith(word, at)) at += 1;
      if (!text.startsWith(word, at)) return false;
      at += word.length;
    }
    return true;
  };
  return {
    test(value) {
      const text = value.toLowerCase();
      for (let at = text.indexOf(words[0]); at >= 0; at = text.indexOf(words[0], at + 1)) if (matchesAt(text, at)) return true;
      return false;
    },
  };
}

const run = (cwd, cmd, args, opts = {}) => spawnSync(cmd, args, { cwd, encoding: 'utf8', maxBuffer: 256 << 20, ...opts });
const git = (root, ...args) => {
  const r = run(root, 'git', args);
  if (r.status !== 0 && r.status !== 1) throw new Error(`git ${args[0]}: ${r.stderr.trim()}`);
  return r.stdout;
};

export function licenseFindings(root, config) {
  const findings = [];
  if (!config.licenseFiles.some((file) => existsSync(join(root, file)))) findings.push(`no license file (${config.licenseFiles.join(', ')})`);
  const readme = existsSync(join(root, 'README.md')) ? readFileSync(join(root, 'README.md'), 'utf8') : '';
  if (!/\blicen[cs]e\b/i.test(readme)) findings.push('README.md has no line about the license');
  return findings;
}

export function syntheticMerge(root, env = process.env) {
  if (!env.GITHUB_EVENT_NAME?.startsWith('pull_request')) return null;
  const parents = git(root, 'rev-list', '--parents', '-n', '1', 'HEAD').trim().split(' ');
  return parents.length === 3 ? parents[0] : null;
}

export function nameFindings(root, config, configPath, { identities = false, env = process.env } = {}) {
  const patterns = config.names.map((name) => [name, namePattern(name)]);
  const skip = relative(root, configPath);
  const findings = [];
  const files = git(root, 'ls-files', '-z', '-co', '--exclude-standard').split('\0').filter((f) => f && f !== skip);
  for (const file of files) {
    for (const [name, pattern] of patterns) if (pattern.test(file)) findings.push(`${file}: the path names "${name}"`);
    const path = join(root, file);
    if (!existsSync(path)) continue;
    const text = readFileSync(path);
    if (text.includes(0)) continue;
    text.toString('utf8').split('\n').forEach((line, i) => {
      for (const [name, pattern] of patterns) if (pattern.test(line)) findings.push(`${file}:${i + 1}: "${name}"`);
    });
  }
  const log = (format) => git(root, 'log', '--all', `--format=%H\x1f${format}\x1e`).split('\x1e').map((r) => r.trim()).filter(Boolean).map((r) => r.split('\x1f'));
  for (const [sha, message] of log('%B'))
    for (const [name, pattern] of patterns) if (pattern.test(message)) findings.push(`commit ${sha.slice(0, 7)}: its message names "${name}"`);
  if (identities) {
    const seen = new Set();
    const taggers = git(root, 'for-each-ref', 'refs/tags', '--format=%(taggername) %(taggeremail)').split('\n').map((t) => t.trim()).filter(Boolean);
    const merge = syntheticMerge(root, env);
    const people = log('%an <%ae>\x1f%cn <%ce>').filter(([sha]) => sha !== merge).flatMap(([, author, committer]) => [author, committer]);
    for (const who of [...people, ...taggers]) {
      if (seen.has(who)) continue;
      seen.add(who);
      for (const [name, pattern] of patterns) if (pattern.test(who)) findings.push(`an author, committer or tagger of the history names "${name}" (${who.replace(/<.*>/, '<…>')})`);
    }
  }
  return findings;
}

const answers = (cmd, args) => run(process.cwd(), cmd, args, { timeout: 30_000 }).status === 0;

export function gitleaks(root, { has = answers, exec = (cmd, args) => run(root, cmd, args, { stdio: 'inherit' }) } = {}) {
  const args = (dir) => ['git', dir, '--no-banner', '--redact', '--log-opts=--all', '--exit-code', '1'];
  let r;
  if (has('gitleaks', ['version'])) r = exec('gitleaks', args('.'));
  else {
    const containers = ['docker', 'podman'].find((cli) => has(cli, ['info']));
    if (!containers) return `no gitleaks CLI and no container runtime to run ${GITLEAKS_IMAGE}`;
    r = exec(containers, ['run', '--rm', '-v', `${root}:/src:ro,Z`, '-e', 'GIT_CONFIG_COUNT=1', '-e', 'GIT_CONFIG_KEY_0=safe.directory',
      '-e', 'GIT_CONFIG_VALUE_0=*', '--entrypoint', 'gitleaks', GITLEAKS_IMAGE, ...args('/src')]);
  }
  return r.status === 0 ? 'pass' : 'fail';
}

const HELP = `Whether the repository can be made public: a license and a README line about it, none of the names in
scripts/public-ready/config.json in the tracked files, their paths or the commit messages, and no secret
anywhere in the git history (gitleaks git, the CLI when installed, else its container).

  node scripts/check-public-ready.mjs [--identities] [--root <dir>] [--config <file>]
  --identities   also look for the names in every author, committer and tagger of the history, except the
                 merge commit GitHub makes for a pull request (GITHUB_EVENT_NAME pull_request, HEAD with two
                 parents): its author is the login that opened it, and it never reaches main, which takes a squash
                 or a rebase

Exit 0 ready, 1 a finding, 3 gitleaks could not run (the step prints SKIP).`;

if (import.meta.filename === process.argv[1]) {
  if (process.argv.includes('--help')) {
    console.log(HELP);
    process.exit(0);
  }
  const argv = process.argv.slice(2);
  const value = (flag, fallback) => (argv.includes(flag) ? resolve(argv[argv.indexOf(flag) + 1]) : fallback);
  const root = value('--root', resolve(import.meta.dirname, '..'));
  const configPath = value('--config', join(root, 'scripts/public-ready/config.json'));
  const config = JSON.parse(readFileSync(configPath, 'utf8'));
  const findings = [...licenseFindings(root, config), ...nameFindings(root, config, configPath, { identities: argv.includes('--identities') })];
  const leaks = gitleaks(root);
  if (leaks === 'fail') findings.push('gitleaks found a secret in the git history (see above)');
  for (const finding of findings) console.error(`FAIL ${finding}`);
  if (findings.length) process.exit(1);
  if (leaks !== 'pass') {
    console.log(`SKIP ${leaks}`);
    process.exit(3);
  }
  console.log(`PASS license, README, ${config.names.length} names and gitleaks over the whole history`);
}
