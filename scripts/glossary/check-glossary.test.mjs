import assert from 'node:assert/strict';
import { test } from 'node:test';
import { compare, domainTypes, identifiers, stem, words } from '../check-glossary.mjs';

test('words split PascalCase, kebab and spaces, and cut each to its stem', () => {
  assert.deepEqual(words('ItemAssigned'), ['item', 'assign']);
  assert.deepEqual(words('Due-soon notice'), ['due', 'soon', 'notic']);
  assert.equal(stem('Assignment'), stem('assigned'));
  assert.equal(stem('Id'), 'id');
});

test('identifiers are the PascalCase words of the code, outside strings and line comments', () => {
  const names = identifiers('public sealed record ItemAdded(ItemId Id); // Ignored\nvar x = "NotThis";');
  assert.ok(names.has('ItemAdded') && names.has('ItemId'));
  assert.ok(!names.has('Ignored') && !names.has('NotThis'));
});

test('domain types are the top-level public and internal types', () => {
  assert.deepEqual(domainTypes('public sealed class Item\n{\n    public sealed record Nested;\n}\ninternal readonly record struct ItemId(Guid Value);'), ['Item', 'ItemId']);
});

test('a term is found when an identifier holds its words in order; a type is explained when it holds a term', () => {
  const r = compare(['Item', 'Due date', 'Kill switch'], new Set(['ItemDueDate', 'SwitchKill']), ['ItemId', 'Title']);
  assert.deepEqual(r.missing, ['Kill switch']);
  assert.deepEqual(r.unexplained, ['Title']);
});
