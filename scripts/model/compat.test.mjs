// The compatibility check of the integration events, on two small AsyncAPI documents.
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { describeChange, eventChanges } from './compat.mjs';

const doc = (messages) => ({
  components: {
    messages: Object.fromEntries(Object.keys(messages).map((name) => [name, { name, payload: { $ref: `#/components/schemas/${name}` } }])),
    schemas: messages,
  },
});
const assignment = (properties = {}, required = ['id', 'title']) => ({
  type: 'object',
  properties: { id: { type: 'string', format: 'uuid' }, title: { type: 'string' }, ...properties },
  required,
});
const before = doc({ Assignment: assignment() });
const only = (after) => eventChanges(before, after).map(({ field, change, breaking }) => ({ field, change, breaking }));

test('the same document has no changes', () => {
  assert.deepEqual(eventChanges(before, before), []);
});

test('a new message and a new optional or nullable field are compatible', () => {
  assert.deepEqual(eventChanges(before, doc({ Assignment: assignment(), Reminder: assignment() })),
    [{ message: 'Reminder', change: 'new message', breaking: false }]);
  assert.deepEqual(only(doc({ Assignment: assignment({ dueDate: { type: 'string' } }) })), [{ field: 'dueDate', change: 'new optional field', breaking: false }]);
  assert.deepEqual(only(doc({ Assignment: assignment({ dueDate: { type: ['string', 'null'] } }, ['id', 'title', 'dueDate']) })),
    [{ field: 'dueDate', change: 'new optional field', breaking: false }]);
});

test('a new required field, a removed or renamed field and a changed type break', () => {
  assert.deepEqual(only(doc({ Assignment: assignment({ dueDate: { type: 'string' } }, ['id', 'title', 'dueDate']) })),
    [{ field: 'dueDate', change: 'new required field', breaking: true }]);
  assert.deepEqual(only(doc({ Assignment: { ...assignment(), properties: { id: { type: 'string', format: 'uuid' }, name: { type: 'string' } } } })), [
    { field: 'title', change: 'field removed or renamed', breaking: true },
    { field: 'name', change: 'new optional field', breaking: false },
  ]);
  assert.deepEqual(only(doc({ Assignment: assignment({ id: { type: 'integer' } }) })), [{ field: 'id', change: 'type changed', breaking: true }]);
  assert.deepEqual(only(doc({ Assignment: assignment({ id: { type: 'string', format: 'date' } }) })), [{ field: 'id', change: 'type changed', breaking: true }]);
});

test('a field that turns required or optional breaks, and null alone is not a type change', () => {
  const optionalTitle = doc({ Assignment: assignment({}, ['id']) });
  assert.deepEqual(eventChanges(optionalTitle, before).map(({ change, breaking }) => ({ change, breaking })), [{ change: 'optional became required', breaking: true }]);
  assert.deepEqual(only(optionalTitle), [{ field: 'title', change: 'required became optional', breaking: true }]);
  assert.deepEqual(only(doc({ Assignment: assignment({ title: { type: ['null', 'string'] } }) })), [{ field: 'title', change: 'required became optional', breaking: true }]);
});

test('a removed message breaks unless a later version replaces it', () => {
  assert.deepEqual(eventChanges(before, doc({})), [{ message: 'Assignment', change: 'message removed', breaking: true }]);
  assert.deepEqual(eventChanges(before, doc({ AssignmentV2: assignment() })), [
    { message: 'AssignmentV2', change: 'new message', breaking: false },
    { message: 'Assignment', change: 'removed, replaced by a later version', breaking: false },
  ]);
  const v2 = doc({ AssignmentV2: assignment() });
  assert.equal(eventChanges(v2, doc({ AssignmentV3: assignment() }))[1].breaking, false);
  assert.equal(eventChanges(v2, doc({ Assignment: assignment() }))[1].breaking, true);
});

test('an inline payload is read as it is, and each change reads as one line', () => {
  const inline = { components: { messages: { Ping: { payload: { type: 'object', properties: { at: { type: 'string' } }, required: ['at'] } } } } };
  assert.deepEqual(eventChanges(inline, { components: { messages: { Ping: { payload: { type: 'object', properties: {} } } } } }),
    [{ message: 'Ping', field: 'at', change: 'field removed or renamed', breaking: true }]);
  assert.equal(describeChange({ message: 'Assignment', field: 'title', change: 'type changed', breaking: true }),
    'BREAKING: Assignment.title: type changed (publish it as AssignmentV2 instead)');
  assert.equal(describeChange({ message: 'AssignmentV2', change: 'message removed', breaking: true }),
    'BREAKING: AssignmentV2: message removed (publish it as AssignmentV3 instead)');
  assert.equal(describeChange({ message: 'Reminder', change: 'new message', breaking: false }), 'compatible: Reminder: new message');
  assert.deepEqual(eventChanges(undefined, undefined), []);
});
