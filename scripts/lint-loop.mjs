#!/usr/bin/env node
import { spawnSync } from 'node:child_process';
import { existsSync, readdirSync } from 'node:fs';
import { join } from 'node:path';

const HELP = `Lints the loop's own files: the Conductor flows, the skills and their commands, the JSON schemas
and example records, any shell script, and the GitHub workflows. Every tool is pinned in mise.toml.

  node scripts/lint-loop.mjs

Exit 0 clean, 1 a finding, 3 a tool is missing (the step prints SKIP).`;
if (process.argv.includes('--help')) {
  console.log(HELP);
  process.exit(0);
}

const ROOT = join(import.meta.dirname, '..');
const SCHEMAS = '.agents/schemas';
const tracked = (...patterns) =>
  spawnSync('git', ['ls-files', '-co', '--exclude-standard', '--', ...patterns.map((p) => `:(glob)${p}`)], { cwd: ROOT, encoding: 'utf8' })
    .stdout.split('\n').filter((f) => f && existsSync(join(ROOT, f)));

const missing = [];
let failed = false;
function tool(cmd, flags, files, what) {
  if (!files.length) return console.log(`PASS  ${what}: nothing to lint`);
  const r = spawnSync(cmd, [...flags, ...files], { cwd: ROOT, stdio: 'inherit' });
  if (r.error?.code === 'ENOENT') missing.push(cmd);
  else if (r.status !== 0) failed = true;
  console.log(`${r.error ? 'SKIP' : r.status === 0 ? 'PASS' : 'FAIL'}  ${what}`);
}

const yaml = tracked('.conductor/**/*.yaml', '.conductor/**/*.yml', '.github/workflows/*.yml', '.github/workflows/*.yaml', '.yamllint.yaml');
tool('yamllint', ['--strict'], yaml, `yamllint: ${yaml.length} files`);
for (const flow of tracked('.conductor/workflows/*.yaml')) tool('conductor', ['validate'], [flow], `conductor validate ${flow}`);
for (const schema of tracked(`${SCHEMAS}/*.json`)) tool('check-jsonschema', ['--check-metaschema'], [schema], `metaschema: ${schema}`);
const examples = tracked(`${SCHEMAS}/examples/*.json`);
tool('check-jsonschema', ['--schemafile', `${SCHEMAS}/done.v1.json`], examples, `done records: ${examples.length} examples`);
const shell = tracked('**/*.sh', '**/*.bash');
tool('shellcheck', ['--severity=style'], shell, `shellcheck: ${shell.length} files`);
const workflows = tracked('.github/workflows/*.yml', '.github/workflows/*.yaml');
tool('actionlint', [], workflows, `actionlint: ${workflows.length} files`);
tool('zizmor', ['--persona=pedantic', '--no-online-audits'], workflows, `zizmor: ${workflows.length} files`);

const skills = readdirSync(join(ROOT, '.agents/skills'));
const commandless = skills.filter((skill) => !existsSync(join(ROOT, `.claude/commands/${skill}.md`)));
failed ||= commandless.length > 0;
console.log(`${commandless.length ? 'FAIL' : 'PASS'}  ${skills.length} skills, each with its slash command${commandless.length ? `; missing: ${commandless.join(', ')}` : ''}`);

if (missing.length) console.log(`SKIP  not on the PATH: ${[...new Set(missing)].join(', ')}; run \`mise install\``);
process.exit(failed ? 1 : missing.length ? 3 : 0);
