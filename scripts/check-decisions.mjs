#!/usr/bin/env node
// The decisions in docs/decisions/ carry YAML frontmatter, so an agent can find the ones that govern a path
// without reading them all. This script checks that frontmatter, and answers that question.
//
//   node scripts/check-decisions.mjs                 check every decision; exit 1 on the first list of errors
//   node scripts/check-decisions.mjs --for <path>    the decisions whose scope matches a file or folder:
//                                                    id, status, title and file, one per line
//   --root <dir>        the repository to read (default: this one); its tracked files come from git
//   --steps <file>      a JSON list of step ids, instead of `node scripts/verify.mjs --list` (for the tests)
//
// The frontmatter is a strict subset of YAML: one `key: value` per line, where a value is null, a scalar or a
// one-line list. A scalar that is not a plain word or path is double-quoted, so the block stays valid YAML.
import { spawnSync } from 'node:child_process';
import { existsSync, readdirSync, readFileSync, realpathSync, statSync } from 'node:fs';
import { isAbsolute, join, relative, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

export const STATUSES = ['proposed', 'accepted', 'superseded', 'deprecated'];
const FIELDS = ['id', 'title', 'status', 'date', 'supersedes', 'superseded-by', 'enforced-by', 'unenforced-reason', 'scope', 'modules', 'tags'];
const OPTIONAL = new Set(['unenforced-reason']);
const LISTS = new Set(['supersedes', 'enforced-by', 'scope', 'modules', 'tags']);
const FILE_NAME = /^(\d{4}-\d{2}-\d{2})-([a-z0-9]+(?:-[a-z0-9]+)*)\.md$/;
const ID = /^[a-z0-9]+(?:-[a-z0-9]+)*$/;
const PLAIN = /^[A-Za-z0-9][A-Za-z0-9._/-]*$/;

/** One scalar: null, a double-quoted string, or a plain word or path. Anything else is not in the subset. */
function scalar(raw) {
  if (raw === 'null') return null;
  if (raw.startsWith('"')) {
    if (!/^"(?:[^"\\]|\\.)*"$/.test(raw)) throw new Error(`unterminated or malformed string ${raw}`);
    return JSON.parse(raw);
  }
  if (!PLAIN.test(raw)) throw new Error(`"${raw}" must be double-quoted`);
  return raw;
}

/** A one-line list, `[a, "b c"]`: items split on the commas outside double quotes. */
function list(raw) {
  const inner = raw.slice(1, -1);
  if (inner.trim() === '') return [];
  const items = [];
  let current = '';
  let quoted = false;
  for (let i = 0; i < inner.length; i++) {
    const c = inner[i];
    if (quoted && c === '\\') {
      current += c + (inner[i + 1] ?? '');
      i++;
      continue;
    }
    if (c === '"') quoted = !quoted;
    if (c === ',' && !quoted) {
      items.push(current);
      current = '';
    } else current += c;
  }
  items.push(current);
  return items.map((item) => {
    if (item.trim() === '') throw new Error(`empty item in ${raw}`);
    return scalar(item.trim());
  });
}

/** The frontmatter as an object, and the body after it. Throws on anything outside the subset. */
export function parseFrontmatter(text) {
  const lines = text.split('\n');
  if (lines[0] !== '---') throw new Error('the file does not start with a frontmatter block (---)');
  const end = lines.indexOf('---', 1);
  if (end < 0) throw new Error('the frontmatter block is not closed (---)');
  const data = {};
  for (const [index, line] of lines.slice(1, end).entries()) {
    const match = /^([a-z-]+): (.+)$/.exec(line);
    if (!match) throw new Error(`frontmatter line ${index + 2} is not "key: value": ${line}`);
    const [, key, raw] = match;
    if (Object.hasOwn(data, key)) throw new Error(`"${key}" appears twice`);
    try {
      data[key] = raw.startsWith('[') && raw.endsWith(']') ? list(raw) : scalar(raw);
    } catch (error) {
      throw new Error(`${key}: ${error.message}`);
    }
  }
  return { data, body: lines.slice(end + 1).join('\n') };
}

/** A glob with its first `{a,b}` group expanded into one glob per alternative, recursively. */
export function expandBraces(glob) {
  const open = glob.indexOf('{');
  const close = glob.indexOf('}', open);
  if (open < 0 || close < 0) return [glob];
  const [head, tail] = [glob.slice(0, open), glob.slice(close + 1)];
  return glob.slice(open + 1, close).split(',').flatMap((choice) => expandBraces(`${head}${choice}${tail}`));
}

/** One path segment against one pattern segment, where `*` is any run of characters and `?` is one. */
function segmentMatches(pattern, text) {
  if (pattern === '') return text === '';
  if (pattern[0] === '*') return segmentMatches(pattern.slice(1), text) || (text !== '' && segmentMatches(pattern, text.slice(1)));
  return text !== '' && (pattern[0] === '?' || pattern[0] === text[0]) && segmentMatches(pattern.slice(1), text.slice(1));
}

/** Path segments against pattern segments, where a `**` segment is any number of segments, none included. */
function segmentsMatch(patterns, parts) {
  if (patterns.length === 0) return parts.length === 0;
  if (patterns[0] === '**') return segmentsMatch(patterns.slice(1), parts) || (parts.length > 0 && segmentsMatch(patterns, parts.slice(1)));
  return parts.length > 0 && segmentMatches(patterns[0], parts[0]) && segmentsMatch(patterns.slice(1), parts.slice(1));
}

/** Whether a path matches a glob: `**` crosses folders, `*` and `?` do not, and `{a,b}` is either. Built without RegExp. */
export const matchesGlob = (glob, path) => expandBraces(glob).some((one) => segmentsMatch(one.split('/'), path.split('/')));

/** A decision governs a path when a scope glob matches it, or, for a folder, matches a tracked file inside it. */
export function governs(decision, path, files) {
  const folder = path.endsWith('/') ? path : `${path}/`;
  const inside = files.filter((file) => file.startsWith(folder));
  return (decision.data.scope ?? []).some((glob) => matchesGlob(glob, path) || inside.some((file) => matchesGlob(glob, file)));
}

/** The decisions under docs/decisions/ of a repository, each with its file, frontmatter and body, or its parse error. */
export function readDecisions(root) {
  const dir = join(root, 'docs/decisions');
  return readdirSync(dir).filter((name) => name.endsWith('.md')).sort().map((name) => {
    const file = `docs/decisions/${name}`;
    try {
      return { file, name, ...parseFrontmatter(readFileSync(join(dir, name), 'utf8')) };
    } catch (error) {
      return { file, name, error: error.message };
    }
  });
}

function checkFields(decision, { steps, files, modules }) {
  const { data, body, name } = decision;
  const errors = [];
  const fail = (message) => errors.push(message);
  for (const key of Object.keys(data)) if (!FIELDS.includes(key)) fail(`unknown field "${key}"`);
  const shapes = errors.length;
  for (const key of FIELDS) if (!OPTIONAL.has(key) && !Object.hasOwn(data, key)) fail(`missing field "${key}"`);
  for (const key of LISTS) if (Object.hasOwn(data, key) && !Array.isArray(data[key])) fail(`"${key}" must be a list`);
  if (errors.length > shapes) return errors;

  const fileName = FILE_NAME.exec(name);
  if (!fileName) fail('the file name is not <yyyy-mm-dd>-<id>.md');
  if (typeof data.id !== 'string' || !ID.test(data.id)) fail(`id "${data.id}" is not lowercase words joined by hyphens`);
  else if (fileName && data.id !== fileName[2]) fail(`id "${data.id}" is not the file name without its date ("${fileName[2]}")`);
  const heading = /^# (.+)$/m.exec(body)?.[1];
  if (typeof data.title !== 'string' || data.title === '') fail('title is empty');
  else if (!heading) fail('the body has no H1');
  else if (heading !== data.title) fail(`title "${data.title}" is not the H1 "${heading}"`);
  if (!STATUSES.includes(data.status)) fail(`status "${data.status}" is not one of ${STATUSES.join(', ')}`);
  const date = String(data.date);
  if (!/^\d{4}-\d{2}-\d{2}$/.test(date) || Number.isNaN(Date.parse(`${date}T00:00:00Z`)) || new Date(`${date}T00:00:00Z`).toISOString().slice(0, 10) !== date)
    fail(`date "${date}" is not a calendar date (yyyy-mm-dd)`);
  else if (fileName && date !== fileName[1]) fail(`date ${date} is not the file name's date ${fileName[1]}`);
  if (data['superseded-by'] !== null && (typeof data['superseded-by'] !== 'string' || !ID.test(data['superseded-by'])))
    fail(`superseded-by "${data['superseded-by']}" is not null or an id`);
  if (data.status === 'superseded' && data['superseded-by'] === null) fail('a superseded decision names its successor in superseded-by');
  if (data.status !== 'superseded' && data['superseded-by'] !== null) fail(`superseded-by is set, so status must be superseded, not ${data.status}`);
  for (const step of data['enforced-by']) if (!steps.includes(step)) fail(`enforced-by "${step}" is not a step of aspire do ci (node scripts/verify.mjs --list)`);
  const reason = data['unenforced-reason'];
  if (reason !== undefined && (typeof reason !== 'string' || reason.trim() === '')) fail('unenforced-reason is empty');
  if (reason !== undefined && data['enforced-by'].length > 0) fail('unenforced-reason is set, yet enforced-by names steps: keep one');
  if (data.status === 'accepted' && data['enforced-by'].length === 0 && reason === undefined)
    fail('an accepted decision names the steps that enforce it in enforced-by, or says why none does in unenforced-reason');
  if (data.scope.length === 0) fail('scope is empty: name the paths the decision governs');
  for (const glob of data.scope) if (!files.some((file) => matchesGlob(glob, file))) fail(`scope "${glob}" matches no file in git`);
  for (const module of data.modules) if (!modules.includes(module)) fail(`module "${module}" is not a folder of src/Modules/ (${modules.join(', ')})`);
  for (const tag of data.tags) if (typeof tag !== 'string' || !ID.test(tag)) fail(`tag "${tag}" is not lowercase words joined by hyphens`);
  if (/^- \*\*(?:Status|Date):\*\*/m.test(body)) fail('the body still has a Status or Date bullet; the frontmatter holds them');
  return errors;
}

/** Every problem in a set of decisions, as "file: message" lines. Empty when they are all valid. */
export function checkDecisions(decisions, context) {
  const errors = [];
  const valid = [];
  for (const decision of decisions) {
    const problems = decision.error ? [decision.error] : checkFields(decision, context);
    errors.push(...problems.map((problem) => `${decision.file}: ${problem}`));
    if (!problems.length) valid.push(decision);
  }
  const byId = new Map();
  for (const decision of decisions.filter((d) => d.data && typeof d.data.id === 'string')) {
    if (byId.has(decision.data.id)) errors.push(`${decision.file}: id "${decision.data.id}" is also the id of ${byId.get(decision.data.id).file}`);
    else byId.set(decision.data.id, decision);
  }
  for (const decision of valid) {
    const { id, supersedes } = decision.data;
    for (const older of supersedes) {
      const other = byId.get(older);
      if (!other) errors.push(`${decision.file}: supersedes "${older}", which is no decision`);
      else if (other.data['superseded-by'] !== id) errors.push(`${decision.file}: supersedes "${older}", whose superseded-by is ${JSON.stringify(other.data['superseded-by'])}, not "${id}"`);
    }
    const newer = decision.data['superseded-by'];
    if (newer === null) continue;
    const other = byId.get(newer);
    if (!other) errors.push(`${decision.file}: superseded-by "${newer}", which is no decision`);
    else if (!(other.data.supersedes ?? []).includes(id)) errors.push(`${decision.file}: superseded-by "${newer}", whose supersedes does not list "${id}"`);
  }
  return errors;
}

/** The files git tracks in a repository, with paths relative to its root. */
export function trackedFiles(root) {
  const result = spawnSync('git', ['ls-files', '-z'], { cwd: root, encoding: 'utf8' });
  if (result.status !== 0) throw new Error(`git ls-files failed in ${root}: ${result.stderr}`);
  return result.stdout.split('\0').filter(Boolean);
}

export const modulesOf = (files) =>
  [...new Set(files.map((file) => /^src\/Modules\/([^/]+)\//.exec(file)?.[1]).filter(Boolean))].sort();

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
  const files = trackedFiles(root);
  const decisions = readDecisions(root);
  const forPath = option(argv, '--for');
  if (forPath !== undefined) {
    const absolute = isAbsolute(forPath) ? forPath : resolve(realpathSync(process.cwd()), forPath);
    const path = relative(root, existsSync(absolute) ? realpathSync(absolute) : absolute).split('\\').join('/');
    const folder = files.some((file) => file.startsWith(`${path}/`)) || statSync(join(root, path), { throwIfNoEntry: false })?.isDirectory();
    const matching = decisions.filter((d) => d.data && governs(d, folder ? `${path}/` : path, files));
    for (const d of matching) console.log(`${d.data.id}\t${d.data.status}\t${d.data.title}\t${d.file}`);
    if (!matching.length) console.error(`No decision's scope matches ${path}.`);
    return 0;
  }
  const stepsFile = option(argv, '--steps');
  const steps = stepsFile ? JSON.parse(readFileSync(stepsFile, 'utf8')) : stepsOfThisRepository();
  const errors = checkDecisions(decisions, { steps, files, modules: modulesOf(files) });
  for (const error of errors) console.error(error);
  console.log(errors.length ? `decisions: ${errors.length} problem(s)` : `decisions: ${decisions.length} decisions, frontmatter valid`);
  return errors.length ? 1 : 0;
}

if (process.argv[1] && resolve(process.argv[1]) === fileURLToPath(import.meta.url)) {
  try {
    process.exitCode = main(process.argv.slice(2));
  } catch (error) {
    console.error(`check-decisions: ${error.message}`);
    process.exitCode = 2;
  }
}
