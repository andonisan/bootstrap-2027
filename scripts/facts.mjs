import { spawnSync } from 'node:child_process';
import { existsSync, readFileSync } from 'node:fs';
import { join } from 'node:path';

const VERSION = String.raw`v?(\d+\.\d+(?:\.\d+)?(?:-[0-9A-Za-z][0-9A-Za-z.]*)?)`;
const NAMED_VERSION = new RegExp(String.raw`(\x60?)(@?[A-Za-z][\w./@-]*)\1[ @]${VERSION}`, 'g');
const NUGET_SHAPE = /^[A-Z]\w*(?:\.[A-Z]\w*)+$/;
const STEP_LIST = /((?:`[a-z0-9-]+`(?:, |,? and |,? or ))*`[a-z0-9-]+`) steps?\b/g;
const STEP_FLAG = /--step\s+([a-z0-9][a-z0-9-]*)/g;
const RESOURCE_BEFORE = /`([a-z0-9-]+)` resources?\b/g;
const RESOURCE_AFTER = /\bresources? `([a-z0-9-]+)`/g;
const SQL_WORD = /`sql`|(?<![\w./-])sql\.[A-Z]|\(sql[),]/;
const SQL_SERVER = /\bSQL Server\b|\bSqlException\b|\bSqlClient\b/g;
const REMOVED = /\bremoved\b/i;
const DECISION_LINK = /\[[^\]]*\]\([^)]*\d{4}-\d{2}-\d{2}-[a-z0-9-]+\.md[^)]*\)/g;
const HREF = /\]\([^)]*\)/g;

const read = (root, file) => (existsSync(join(root, file)) ? readFileSync(join(root, file), 'utf8') : null);

function tracked(root, ...patterns) {
  const result = spawnSync('git', ['ls-files', ...patterns], { cwd: root, encoding: 'utf8' });
  return result.status === 0 ? result.stdout.split('\n').filter(Boolean) : [];
}

export function pinnedVersions(root) {
  const pins = new Map();
  const pin = (name, version, source) => {
    const key = name.toLowerCase();
    if (!pins.has(key)) pins.set(key, { versions: new Set(), sources: new Set() });
    pins.get(key).versions.add(version.replace(/^[\^~]/, ''));
    pins.get(key).sources.add(source);
  };
  const props = read(root, 'Directory.Packages.props') ?? '';
  for (const [, name, version] of props.matchAll(/<PackageVersion\s+Include="([^"]+)"\s+Version="([^"]+)"/g)) pin(name, version, 'Directory.Packages.props');
  const tools = read(root, '.config/dotnet-tools.json');
  for (const [name, tool] of Object.entries(tools ? JSON.parse(tools).tools ?? {} : {})) pin(name, tool.version, '.config/dotnet-tools.json');
  for (const file of tracked(root, 'package.json', 'apps/web/package.json')) {
    const json = JSON.parse(read(root, file));
    for (const [name, version] of Object.entries({ ...json.dependencies, ...json.devDependencies })) pin(name, version, file);
  }
  for (const file of tracked(root, ':(glob)scripts/*.mjs'))
    for (const [, name, version] of read(root, file).matchAll(/['"](@?[a-z0-9][\w./-]*)@(\d+\.\d+\.\d+[\w.-]*)['"]/g)) pin(name, version, file);
  return pins;
}

export function appHostResources(root) {
  const files = tracked(root, 'src/**/AppHost.cs');
  if (!files.length) return null;
  const names = new Set();
  const methods = new Set();
  for (const file of files)
    for (const [, method, name] of read(root, file).matchAll(/\.Add(\w+)\(\s*"([^"]+)"/g)) {
      names.add(name);
      methods.add(method);
    }
  return { names, methods };
}

export const factSources = (root) => ({ pins: pinnedVersions(root), resources: appHostResources(root) });

const sameOrPrefix = (written, pinned) => pinned === written || pinned.startsWith(`${written}.`) || pinned.startsWith(`${written}-`);

function stepProblems(line, steps) {
  if (REMOVED.test(line)) return [];
  const problems = [];
  for (const match of line.matchAll(STEP_LIST)) {
    if (/\b(?:a|an) $/i.test(line.slice(0, match.index))) continue;
    for (const [, id] of match[1].matchAll(/`([a-z0-9-]+)`/g))
      if (!steps.includes(id)) problems.push(`the step \`${id}\` is not a step of node scripts/verify.mjs --list`);
  }
  for (const [, id] of line.matchAll(STEP_FLAG))
    if (!steps.includes(id)) problems.push(`--step ${id} names no step of node scripts/verify.mjs --list`);
  return problems;
}

function resourceProblems(line, resources) {
  const problems = [];
  if (resources) {
    const known = [...resources.names].join(', ');
    const cited = [...line.matchAll(RESOURCE_BEFORE), ...line.matchAll(RESOURCE_AFTER)].map((m) => m[1]);
    for (const method of resources.methods)
      for (const [, name] of line.matchAll(new RegExp(String.raw`\.Add${method}\(\s*"([^"]+)"`, 'g'))) cited.push(name);
    for (const name of cited) if (!resources.names.has(name)) problems.push(`the resource \`${name}\` is not declared in AppHost.cs (${known})`);
  }
  if (SQL_WORD.test(line.replace(HREF, ']'))) problems.push('`sql` is no resource: the AppHost declares `postgres` and its database `bootstrap`');
  return problems;
}

function historyProblems(line) {
  return [...new Set([...line.replace(DECISION_LINK, '').matchAll(SQL_SERVER)].map((m) => m[0]))]
    .map((word) => `"${word}" names the database the repository left; only a decision that supersedes another tells that history`);
}

function versionProblems(line, pins, history) {
  const problems = [];
  for (const [, , name, raw] of line.replace(HREF, ']').matchAll(NAMED_VERSION)) {
    const version = raw.replace(/\.+$/, '');
    const pinned = pins.get(name.toLowerCase());
    if (pinned && ![...pinned.versions].some((v) => sameOrPrefix(version, v)))
      problems.push(`"${name} ${version}" is not the pinned ${[...pinned.versions].join(' or ')} (${[...pinned.sources].join(', ')}): write that version, or none`);
    else if (!pinned && !history && NUGET_SHAPE.test(name))
      problems.push(`"${name} ${version}" is a version of a package the repository does not pin: remove the version`);
  }
  return problems;
}

export function checkFacts(text, { steps, pins = new Map(), resources = null, history = false, offset = 0 }) {
  const problems = [];
  for (const [index, line] of text.split('\n').entries()) {
    const found = [
      ...stepProblems(line, steps),
      ...resourceProblems(line, resources),
      ...(history ? [] : historyProblems(line)),
      ...versionProblems(line, pins, history),
    ];
    problems.push(...found.map((problem) => `line ${index + 1 + offset}: ${problem}`));
  }
  return problems;
}
