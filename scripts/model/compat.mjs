// Compatibility of the integration events between two AsyncAPI documents: the one of the base commit and the one the code
// gives now. A consumer reads events written before and after a change (the outbox keeps old rows), so a change is
// compatible only when both sides still read each other: a new message, or a new field that may be missing or null.
// Breaking: a message removed, a field removed or renamed, a field's type changed, or a field that turns required or
// turns optional. A breaking change goes out as a new message, versioned by name (Assignment -> AssignmentV2), and the old
// message can then be removed.

const VERSIONED = /^(.*?)V(\d+)$/;

/** The schema of a message's payload, following one local $ref. */
function payloadOf(document, message) {
  const payload = message?.payload ?? {};
  const ref = payload.$ref?.match(/^#\/components\/schemas\/(.+)$/)?.[1];
  return ref ? document.components?.schemas?.[ref] ?? {} : payload;
}

const types = (schema) => [schema?.type ?? []].flat();

/** A field may be absent or null: it is not in `required`, or null is one of its types. */
const optional = (schema, name) => !(schema.required ?? []).includes(name) || types(schema.properties?.[name]).includes('null');

/** The type of a field without null, and its format: what a reader parses. */
const shape = (field) => JSON.stringify({ type: types(field).filter((t) => t !== 'null').sort(), format: field?.format ?? null, items: field?.items ?? null });

/** True when `after` has a later version of the message `name` (NameV2, NameV3, ...). */
function hasSuccessor(after, name) {
  const base = name.match(VERSIONED)?.[1] ?? name;
  const version = Number(name.match(VERSIONED)?.[2] ?? 1);
  return Object.keys(after).some((other) => other.match(VERSIONED)?.[1] === base && Number(other.match(VERSIONED)[2]) > version);
}

/** The changes from `before` to `after`, each { message, field?, change, breaking }. */
export function eventChanges(before, after) {
  const was = before?.components?.messages ?? {};
  const is = after?.components?.messages ?? {};
  const changes = [];
  for (const name of Object.keys(is).filter((name) => !(name in was)))
    changes.push({ message: name, change: 'new message', breaking: false });
  for (const name of Object.keys(was)) {
    if (!(name in is)) {
      const versioned = hasSuccessor(is, name);
      changes.push({ message: name, change: versioned ? 'removed, replaced by a later version' : 'message removed', breaking: !versioned });
      continue;
    }
    const old = payloadOf(before, was[name]);
    const now = payloadOf(after, is[name]);
    const fields = new Set([...Object.keys(old.properties ?? {}), ...Object.keys(now.properties ?? {})]);
    for (const field of fields) {
      const oldField = old.properties?.[field];
      const newField = now.properties?.[field];
      if (!newField) changes.push({ message: name, field, change: 'field removed or renamed', breaking: true });
      else if (!oldField) {
        const free = optional(now, field);
        changes.push({ message: name, field, change: free ? 'new optional field' : 'new required field', breaking: !free });
      } else if (shape(oldField) !== shape(newField)) changes.push({ message: name, field, change: 'type changed', breaking: true });
      else if (optional(old, field) && !optional(now, field)) changes.push({ message: name, field, change: 'optional became required', breaking: true });
      else if (!optional(old, field) && optional(now, field)) changes.push({ message: name, field, change: 'required became optional', breaking: true });
    }
  }
  return changes;
}

/** One line for a change, as the model step prints it. */
export const describeChange = ({ message, field, change, breaking }) =>
  `${breaking ? 'BREAKING' : 'compatible'}: ${message}${field ? `.${field}` : ''}: ${change}${breaking ? ` (publish it as ${message.replace(VERSIONED, '$1')}V${Number(message.match(VERSIONED)?.[2] ?? 1) + 1} instead)` : ''}`;
