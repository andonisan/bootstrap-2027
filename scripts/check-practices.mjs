#!/usr/bin/env node
// A practice sheet in docs/practices/ says why the repository does something, for a person or an agent who
// arrives new, and what makes it hold. This script checks the sheets against the decisions, the rules and the
// steps they cite, and answers which sheets explain a rule, a step, a decision or a path.
//
//   node scripts/check-practices.mjs                 check every sheet; exit 1 with the list of problems
//   node scripts/check-practices.mjs --find <text>   the sheets that cite a rule, step or decision, whose id or
//                                                    title has the text, or whose decisions govern a path
//   --root <dir>        the repository to read (default: this one)
//   --steps <file>      a JSON list of step ids, instead of `node scripts/verify.mjs --list` (for the tests)
import { spawnSync } from 'node:child_process';
import { existsSync, readdirSync, readFileSync, realpathSync } from 'node:fs';
import { dirname, join, normalize, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
import { governs, parseFrontmatter, readDecisions, trackedFiles } from './check-decisions.mjs';

export const SECTIONS = [
  'Essence', 'The problem it solves here', 'Sketch', 'The cost', 'The signal that it is missing',
  'When not to apply it', 'What enforces it', 'Where it comes from', 'Decision',
];
const FIELDS = ['id', 'title', 'decisions', 'rules', 'steps', 'unenforced-reason'];
const OPTIONAL = new Set(['unenforced-reason']);
const LISTS = new Set(['decisions', 'rules', 'steps']);
const ID = /^[a-z0-9]+(?:-[a-z0-9]+)*$/;
// The files whose messages a person reads when a rule fails; a link to a sheet there has to resolve.
export const RULE_MESSAGES = ['src/Bootstrap.Analyzers/Rules.cs', 'apps/web/biome.json', 'BannedSymbols.txt'];

const read = (root, file) => (existsSync(join(root, file)) ? readFileSync(join(root, file), 'utf8') : '');

/** Every rule id the repository defines or configures: its own analyzers, the curated diagnostics, Biome's rules. */
export function ruleIds(root) {
  const ids = new Set();
  for (const [, id] of read(root, 'src/Bootstrap.Analyzers/Rules.cs').matchAll(/new\(\s*"([A-Z]+\d{3})"/g)) ids.add(id);
  for (const file of ['code-patterns.globalconfig', 'sonar.globalconfig', '.editorconfig'])
    for (const [, id] of read(root, file).matchAll(/^dotnet_diagnostic\.([A-Za-z]+\d+)\.severity/gm)) ids.add(id);
  const biome = read(root, 'apps/web/biome.json');
  const groups = biome ? JSON.parse(biome).linter?.rules ?? {} : {};
  for (const group of Object.values(groups)) if (group && typeof group === 'object') for (const rule of Object.keys(group)) ids.add(rule);
  return ids;
}

/** The sheets under docs/practices/ (README.md aside), each with its file, frontmatter and body, or its parse error. */
export function readPractices(root) {
  const dir = join(root, 'docs/practices');
  if (!existsSync(dir)) return [];
  return readdirSync(dir).filter((name) => name.endsWith('.md') && name !== 'README.md').sort().map((name) => {
    const file = `docs/practices/${name}`;
    try {
      return { file, name, ...parseFrontmatter(readFileSync(join(dir, name), 'utf8')) };
    } catch (error) {
      return { file, name, error: error.message };
    }
  });
}

/** The H2 sections of a body, in order, each with its text. */
export function sectionsOf(body) {
  const sections = [];
  for (const line of body.split('\n')) {
    const heading = /^## (.+)$/.exec(line);
    if (heading) sections.push({ title: heading[1], text: '' });
    else if (sections.length) sections.at(-1).text += `${line}\n`;
  }
  return sections;
}

const relativeLinks = (text) => [...text.matchAll(/\]\(([^)\s]+)\)/g)].map((m) => m[1]).filter((href) => !/^[a-z]+:/i.test(href) && !href.startsWith('#'));

function checkSheet(practice, { steps, rules, decisions, root }) {
  const { data, body, name, file } = practice;
  const errors = [];
  const fail = (message) => errors.push(message);
  for (const key of Object.keys(data)) if (!FIELDS.includes(key)) fail(`unknown field "${key}"`);
  const unknown = errors.length;
  for (const key of FIELDS) if (!OPTIONAL.has(key) && !Object.hasOwn(data, key)) fail(`missing field "${key}"`);
  for (const key of LISTS) if (Object.hasOwn(data, key) && !Array.isArray(data[key])) fail(`"${key}" must be a list`);
  if (errors.length > unknown) return errors;

  if (typeof data.id !== 'string' || !ID.test(data.id)) fail(`id "${data.id}" is not lowercase words joined by hyphens`);
  else if (`${data.id}.md` !== name) fail(`id "${data.id}" is not the file name without .md`);
  const heading = /^# (.+)$/m.exec(body)?.[1];
  if (typeof data.title !== 'string' || data.title === '') fail('title is empty');
  else if (heading !== data.title) fail(`title "${data.title}" is not the H1 "${heading}"`);

  if (data.decisions.length === 0) fail('decisions is empty: name the decision the practice comes from');
  for (const id of data.decisions) {
    const decision = decisions.get(id);
    if (!decision) fail(`decision "${id}" is no decision of docs/decisions/`);
    else if (decision.data.status !== 'accepted') fail(`decision "${id}" is ${decision.data.status}${decision.data['superseded-by'] ? `; cite "${decision.data['superseded-by']}"` : ''}`);
  }
  for (const step of data.steps) if (!steps.includes(step)) fail(`step "${step}" is not a step of aspire do ci (node scripts/verify.mjs --list)`);
  for (const rule of data.rules) if (!rules.has(rule)) fail(`rule "${rule}" is defined nowhere: not in src/Bootstrap.Analyzers/Rules.cs, the globalconfig files or apps/web/biome.json`);
  const reason = data['unenforced-reason'];
  const enforced = data.steps.length + data.rules.length > 0;
  if (reason !== undefined && (typeof reason !== 'string' || reason.trim() === '')) fail('unenforced-reason is empty');
  if (reason !== undefined && enforced) fail('unenforced-reason is set, yet rules or steps name what enforces it: keep one');
  if (reason === undefined && !enforced) fail('nothing enforces the practice: name its rules and steps, or say why none in unenforced-reason');

  const sections = sectionsOf(body);
  const titles = sections.map((section) => section.title);
  if (titles.join('|') !== SECTIONS.join('|')) {
    const missing = SECTIONS.filter((title) => !titles.includes(title));
    fail(missing.length ? `missing section(s): ${missing.map((m) => `"## ${m}"`).join(', ')}` : `the sections are not in the order ${SECTIONS.join(', ')}`);
  }
  for (const section of sections) if (SECTIONS.includes(section.title) && section.text.trim() === '') fail(`section "${section.title}" is empty`);
  const enforcing = sections.find((section) => section.title === 'What enforces it')?.text ?? '';
  for (const id of [...data.rules, ...data.steps]) if (!enforcing.includes(id)) fail(`"${id}" is in the frontmatter but not in "What enforces it"`);
  const decisionText = sections.find((section) => section.title === 'Decision')?.text ?? '';
  for (const id of data.decisions) {
    const decision = decisions.get(id);
    if (decision && !relativeLinks(decisionText).some((href) => href.endsWith(decision.name))) fail(`"Decision" does not link ${decision.file}`);
  }
  for (const href of relativeLinks(body)) {
    const target = normalize(join(dirname(file), href.split('#')[0]));
    if (!existsSync(join(root, target))) fail(`the link ${href} goes nowhere`);
  }
  return errors;
}

/** Every problem in a repository's sheets, as "file: message" lines; empty when they hold. */
export function checkPractices(root, steps) {
  const decisionList = readDecisions(root).filter((d) => d.data);
  const decisions = new Map(decisionList.map((d) => [d.data.id, d]));
  const practices = readPractices(root);
  const context = { steps, rules: ruleIds(root), decisions, root };
  const errors = [];
  for (const practice of practices)
    for (const problem of practice.error ? [practice.error] : checkSheet(practice, context)) errors.push(`${practice.file}: ${problem}`);
  const cited = new Set(practices.flatMap((p) => (Array.isArray(p.data?.decisions) ? p.data.decisions : [])));
  for (const decision of decisionList)
    if (decision.data.status === 'accepted' && !cited.has(decision.data.id)) errors.push(`${decision.file}: an accepted decision with no practice in docs/practices/`);
  const sheets = new Set(practices.map((p) => p.name));
  for (const file of RULE_MESSAGES)
    for (const [, id] of read(root, file).matchAll(/(?:docs\/practices\/|Practice\(")([a-z0-9-]+)(?:\.md|"\))/g))
      if (!sheets.has(`${id}.md`)) errors.push(`${file}: a rule's message links docs/practices/${id}.md, which does not exist`);
  return errors;
}

/** The sheets that answer "why <text>?": by rule, step or decision id, by words of the id or title, or by a path. */
export function findPractices(root, text) {
  const practices = readPractices(root).filter((p) => p.data);
  const needle = text.toLowerCase();
  const path = text.replace(/^\.\//, '').replace(/\/$/, '');
  const files = existsSync(join(root, path)) ? trackedFiles(root) : null;
  const governing = files ? new Set(readDecisions(root).filter((d) => d.data && governs(d, files.some((f) => f.startsWith(`${path}/`)) ? `${path}/` : path, files)).map((d) => d.data.id)) : new Set();
  return practices.filter(({ data }) => {
    const ids = [...(data.rules ?? []), ...(data.steps ?? []), ...(data.decisions ?? [])].map((id) => id.toLowerCase());
    return ids.includes(needle) || `${data.id} ${data.title}`.toLowerCase().includes(needle) || (data.decisions ?? []).some((id) => governing.has(id));
  });
}

function stepsOfThisRepository() {
  const result = spawnSync(process.execPath, [fileURLToPath(new URL('verify.mjs', import.meta.url)), '--list'], { encoding: 'utf8' });
  if (result.status !== 0) throw new Error(`verify.mjs --list failed: ${result.stderr}`);
  return JSON.parse(result.stdout).map((step) => step.id);
}

function option(argv, name) {
  const at = argv.indexOf(name);
  if (at < 0) return undefined;
  if (at + 1 >= argv.length) throw new Error(`${name} needs a value`);
  return argv[at + 1];
}

function main(argv) {
  const root = realpathSync(resolve(option(argv, '--root') ?? fileURLToPath(new URL('..', import.meta.url))));
  const find = option(argv, '--find');
  if (find !== undefined) {
    const found = findPractices(root, find);
    for (const { data, file } of found) console.log(`${data.id}\t${data.title}\t${file}\t${data.decisions.join(',')}`);
    if (!found.length) console.error(`No practice sheet answers "${find}". Write one: docs/practices/README.md says how.`);
    return 0;
  }
  const stepsFile = option(argv, '--steps');
  const steps = stepsFile ? JSON.parse(readFileSync(stepsFile, 'utf8')) : stepsOfThisRepository();
  const errors = checkPractices(root, steps);
  for (const error of errors) console.error(error);
  console.log(errors.length ? `practices: ${errors.length} problem(s)` : `practices: ${readPractices(root).length} sheets, every accepted decision has one`);
  return errors.length ? 1 : 0;
}

if (process.argv[1] && resolve(process.argv[1]) === fileURLToPath(import.meta.url)) {
  try {
    process.exitCode = main(process.argv.slice(2));
  } catch (error) {
    console.error(`check-practices: ${error.message}`);
    process.exitCode = 2;
  }
}
