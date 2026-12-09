import assert from 'node:assert/strict';
import { test } from 'node:test';
import { rawColours } from './raw-colours.mjs';

test('a colour written by hand is found with its line', () => {
  const text = ['<span className="text-sm text-[#ff0000]">', '<p className="bg-amber-100 text-green-700">', "style={{ color: 'rgb(0 0 0)' }}"].join('\n');
  assert.deepEqual(rawColours(text), [
    { line: 1, colour: '#ff0000' },
    { line: 2, colour: 'bg-amber-100' },
    { line: 2, colour: 'text-green-700' },
    { line: 3, colour: 'rgb(' },
  ]);
});

test('a token, an anchor and an id are no colour', () => {
  assert.deepEqual(rawColours('<a href="#main" className="text-danger border-border text-muted-foreground bg-surface">#12</a>'), []);
});
