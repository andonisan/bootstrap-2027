#!/usr/bin/env node
// Short answers about the code for agents and people, read from docs/model/model.json (node scripts/model.mjs writes
// it from the code). Every answer points at file:line.
//
//   node scripts/ask.mjs flow <event | route fragment>   what raises an event and what handles it, down to the mail
//   node scripts/ask.mjs who-handles <event>             the handlers of an event and where they are registered
//   node scripts/ask.mjs events <module>                 what a module publishes, raises and handles
//   node scripts/ask.mjs decisions <path>                the decisions that govern a path (check-decisions.mjs --for)
//   --model <file>                                       another model.json (the tests use a fixture)
//
// Exit 1 when nothing in the model matches.
import { spawnSync } from 'node:child_process';
import { readFileSync } from 'node:fs';
import { resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

const ROOT = fileURLToPath(new URL('..', import.meta.url));
const same = (a, b) => a.toLowerCase() === b.toLowerCase();
const has = (text, fragment) => text.toLowerCase().includes(fragment.toLowerCase());

/** The integration event a name stands for: the event itself, or a domain event that maps to it. */
function eventNamed(model, name) {
  return model.integrationEvents.find((e) => same(e.name, name))
    ?? model.integrationEvents.find((e) => e.mappedFrom.some((d) => same(d, name)));
}

function handlerLines(model, event) {
  const handlers = model.handlers.filter((h) => h.event === event.name);
  if (!handlers.length) return ['  nobody handles it'];
  return handlers.flatMap((h) => [
    `  ${h.name} (${h.module})  ${h.at}  registered ${h.registeredAt.join(', ') || 'nowhere'}`,
    ...h.effects.map((x) => `    ${x.kind} ${x.target}  ${x.at}  via ${x.path.join(' > ')}`),
  ]);
}

function raiserLines(model, event) {
  const owner = model.modules.find((m) => m.name === event.owner);
  return model.endpoints.filter((e) => e.integrationEvents.includes(event.name)).flatMap((e) => {
    const domainEvents = model.domainEvents.filter((d) => d.mapsTo?.name === event.name && e.domainEvents.includes(d.name));
    return [
      `  ${e.method} ${e.route}  ${e.at}`,
      ...domainEvents.flatMap((d) => [
        ...d.raisedBy.filter((r) => e.domainMethods.some((m) => m.name === r.name)).map((r) => `    -> ${r.name}  ${r.at}`),
        `    -> domain event ${d.name}  ${d.at}`,
        `    -> mapped to ${event.name}  ${d.mapsTo.at}`,
      ]),
      `    -> outbox ${owner?.outbox ?? '(none)'}`,
    ];
  });
}

function eventFlow(model, event) {
  return [
    `${event.name}: integration event of ${event.owner}  ${event.at}`,
    ...(event.summary ? [`  ${event.summary}`] : []),
    'raised by',
    ...(raiserLines(model, event).length ? raiserLines(model, event) : ['  no endpoint']),
    'handled by',
    ...handlerLines(model, event),
  ];
}

export function flow(model, query) {
  const event = eventNamed(model, query);
  if (event) return eventFlow(model, event);
  const endpoints = model.endpoints.filter((e) => has(`${e.method} ${e.route}`, query));
  return endpoints.flatMap((e) => [
    `${e.method} ${e.route}  ${e.at}  (${e.module}, ${e.handler})`,
    ...e.domainMethods.map((m) => `  calls ${m.name}  ${m.at}`),
    ...(e.writes.length ? [`  writes ${e.writes.join(', ')}`] : []),
    ...(e.integrationEvents.length ? e.integrationEvents.flatMap((name) => [`  sends ${name}`, ...handlerLines(model, eventNamed(model, name)).map((l) => `  ${l}`)]) : ['  sends no event']),
  ]);
}

export function whoHandles(model, query) {
  const event = eventNamed(model, query);
  return event ? [`${event.name}  ${event.at}`, ...handlerLines(model, event)] : [];
}

export function events(model, query) {
  const module = model.modules.find((m) => same(m.name, query));
  if (!module) return [];
  const published = model.integrationEvents.filter((e) => e.owner === module.name);
  const raised = model.domainEvents.filter((d) => d.module === module.name);
  const handled = model.handlers.filter((h) => h.module === module.name);
  return [
    `${module.name}  ${module.at}`,
    'publishes', ...(published.length ? published.map((e) => `  ${e.name}  ${e.at}`) : ['  nothing']),
    'raises', ...(raised.length ? raised.map((d) => `  ${d.name}  ${d.at}${d.mapsTo ? `  -> ${d.mapsTo.name}` : ''}`) : ['  nothing']),
    'handles', ...(handled.length ? handled.map((h) => `  ${h.event} with ${h.name}  ${h.at}`) : ['  nothing']),
  ];
}

function decisions(path) {
  const r = spawnSync(process.execPath, [fileURLToPath(new URL('check-decisions.mjs', import.meta.url)), '--for', path], { encoding: 'utf8' });
  return r.status === 0 ? r.stdout.trim().split('\n').filter(Boolean).map((line) => {
    const [id, status, title, file] = line.split('\t');
    return `${id} (${status})  ${title}  ${file}`;
  }) : [];
}

const COMMANDS = { flow, 'who-handles': whoHandles, events };

function main(argv) {
  const at = argv.indexOf('--model');
  const modelFile = at >= 0 ? resolve(argv[at + 1]) : `${ROOT}docs/model/model.json`;
  const [command, ...rest] = argv.filter((_, i) => at < 0 || (i !== at && i !== at + 1));
  const query = rest.join(' ');
  if (!query || !(command in COMMANDS || command === 'decisions')) {
    console.error('usage: node scripts/ask.mjs flow|who-handles|events|decisions <query> [--model <file>]');
    return 2;
  }
  const lines = command === 'decisions' ? decisions(query) : COMMANDS[command](JSON.parse(readFileSync(modelFile, 'utf8')), query);
  if (!lines.length) {
    console.error(`Nothing in the model matches "${query}".`);
    return 1;
  }
  console.log(lines.join('\n'));
  return 0;
}

if (process.argv[1] && resolve(process.argv[1]) === fileURLToPath(import.meta.url)) process.exitCode = main(process.argv.slice(2));
