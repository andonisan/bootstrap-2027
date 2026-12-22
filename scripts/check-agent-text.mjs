#!/usr/bin/env node
import { spawnSync } from 'node:child_process';
import { existsSync, readFileSync } from 'node:fs';
import { join, posix } from 'node:path';
import { fileURLToPath } from 'node:url';
import { committedVersions } from './change/base.mjs';

const HELP = `The text an agent reads cites only what exists, and stays within its budget.

  node scripts/check-agent-text.mjs

Over AGENTS.md, CLAUDE.md, README.md, ARCHITECTURE.md, DESIGN.md, docs/chaos.md, and any .agents/**/*.md or .claude/**/*.md:
  - a path in backticks that starts with a tracked top-level folder or file matches a tracked file (<Name> and * match anything);
  - a step after --step or aspire do is one of node scripts/verify.mjs --list;
  - a rule id (BOOT001, CQS008, DDD001, OPT001) is one src/Bootstrap.Analyzers/Rules.cs declares.
The budget is agentText in quality.config.json: for each file or glob, the most bytes it may hold. A budget only shrinks:
it may not be larger than in HEAD or in the base of the change (BASE_REF, else the merge base with origin/main).`;

const FILES = ['AGENTS.md', 'CLAUDE.md', 'README.md', 'ARCHITECTURE.md', 'DESIGN.md', 'apps/web/GLOSSARY.md', 'docs/chaos.md', '.agents/**/*.md', '.claude/**/*.md'];
const PIPELINES = new Set(['ci', 'commit-stage', 'acceptance-stage', '<step>']);
const UNTRACKED = /^(\.loop|\.verify|_site|node_modules|docs\/health)\//;
const FENCE = /^```[^\n]*\n([\s\S]*?)^```/gm;
const CODE = /`([^`\n]+)`/g;
const STEP = /(?:--step\s+|aspire do\s+)(<step>|[a-z0-9][a-z0-9-]*)/g;
const RULE = /\b(?:BOOT|CQS|DDD|OPT)\d{3}\b/g;
const LINK = /\]\(([^)\s#]+)(?:#[^)]*)?\)/g;
const NOT_A_PATH = /[\s{}$=()|"']|^-|^https?:|\.\.\./;

const git = (root, ...args) => {
  const result = spawnSync('git', args, { cwd: root, encoding: 'utf8', maxBuffer: 1 << 26 });
  return result.status === 0 ? result.stdout.split('\n').filter(Boolean) : [];
};

const WILDCARD = /<[^>]+>|\*\*?/;

export function matchesPath(pattern, candidate, { whole = false } = {}) {
  const [first, ...rest] = pattern.split(WILDCARD);
  if (!candidate.startsWith(first)) return false;
  let at = first.length;
  for (const [index, part] of rest.entries()) {
    const last = index === rest.length - 1;
    const found = whole && last ? (candidate.endsWith(part) && candidate.length - part.length >= at ? candidate.length - part.length : -1) : candidate.indexOf(part, at);
    if (found < 0) return false;
    at = found + part.length;
  }
  return !whole || rest.length > 0 || candidate.length === first.length;
}

export function citedPaths(text, roots) {
  const cited = [];
  for (const [, code] of text.matchAll(CODE)) {
    const path = code.replace(/^\.\//, '').replace(/:\d+(-\d+)?$/, '');
    if (NOT_A_PATH.test(path) || UNTRACKED.test(path) || path.startsWith('/')) continue;
    const head = path.split('/')[0];
    if (!roots.has(head) || (!path.includes('/') && !path.includes('.'))) continue;
    cited.push(path);
  }
  return cited;
}

export function textProblems({ file, text, tracked, steps, rules }) {
  const roots = new Set(tracked.map((path) => path.split('/')[0]));
  const problems = [];
  for (const path of new Set(citedPaths(text, roots))) {
    if (!tracked.some((candidate) => matchesPath(path, candidate))) problems.push(`${file}: \`${path}\` matches no tracked file`);
  }
  for (const [, target] of text.replace(FENCE, '').matchAll(LINK)) {
    if (/^[a-z][a-z0-9+.-]*:/i.test(target)) continue;
    const path = posix.normalize(posix.join(posix.dirname(file), target)).replace(/\/$/, '');
    if (UNTRACKED.test(`${path}/`) || path.startsWith('..')) continue;
    if (!tracked.some((candidate) => candidate === path || candidate.startsWith(`${path}/`))) problems.push(`${file}: the link to ${target} leads to no tracked file`);
  }
  const code = [...[...text.matchAll(FENCE)].map(([, block]) => block.replace(/\s#.*$/gm, '')), ...[...text.replace(FENCE, '').matchAll(CODE)].map(([, span]) => span)].join('\n');
  for (const [, step] of code.matchAll(STEP))
    if (!steps.has(step) && !PIPELINES.has(step)) problems.push(`${file}: the step ${step} is not in node scripts/verify.mjs --list`);
  if (rules)
    for (const [rule] of text.matchAll(RULE))
      if (!rules.has(rule)) problems.push(`${file}: the rule ${rule} is not in src/Bootstrap.Analyzers/Rules.cs`);
  return [...new Set(problems)];
}

export function budgetProblems(budgets, sizes) {
  const problems = [];
  for (const [glob, max] of Object.entries(budgets)) {
    const bytes = Object.entries(sizes).filter(([file]) => matchesPath(glob, file, { whole: true })).reduce((sum, [, size]) => sum + size, 0);
    if (bytes > max) problems.push(`${glob} holds ${bytes} bytes, over its budget of ${max}: move a rule into a check, or cut it`);
  }
  return problems;
}

export function looserBudgets(now, before, where = 'HEAD') {
  return Object.entries(before ?? {})
    .filter(([glob, max]) => !(glob in now) || now[glob] > max)
    .map(([glob, max]) => `the budget of ${glob} was ${max} bytes in ${where} and is ${now[glob] ?? 'gone'}: a budget only shrinks`);
}

export function check(root) {
  const tracked = git(root, 'ls-files');
  const files = git(root, 'ls-files', ...FILES.map((glob) => `:(glob)${glob}`)).filter((file) => existsSync(join(root, file)));
  const listed = spawnSync('node', ['scripts/verify.mjs', '--list'], { cwd: root, encoding: 'utf8' });
  const steps = new Set(listed.status === 0 ? JSON.parse(listed.stdout).map((step) => step.id) : []);
  const rulesFile = join(root, 'src/Bootstrap.Analyzers/Rules.cs');
  const rules = existsSync(rulesFile) ? new Set(readFileSync(rulesFile, 'utf8').match(RULE) ?? []) : null;
  const problems = [];
  const sizes = {};
  for (const file of files) {
    const text = readFileSync(join(root, file), 'utf8');
    sizes[file] = Buffer.byteLength(text);
    problems.push(...textProblems({ file, text, tracked, steps, rules }));
  }
  const budgets = JSON.parse(readFileSync(join(root, 'quality.config.json'), 'utf8')).agentText ?? {};
  problems.push(...budgetProblems(budgets, sizes));
  for (const { where, text } of committedVersions(root, 'quality.config.json')) problems.push(...looserBudgets(budgets, JSON.parse(text).agentText, where));
  return { files, sizes, problems };
}

if (process.argv[1] === fileURLToPath(import.meta.url)) {
  if (process.argv.includes('--help')) {
    console.log(HELP);
    process.exit(0);
  }
  const { files, sizes, problems } = check(join(import.meta.dirname, '..'));
  for (const problem of problems) console.error(`FAIL ${problem}`);
  const bytes = Object.values(sizes).reduce((sum, size) => sum + size, 0);
  console.log(`agent text: ${files.length} files, ${bytes} bytes, ${problems.length} problem(s)`);
  process.exit(problems.length ? 1 : 0);
}
