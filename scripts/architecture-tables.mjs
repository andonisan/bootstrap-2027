#!/usr/bin/env node
import { spawnSync } from 'node:child_process';
import { existsSync, readFileSync, writeFileSync } from 'node:fs';
import { dirname, join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
import { readDecisions } from './check-decisions.mjs';
import { readPractices } from './check-practices.mjs';

const HELP = `Generates the tables of ARCHITECTURE.md that restate a fact of the code, each between its markers:

  projects     Bootstrap.slnx, and the <Description> of each project
  analyzers    src/**/Rules.cs and the analyzer release files, with each rule's practice and its decisions
  resources    docs/model/model.json: the AppHost's resources and their references
  decisions    the frontmatter of docs/decisions/*.md: status, successor and enforcing steps
  checks       node scripts/verify.mjs --list, with each step's description

  node scripts/architecture-tables.mjs            rewrite the tables
  node scripts/architecture-tables.mjs --check    fail if a table differs from what its source says`;
if (process.argv.includes('--help')) {
  console.log(HELP);
  process.exit(0);
}

const ROOT = join(import.meta.dirname, '..');
const ARCHITECTURE = join(ROOT, 'ARCHITECTURE.md');
const GENERATOR = 'scripts/architecture-tables.mjs';
const read = (file) => readFileSync(join(ROOT, file), 'utf8');

const cell = (text) => String(text).replaceAll('|', '\\|');
const code = (text) => `\`${text}\``;
const codes = (items) => (items.length ? items.map(code).join(', ') : '-');
const table = (head, rows) => [
  `| ${head.join(' | ')} |`,
  `| ${head.map(() => '---').join(' | ')} |`,
  ...rows.map((row) => `| ${row.map(cell).join(' | ')} |`),
].join('\n');
const xmlText = (text) => text.replaceAll('&lt;', '<').replaceAll('&gt;', '>').replaceAll('&quot;', '"').replaceAll('&apos;', "'").replaceAll('&amp;', '&');

function projects() {
  const paths = [...read('Bootstrap.slnx').matchAll(/<Project Path="([^"]+)"/g)].map((m) => m[1]);
  return table(['Project', 'What it holds'], paths.map((path) => {
    const description = /<Description>([^<]+)<\/Description>/.exec(read(path))?.[1];
    if (!description) throw new Error(`${path} has no <Description>: say there what the project holds`);
    return [code(dirname(path)), xmlText(description)];
  }));
}

const STRING = /"((?:[^"\\]|\\.)*)"/g;

function descriptors(file) {
  const found = new Map();
  for (const [, args] of read(file).matchAll(/DiagnosticDescriptor\s+\w+\s*=\s*new\(([\s\S]*?)\);/g)) {
    const [id, title] = [...args.matchAll(STRING)].map((m) => m[1]);
    const category = /"(\w+)"\s*,\s*DiagnosticSeverity\./.exec(args)?.[1];
    found.set(id, { title, category, practice: /Practice\("([a-z0-9-]+)"\)/.exec(args)?.[1], file });
  }
  return found;
}

function analyzerFiles() {
  const result = spawnSync('git', ['ls-files', 'src/**/Rules.cs', 'src/**/AnalyzerReleases.*.md'], { cwd: ROOT, encoding: 'utf8' });
  if (result.status !== 0) throw new Error(`git ls-files failed: ${result.stderr}`);
  const files = result.stdout.split('\n').filter(Boolean);
  return { rules: files.filter((f) => f.endsWith('/Rules.cs')), releases: files.filter((f) => f.endsWith('.md')) };
}

function analyzers() {
  const { rules, releases } = analyzerFiles();
  const defined = new Map(rules.flatMap((file) => [...descriptors(file)]));
  const released = releases.flatMap((file) => [...read(file).matchAll(/^([A-Z]+\d{3})\s*\|/gm)].map((m) => ({ id: m[1], file })));
  for (const { id, file } of released) if (!defined.has(id)) throw new Error(`${file} lists ${id}, which no Rules.cs defines`);
  for (const [id, { file }] of defined) if (!released.some((r) => r.id === id)) throw new Error(`${file} defines ${id}, which no AnalyzerReleases file lists`);
  const practices = new Map(readPractices(ROOT).filter((p) => p.data).map((p) => [p.data.id, p]));
  const decisions = new Map(readDecisions(ROOT).filter((d) => d.data).map((d) => [d.data.id, d]));
  return table(['Rule', 'What it says', 'Category', 'Practice', 'Decisions'], released.map(({ id }) => {
    const rule = defined.get(id);
    const practice = practices.get(rule.practice);
    const cited = (practice?.data.decisions ?? []).map((d) => `[${d}](${decisions.get(d)?.file ?? 'docs/decisions/'})`);
    return [code(id), rule.title, rule.category, practice ? `[${practice.data.id}](${practice.file})` : '-', cited.join(', ') || '-'];
  }));
}

const USES = { WithReference: 'references', WaitFor: 'waits for', WithEnvironment: 'environment from' };

function resources() {
  const model = JSON.parse(read('docs/model/model.json'));
  return table(['Resource', 'Type', 'Parent or path', 'Uses', 'Declared at'], model.resources.map((resource) => {
    const uses = Object.entries(USES).map(([kind, words]) => {
      const targets = [...new Set(model.resourceReferences.filter((r) => r.from === resource.name && r.kind === kind).map((r) => r.to))];
      return targets.length ? `${words} ${codes(targets)}` : null;
    }).filter(Boolean);
    const [path, line] = resource.at.split(':');
    return [code(resource.name), code(resource.type), resource.parent ? code(resource.parent) : resource.path ? code(resource.path) : '-',
      uses.join('; ') || '-', `[${path.split('/').at(-1)}:${line}](${path}#L${line})`];
  }));
}

function decisionTable() {
  const decisions = readDecisions(ROOT);
  const byId = new Map(decisions.filter((d) => d.data).map((d) => [d.data.id, d]));
  return table(['Decision', 'Title', 'Status', 'Enforced by'], decisions.map((d) => {
    if (!d.data) throw new Error(`${d.file}: ${d.error}`);
    const successor = d.data['superseded-by'];
    const status = successor ? `superseded by [${successor}](${byId.get(successor)?.file ?? 'docs/decisions/'})` : d.data.status;
    return [`[${d.data.id}](${d.file})`, d.data.title, status, codes(d.data['enforced-by'])];
  }));
}

function checks() {
  const result = spawnSync(process.execPath, [join(ROOT, 'scripts/verify.mjs'), '--list'], { cwd: ROOT, encoding: 'utf8' });
  if (result.status !== 0) throw new Error(`verify.mjs --list failed: ${result.stderr}`);
  return table(['Step', 'What it checks', 'Stage', 'Mode', 'Depends on'], JSON.parse(result.stdout).map((step) =>
    [code(step.id), step.description, step.stage, step.mode, codes(step.dependsOn)]));
}

export const SECTIONS = { projects, analyzers, resources, decisions: decisionTable, checks };

export function embed(text, name, content) {
  const start = `<!-- architecture-tables:${name}:start (generated by ${GENERATOR}) -->`;
  const end = `<!-- architecture-tables:${name}:end -->`;
  const at = text.indexOf(start);
  const to = text.indexOf(end);
  if (at < 0 || to < at) throw new Error(`ARCHITECTURE.md lacks the markers ${start} ... ${end}`);
  return `${text.slice(0, at)}${start}\n\n${content}\n\n${text.slice(to)}`;
}

if (process.argv[1] && resolve(process.argv[1]) === fileURLToPath(import.meta.url)) {
  let text = existsSync(ARCHITECTURE) ? readFileSync(ARCHITECTURE, 'utf8') : '';
  const stale = [];
  try {
    for (const [name, generate] of Object.entries(SECTIONS)) {
      const next = embed(text, name, generate());
      if (next !== text) stale.push(name);
      text = next;
    }
  } catch (error) {
    console.error(`architecture-tables: ${error.message}`);
    process.exit(1);
  }
  if (process.argv.includes('--check')) {
    for (const name of stale) console.error(`FAIL the ${name} table of ARCHITECTURE.md is not what its source says: run node ${GENERATOR}`);
    if (!stale.length) console.log(`ARCHITECTURE.md: the ${Object.keys(SECTIONS).join(', ')} tables match their sources`);
    process.exit(stale.length ? 1 : 0);
  }
  writeFileSync(ARCHITECTURE, text);
  console.log(`wrote the ${Object.keys(SECTIONS).join(', ')} tables of ARCHITECTURE.md`);
}
