import assert from 'node:assert/strict';
import { test } from 'node:test';
import { judge, kindOf, scan, todayFrom } from '../check-comments.mjs';

const texts = (source, kind) => scan(source, kind).comments.map((c) => c.text);

test('finds line, block and JSX comments in scripts, with their lines', () => {
  const { comments } = scan('#!/usr/bin/env node\nconst a = 1; // one\n/* two\n */\nconst b = <p>{/* three */}</p>;\n', 'js');
  assert.deepEqual(comments.map((c) => [c.line, c.text]), [[2, '// one'], [3, '/* two\n */'], [5, '/* three */']]);
});

test('skips strings, template literals and regular expressions', () => {
  const source = [
    "const url = 'https://example.com/*x*/';",
    'const t = `a // b ${"/* c */"} ${{ d: 1 }.d} e`;',
    'const r = /\\/\\/ [/*] not/.test(url);',
    'const half = 4 / 2 / 1;',
  ].join('\n');
  assert.deepEqual(texts(source, 'js'), []);
});

test('in CSS only block comments count, and url() keeps its slashes', () => {
  assert.deepEqual(texts('a { background: url(https://x.test/a.png); }\n/* tokens */\n', 'css'), ['/* tokens */']);
});

test('in C# skips strings, verbatim and raw strings and chars, and finds pragmas', () => {
  const source = [
    'var a = "// no"; var b = @"/* ""no"" */"; var c = \'/\';',
    'var d = """',
    '    // inside a raw string',
    '    """;',
    '#pragma warning disable CS0168 // reason',
    'var e = $"{a} // no";',
  ].join('\n');
  const result = scan(source, 'cs');
  assert.deepEqual(result.comments.map((c) => [c.line, c.text]), [[5, '// reason']]);
  assert.deepEqual(result.pragmas.map((p) => p.line), [5]);
});

test('a comment passes only with a day from today to 90 days ahead', () => {
  const today = '2026-12-06';
  assert.equal(judge('// until 2026-12-06: today', today), null);
  assert.equal(judge('// until 2027-03-06: the last day allowed', today), null);
  assert.equal(judge('/* until 2027-01-10: block */', today), null);
  assert.match(judge('// until 2027-03-07: too far', today), /at most 90/);
  assert.match(judge('// until 2026-12-05: gone', today), /expired/);
  assert.match(judge('// Adds one.', today), /no expiry/);
  assert.match(judge('// until 2027-01-10 no colon', today), /no expiry/);
  assert.match(judge('// until 2027-02-30: no such day', today), /not a day/);
});

test('today comes from BOOTSTRAP_TODAY, else the UTC date', () => {
  assert.equal(todayFrom({ BOOTSTRAP_TODAY: '2027-01-01' }), '2027-01-01');
  assert.equal(todayFrom({}, new Date('2026-12-06T23:30:00Z')), '2026-12-06');
  assert.throws(() => todayFrom({ BOOTSTRAP_TODAY: 'tomorrow' }), /not a day/);
});

test('the kinds of file it reads', () => {
  assert.equal(kindOf('apps/web/src/a.tsx'), 'js');
  assert.equal(kindOf('scripts/a.mjs'), 'js');
  assert.equal(kindOf('apps/web/src/a.css'), 'css');
  assert.equal(kindOf('src/A.cs'), 'cs');
  assert.equal(kindOf('README.md'), null);
});
