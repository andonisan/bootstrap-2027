#!/usr/bin/env node
import { spawnSync } from 'node:child_process';
import { existsSync, readFileSync } from 'node:fs';
import { join } from 'node:path';

const ROOT = join(import.meta.dirname, '..');
export const MAX_DAYS = 90;
const GENERATED = /(\/Migrations\/|\.g\.cs$|\.gen\.ts$)/;
const SCRIPT = /\.(ts|tsx|mts|cts|js|jsx|mjs|cjs)$/;
const STYLE = /\.css$/;
const ANALYZER_PROJECTS = /^(src\/Bootstrap\.Analyzers|tests\/Bootstrap\.Analyzers\.Tests)\/.*\.cs$/;
const EXPIRY = /^until (\d{4}-\d{2}-\d{2}): \S/;

const HELP = `node scripts/check-comments.mjs

Fails on any comment that does not start with its expiry day, over the whole repository:
  // until YYYY-MM-DD: reason        /* until YYYY-MM-DD: reason */
The day is at most ${MAX_DAYS} days after today, and not before it.

Over: tracked and untracked .ts, .tsx, .mts, .js, .mjs and .css files, and the .cs files of
src/Bootstrap.Analyzers and its tests, which BOOT004 and BOOT005 cannot analyze (an analyzer
does not run on itself). BOOT004 checks every other .cs file in the build.
Skipped: migrations, *.g.cs, *.gen.ts and a shebang on the first line.
Also fails on a #pragma warning disable in those .cs files, and on a [SuppressMessage]
without a Justification anywhere.

Today is BOOTSTRAP_TODAY (YYYY-MM-DD) when it is set, else the UTC date; the build reads the
same variable, so BOOTSTRAP_TODAY=<a day> shows what will have expired by then.

Why: docs/practices/comments-expire.md and docs/decisions/2026-12-06-comments-expire.md.`;

export function kindOf(path) {
  if (SCRIPT.test(path)) return 'js';
  if (STYLE.test(path)) return 'css';
  if (path.endsWith('.cs')) return 'cs';
  return null;
}

const REGEX_AFTER_WORD = new Set(['return', 'typeof', 'instanceof', 'case', 'do', 'else', 'in', 'of', 'new', 'delete', 'void', 'throw', 'yield', 'await']);

class Scanner {
  constructor(text, kind) {
    this.text = text;
    this.kind = kind;
    this.i = 0;
    this.found = [];
    this.pragmas = [];
    this.last = '';
  }

  lineAt(index) {
    let line = 1;
    for (let k = 0; k < index; k++) if (this.text[k] === '\n') line++;
    return line;
  }

  record(start, end) {
    this.found.push({ index: start, text: this.text.slice(start, end) });
  }

  until(token, from) {
    const end = this.text.indexOf(token, from);
    return end < 0 ? this.text.length : end + token.length;
  }

  quoted(quote) {
    const t = this.text;
    let k = this.i + 1;
    while (k < t.length && t[k] !== quote && t[k] !== '\n') {
      if (t[k] === '\\') k++;
      k++;
    }
    this.i = k + 1;
  }

  template() {
    const t = this.text;
    this.i++;
    while (this.i < t.length && t[this.i] !== '`') {
      if (t[this.i] === '\\') this.i += 2;
      else if (t.startsWith('${', this.i)) {
        this.i += 2;
        this.code('}');
      } else this.i++;
    }
    this.i++;
  }

  regexAllowed() {
    return this.last === '' || /^[(,=:[!&|?{};+\-*%<>~^]$/.test(this.last) || REGEX_AFTER_WORD.has(this.last);
  }

  regex() {
    const t = this.text;
    let k = this.i + 1;
    let inClass = false;
    while (k < t.length && t[k] !== '\n') {
      if (t[k] === '\\') k++;
      else if (t[k] === '[') inClass = true;
      else if (t[k] === ']') inClass = false;
      else if (t[k] === '/' && !inClass) {
        this.i = k + 1;
        return true;
      }
      k++;
    }
    return false;
  }

  csharpString() {
    const t = this.text;
    let k = this.i;
    while (t[k] === '$' || t[k] === '@') k++;
    const verbatim = t.slice(this.i, k).includes('@');
    let quotes = 0;
    while (t[k + quotes] === '"') quotes++;
    if (quotes >= 3) {
      this.i = this.until('"'.repeat(quotes), k + quotes);
      return;
    }
    if (verbatim) {
      k++;
      while (k < t.length && !(t[k] === '"' && t[k + 1] !== '"')) k += t[k] === '"' ? 2 : 1;
      this.i = k + 1;
      return;
    }
    this.i = k;
    this.quoted('"');
  }

  directive() {
    const t = this.text;
    const end = t.indexOf('\n', this.i);
    const stop = end < 0 ? t.length : end;
    const line = t.slice(this.i, stop);
    if (/^#\s*pragma\s+warning\s+disable/.test(line)) this.pragmas.push({ index: this.i, text: line });
    const comment = line.indexOf('//');
    if (comment >= 0) this.record(this.i + comment, stop);
    this.i = stop;
  }

  atLineStart() {
    let k = this.i - 1;
    while (k >= 0 && (this.text[k] === ' ' || this.text[k] === '\t')) k--;
    return k < 0 || this.text[k] === '\n';
  }

  word() {
    let k = this.i;
    while (k < this.text.length && /[\w$]/.test(this.text[k])) k++;
    this.last = this.text.slice(this.i, k);
    this.i = k;
  }

  comment() {
    const t = this.text;
    if (t[this.i + 1] === '/' && this.kind !== 'css') {
      const end = t.indexOf('\n', this.i);
      const stop = end < 0 ? t.length : end;
      this.record(this.i, stop);
      this.i = stop;
      return true;
    }
    if (t[this.i + 1] === '*') {
      const end = this.until('*/', this.i + 2);
      this.record(this.i, end);
      this.i = end;
      return true;
    }
    return false;
  }

  literal() {
    const t = this.text;
    const c = t[this.i];
    if (this.kind === 'cs' && (c === '"' || ((c === '$' || c === '@') && /^[$@]+"/.test(t.slice(this.i, this.i + 4))))) this.csharpString();
    else if (c === '"' || c === "'") this.quoted(c);
    else if (c === '`' && this.kind === 'js') this.template();
    else if (c === '#' && this.kind === 'cs' && this.atLineStart()) {
      this.directive();
      return true;
    } else if (c === '/' && this.kind === 'js' && this.regexAllowed() && this.regex()) this.last = '/';
    else return false;
    if (c !== '/') this.last = '"';
    return true;
  }

  code(closing = null) {
    const t = this.text;
    let depth = 0;
    while (this.i < t.length) {
      const c = t[this.i];
      if (c === '/' && this.comment()) continue;
      if (this.literal()) continue;
      if (/[A-Za-z_$]/.test(c)) {
        this.word();
        continue;
      }
      if (closing && c === '{') depth++;
      if (closing && c === closing && depth-- === 0) {
        this.i++;
        this.last = c;
        return;
      }
      if (!/\s/.test(c)) this.last = c;
      this.i++;
    }
  }
}

export function scan(text, kind) {
  const scanner = new Scanner(text, kind);
  if (kind === 'js' && text.startsWith('#!')) scanner.i = Math.max(0, text.indexOf('\n'));
  scanner.code();
  const withLine = (entry) => ({ line: scanner.lineAt(entry.index), text: entry.text });
  return { comments: scanner.found.map(withLine), pragmas: scanner.pragmas.map(withLine) };
}

export function body(comment) {
  return comment.replace(/^\/\/+\s?|^\/\*+\s?/, '').replace(/\s*\*\/$/, '');
}

const DAY = 24 * 60 * 60 * 1000;
export function judge(comment, today) {
  const match = EXPIRY.exec(body(comment));
  if (!match) return 'has no expiry: start it with "until YYYY-MM-DD: reason", or move its why to a decision, a practice sheet or a name';
  const day = Date.parse(`${match[1]}T00:00:00Z`);
  if (Number.isNaN(day) || new Date(day).toISOString().slice(0, 10) !== match[1]) return `has an expiry that is not a day: ${match[1]}`;
  const days = Math.round((day - Date.parse(`${today}T00:00:00Z`)) / DAY);
  if (days < 0) return `expired on ${match[1]}: remove it and what it was waiting for`;
  if (days > MAX_DAYS) return `expires on ${match[1]}, ${days} days after ${today}; at most ${MAX_DAYS}`;
  return null;
}

export function todayFrom(env, now = new Date()) {
  const value = env.BOOTSTRAP_TODAY;
  if (value && !/^\d{4}-\d{2}-\d{2}$/.test(value)) throw new Error(`BOOTSTRAP_TODAY is not a day (YYYY-MM-DD): ${value}`);
  return value || now.toISOString().slice(0, 10);
}

function files() {
  const r = spawnSync('git', ['ls-files', '-co', '--exclude-standard'], { cwd: ROOT, encoding: 'utf8', maxBuffer: 64 << 20 });
  if (r.status !== 0) throw new Error(`git ls-files failed: ${r.stderr}`);
  return r.stdout.split('\n').filter((f) => f && existsSync(join(ROOT, f)) && !GENERATED.test(f));
}

function suppressionsWithoutJustification(name, source) {
  return source.split('\n').flatMap((line, i) =>
    /\[(assembly:\s*)?SuppressMessage\(/.test(line) && !/Justification\s*=/.test(line)
      ? [`${name}:${i + 1}: [SuppressMessage] without a Justification: ${line.trim()}`] : []);
}

function check(name, kind, source, today) {
  const failures = [];
  const { comments, pragmas } = scan(source, kind);
  for (const pragma of pragmas)
    failures.push(`${name}:${pragma.line}: #pragma warning disable; suppress with [SuppressMessage(..., Justification = "...")] or in .editorconfig`);
  for (const comment of comments) {
    const problem = judge(comment.text, today);
    if (problem) failures.push(`${name}:${comment.line}: the comment ${problem}: ${comment.text.split('\n')[0].trim()}`);
  }
  return { failures, total: comments.length };
}

function main() {
  if (process.argv.includes('--help')) {
    console.log(HELP);
    return;
  }
  const today = todayFrom(process.env);
  const failures = [];
  let total = 0;
  for (const name of files()) {
    const kind = kindOf(name);
    if (!kind) continue;
    const source = readFileSync(join(ROOT, name), 'utf8');
    if (kind === 'cs') failures.push(...suppressionsWithoutJustification(name, source));
    if (kind === 'cs' && !ANALYZER_PROJECTS.test(name)) continue;
    const result = check(name, kind, source, today);
    failures.push(...result.failures);
    total += result.total;
  }
  for (const failure of failures) console.error(`FAIL ${failure}`);
  const commentFailures = failures.filter((f) => f.includes(': the comment ')).length;
  console.log(`today ${today}: ${total} comments, ${total - commentFailures} with an expiry; ${failures.length} failures`);
  if (failures.length) process.exitCode = 1;
}

if (import.meta.main) main();
