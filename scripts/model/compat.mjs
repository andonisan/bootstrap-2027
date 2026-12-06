
const VERSIONED = /^(.*?)V(\d+)$/;

function payloadOf(document, message) {
  const payload = message?.payload ?? {};
  const ref = payload.$ref?.match(/^#\/components\/schemas\/(.+)$/)?.[1];
  return ref ? document.components?.schemas?.[ref] ?? {} : payload;
}

const types = (schema) => [schema?.type ?? []].flat();

const mayBeMissingOrNull = (schema, name) => !(schema.required ?? []).includes(name) || types(schema.properties?.[name]).includes('null');

const shape = (field) => JSON.stringify({ type: types(field).filter((t) => t !== 'null').sort(), format: field?.format ?? null, items: field?.items ?? null });

function hasSuccessor(after, name) {
  const base = name.match(VERSIONED)?.[1] ?? name;
  const version = Number(name.match(VERSIONED)?.[2] ?? 1);
  return Object.keys(after).some((other) => other.match(VERSIONED)?.[1] === base && Number(other.match(VERSIONED)[2]) > version);
}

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
        const free = mayBeMissingOrNull(now, field);
        changes.push({ message: name, field, change: free ? 'new optional field' : 'new required field', breaking: !free });
      } else if (shape(oldField) !== shape(newField)) changes.push({ message: name, field, change: 'type changed', breaking: true });
      else if (mayBeMissingOrNull(old, field) && !mayBeMissingOrNull(now, field)) changes.push({ message: name, field, change: 'optional became required', breaking: true });
      else if (!mayBeMissingOrNull(old, field) && mayBeMissingOrNull(now, field)) changes.push({ message: name, field, change: 'required became optional', breaking: true });
    }
  }
  return changes;
}

export const describeChange = ({ message, field, change, breaking }) =>
  `${breaking ? 'BREAKING' : 'compatible'}: ${message}${field ? `.${field}` : ''}: ${change}${breaking ? ` (publish it as ${message.replace(VERSIONED, '$1')}V${Number(message.match(VERSIONED)?.[2] ?? 1) + 1} instead)` : ''}`;
