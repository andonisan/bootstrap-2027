import assert from 'node:assert/strict';
import { spawnSync } from 'node:child_process';
import { chmodSync, mkdirSync, mkdtempSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { delimiter, join } from 'node:path';
import { test } from 'node:test';
import { gitleaks, licenseFindings, namePattern, nameFindings } from '../check-public-ready.mjs';

const CLI = join(import.meta.dirname, '..', 'check-public-ready.mjs');
const CONFIG = { licenseFiles: ['LICENSE'], names: ['acme widgets', 'zorblax'] };

function repo(files, { email = 'fixture@example.invalid', message = 'first' } = {}) {
  const root = mkdtempSync(join(tmpdir(), 'public-ready-'));
  const git = (...args) => {
    const r = spawnSync('git', ['-c', 'user.name=fixture', '-c', `user.email=${email}`, '-c', 'commit.gpgsign=false', ...args], { cwd: root, encoding: 'utf8' });
    assert.equal(r.status, 0, r.stderr);
  };
  git('init', '-q', '-b', 'main');
  for (const [file, text] of Object.entries({ 'config.json': JSON.stringify(CONFIG), ...files })) {
    mkdirSync(join(root, file, '..'), { recursive: true });
    writeFileSync(join(root, file), text);
  }
  git('add', '-A');
  git('commit', '-q', '-m', message);
  return root;
}

const READY = { LICENSE: 'MIT License\n', 'README.md': '# x\n\n## License\n\nMIT.\n' };

test('a name matches with or without its spaces, dots, dashes or underscores, in any case', () => {
  const p = namePattern('acme widgets');
  for (const text of ['Acme Widgets', 'acmewidgets', 'ACME-widgets', 'acme_widgets', 'acme.widgets']) assert.ok(p.test(text), text);
  assert.ok(!p.test('acme  widgets'), 'two spaces are not one separator');
  assert.ok(namePattern('a+b').test('A+B'), 'regex characters are literal');
});

test('the license file and the README line', () => {
  assert.deepEqual(licenseFindings(repo(READY), CONFIG), []);
  assert.deepEqual(licenseFindings(repo({ 'README.md': '# x\n' }), CONFIG), ['no license file (LICENSE)', 'README.md has no line about the license']);
});

test('names in a file, a path and a commit message are found; the config itself is not', () => {
  const root = repo({ ...READY, 'docs/notes.md': 'line\nmigrated from AcmeWidgets\n', 'src/zorblax/a.txt': 'x' }, { message: 'Copied from zorblax' });
  const findings = nameFindings(root, CONFIG, join(root, 'config.json'));
  assert.deepEqual(findings.map((f) => f.replace(/commit \w+/, 'commit <sha>')), [
    'docs/notes.md:2: "acme widgets"',
    'src/zorblax/a.txt: the path names "zorblax"',
    'commit <sha>: its message names "zorblax"',
  ]);
  const clean = repo(READY);
  assert.deepEqual(nameFindings(clean, CONFIG, join(clean, 'config.json')), []);
});

test('authors and committers are checked only with --identities, and their address is not printed', () => {
  const root = repo(READY, { email: 'someone@zorblax.example' });
  assert.deepEqual(nameFindings(root, CONFIG, join(root, 'config.json')), []);
  assert.deepEqual(nameFindings(root, CONFIG, join(root, 'config.json'), { identities: true }),
    ['an author, committer or tagger of the history names "zorblax" (fixture <…>)']);
});

test('the merge commit GitHub makes for a pull request is not an identity of the history; every other commit is', () => {
  const root = repo(READY);
  const git = (email, ...args) => {
    const r = spawnSync('git', ['-c', 'user.name=fixture', '-c', `user.email=${email}`, '-c', 'commit.gpgsign=false', ...args], { cwd: root, encoding: 'utf8' });
    assert.equal(r.status, 0, r.stderr);
  };
  git('fixture@example.invalid', 'switch', '-q', '-c', 'change');
  git('fixture@example.invalid', 'commit', '-q', '--allow-empty', '-m', 'change');
  git('fixture@example.invalid', 'switch', '-q', 'main');
  git('fixture@example.invalid', 'commit', '-q', '--allow-empty', '-m', 'main moves');
  git('opener@zorblax.example', 'merge', '-q', '--no-ff', '-m', 'Merge change into main', 'change');
  const finding = ['an author, committer or tagger of the history names "zorblax" (fixture <…>)'];
  const findings = (env) => nameFindings(root, CONFIG, join(root, 'config.json'), { identities: true, env });
  assert.deepEqual(findings({ GITHUB_EVENT_NAME: 'pull_request' }), []);
  assert.deepEqual(findings({}), finding, 'outside a pull request the merge is history like any other');
  assert.deepEqual(findings({ GITHUB_EVENT_NAME: 'push' }), finding);
  git('opener@zorblax.example', 'commit', '-q', '--allow-empty', '-m', 'after');
  assert.deepEqual(findings({ GITHUB_EVENT_NAME: 'pull_request' }), finding, 'only a HEAD with two parents is skipped');
});

test('gitleaks: the CLI, else a container, else the reason it could not run', () => {
  const calls = [];
  const exec = (status) => (cmd, args) => { calls.push([cmd, ...args].join(' ')); return { status }; };
  assert.equal(gitleaks('/repo', { has: (cmd) => cmd === 'gitleaks', exec: exec(0) }), 'pass');
  assert.match(calls.at(-1), /^gitleaks git \. .*--log-opts=--all --exit-code 1$/);
  assert.equal(gitleaks('/repo', { has: (cmd) => cmd === 'podman', exec: exec(1) }), 'fail');
  assert.match(calls.at(-1), /^podman run --rm -v \/repo:\/src:ro,Z .*safe\.directory.* git \/src /);
  assert.match(gitleaks('/repo', { has: () => false, exec: exec(0) }), /^no gitleaks CLI and no container runtime/);
});

test('the command passes a ready repository and fails one with a finding', () => {
  const bin = mkdtempSync(join(tmpdir(), 'public-ready-bin-'));
  writeFileSync(join(bin, 'gitleaks'), '#!/usr/bin/env node\nprocess.exit(0);\n');
  chmodSync(join(bin, 'gitleaks'), 0o755);
  const env = { ...process.env, PATH: `${bin}${delimiter}${process.env.PATH}` };
  const cli = (root) => spawnSync(process.execPath, [CLI, '--root', root, '--config', join(root, 'config.json')], { encoding: 'utf8', env });
  const ready = cli(repo(READY));
  assert.equal(ready.status, 0, ready.stderr);
  assert.match(ready.stdout, /^PASS license, README, 2 names and gitleaks/m);
  const named = cli(repo({ ...READY, 'a.md': 'zorblax\n' }));
  assert.equal(named.status, 1);
  assert.match(named.stderr, /FAIL a\.md:1: "zorblax"/);
});
