// The CONTEXT.md of a module: what an agent or a person reads before working in src/Modules/<Name>/. YAML frontmatter
// for tools, in the subset check-decisions.mjs reads (one `key: value` per line, a value a scalar or a one-line list),
// and a short body for readers. Pure functions from the model, the tracked files and the OpenAPI document to the text:
// no dates and no line numbers, so the file changes only when the module does.
import { posix } from 'node:path';

export const GENERATED_BY = 'scripts/model.mjs';
const PLAIN = /^[A-Za-z0-9][A-Za-z0-9._/-]*$/;

const unique = (items) => [...new Set(items)];
const sorted = (items) => unique(items).sort();
const code = (text) => `\`${text}\``;
const sentence = (text) => (/[.!?]$/.test(text) ? text : `${text}.`);
const list = (items) => (items.length > 1 ? `${items.slice(0, -1).join(', ')} and ${items.at(-1)}` : items.join(''));

/** Where a module's CONTEXT.md goes: the folder that holds its projects, src/Modules/<Name>/. */
export const contextPath = (module) => `${posix.dirname(module.project)}/CONTEXT.md`;

/** The folders with a tracked file among the candidates, each ending in a slash. */
const tracked = (folders, files) => sorted(folders.map((folder) => `${folder}/`).filter((folder) => files.some((file) => file.startsWith(folder))));

/** The module's source folders: its project and the Contracts project next to it. */
function sourcesOf(module, files) {
  const contracts = module.contracts ? [`${posix.dirname(module.project)}/${module.contracts}`] : [];
  return sorted([`${module.project}/`, ...tracked(contracts, files)]);
}

/** The module's test folders: a test project named after its project, and a folder with its name inside another test project. */
function testsOf(module, files) {
  const project = posix.basename(module.project);
  const parts = files.filter((file) => file.startsWith('tests/')).map((file) => file.split('/'));
  const projects = parts.filter((p) => p.length > 2 && p[1].startsWith(`${project}.`)).map((p) => `tests/${p[1]}`);
  const folders = parts.filter((p) => p.length > 3 && p[2] === module.name).map((p) => `tests/${p[1]}/${p[2]}`);
  return tracked([...projects, ...folders], files);
}

/** The operationId of an endpoint in an OpenAPI document, whose paths drop the route constraints (`{id:guid}` is `{id}`). */
function operationId(endpoint, openApi) {
  const path = endpoint.route.replace(/\{([^}:]+):[^}]+\}/g, '{$1}');
  return openApi?.paths?.[path]?.[endpoint.method.toLowerCase()]?.operationId;
}

const endpointsOf = (model, module) => model.endpoints.filter((e) => e.module === module.name)
  .toSorted((a, b) => (a.route === b.route ? (a.method < b.method ? -1 : 1) : a.route < b.route ? -1 : 1));

/**
 * The frontmatter of a module's CONTEXT.md, in its key order. Every list is sorted, and an entry with more than one
 * part is words separated by spaces, the name first: `GET /api/lists GetLists`, `TodoItemAssigned NotifyAssignee`,
 * `Todos AntiCorruptionLayer`. `files` are the repository's tracked files, and `openApi` the parsed OpenAPI document.
 */
export function moduleContext(model, module, { files = [], openApi } = {}) {
  const events = model.integrationEvents.filter((e) => e.owner === module.name);
  const handlers = model.handlers.filter((h) => h.module === module.name);
  return {
    module: module.name,
    ...(module.summary ? { summary: module.summary } : {}),
    paths: sourcesOf(module, files),
    tests: testsOf(module, files),
    ...(module.schema ? { schema: module.schema } : {}),
    tables: sorted(module.tables ?? []),
    publishes: sorted(events.map((e) => e.name)),
    subscribes: sorted(handlers.map((h) => `${h.event} ${h.name}`)),
    'domain-events': sorted(model.domainEvents.filter((d) => d.module === module.name).map((d) => d.name)),
    endpoints: endpointsOf(model, module).map((e) => [e.method, e.route, operationId(e, openApi)].filter(Boolean).join(' ')),
    'depends-on': sorted(model.relationships.filter((r) => r.downstream === module.name).map((r) => `${r.upstream} ${r.pattern}`)),
    'used-by': sorted(model.relationships.filter((r) => r.upstream === module.name).map((r) => `${r.downstream} ${r.pattern}`)),
    decisions: sorted([module, ...events, ...handlers].flatMap((x) => x.decisions ?? [])),
    'generated-by': GENERATED_BY,
  };
}

const scalar = (value) => (PLAIN.test(value) && value !== 'null' ? value : JSON.stringify(value));

/** A frontmatter block that parseFrontmatter of check-decisions.mjs reads back into the same object. */
export const frontmatter = (data) => ['---', ...Object.entries(data).map(([key, value]) =>
  `${key}: ${Array.isArray(value) ? `[${value.map(scalar).join(', ')}]` : scalar(value)}`), '---'].join('\n');

function publishes(model, module) {
  const events = model.integrationEvents.filter((e) => e.owner === module.name).toSorted((a, b) => (a.name < b.name ? -1 : 1));
  if (!events.length) return ["It doesn't publish integration events."];
  const lines = [`Other modules see only these events${module.outbox ? `, written to the outbox table ${code(module.outbox)}` : ''}.`, ''];
  for (const event of events) {
    const from = event.mappedFrom.length ? `, mapped from ${list(event.mappedFrom.map(code))}` : '';
    const sent = sorted(model.endpoints.filter((e) => e.module === module.name && e.integrationEvents.includes(event.name)).map((e) => code(`${e.method} ${e.route}`)));
    const handled = sorted(model.handlers.filter((h) => h.event === event.name).map((h) => `${code(h.name)} in ${h.module}`));
    lines.push(`- ${code(event.name)}${from}. ${event.summary ? `${sentence(event.summary)} ` : ''}${sent.length ? `Sent by ${list(sent)}.` : "It isn't sent by an endpoint."} ${handled.length ? `Handled by ${list(handled)}.` : "It isn't handled by a module."}`);
  }
  return lines;
}

function listens(model, module) {
  const handlers = model.handlers.filter((h) => h.module === module.name).toSorted((a, b) => (`${a.event} ${a.name}` < `${b.event} ${b.name}` ? -1 : 1));
  if (!handlers.length) return ["It doesn't handle integration events."];
  const lines = [];
  for (const handler of handlers) {
    const owner = model.integrationEvents.find((e) => e.name === handler.event)?.owner;
    const effects = sorted(handler.effects.map((x) => `${x.kind} ${code(x.target)}`));
    lines.push(`- ${code(handler.event)}${owner ? ` from ${owner}` : ''}, handled by ${code(handler.name)}: ${effects.length ? list(effects) : 'nothing the model knows of'}.`);
  }
  const summaries = unique(handlers.filter((h) => h.summary).map((h) => `${code(h.name)}: ${sentence(h.summary)}`)).sort();
  return [...lines, ...summaries.flatMap((summary) => ['', summary])];
}

function neighbours(model, module) {
  const lines = model.relationships.flatMap((r) => [
    ...(r.downstream === module.name ? [`- Depends on ${r.upstream}: it reads ${list(r.events.map(code))} from ${code(r.publishedLanguage)} (${r.pattern}).`] : []),
    ...(r.upstream === module.name ? [`- Used by ${r.downstream}: it reads ${list(r.events.map(code))} from ${code(r.publishedLanguage)} (${r.pattern}).`] : []),
  ]).sort();
  return lines.length ? [...lines, '', 'A change to one of these events changes both modules.'] : ["The context map doesn't declare a relationship for it."];
}

/** The text of a module's CONTEXT.md: the frontmatter of `moduleContext` and a body written from the same facts. */
export function contextMarkdown(model, module, extras = {}) {
  const data = moduleContext(model, module, extras);
  const sending = endpointsOf(model, module).filter((e) => e.integrationEvents.length);
  const up = posix.relative(posix.dirname(contextPath(module)), '.');
  const decisions = data.decisions.map((id) => model.decisions.find((d) => d.id === id)).filter(Boolean);
  const body = [
    `# ${module.name}`, '',
    `Generated by ${code(GENERATED_BY)} from the code and the decisions. Do not edit it by hand: run ${code(`node ${GENERATED_BY}`)}.`, '',
    ...(module.summary ? [sentence(module.summary), ''] : []),
    '## Endpoints and data', '',
    data.endpoints.length
      ? `It maps ${data.endpoints.length} ${data.endpoints.length === 1 ? 'endpoint' : 'endpoints'}, listed in ${code('endpoints')} above. ${sending.length ? 'These send an event:' : 'None of them sends an event.'}`
      : "It doesn't map endpoints.",
    ...(sending.length ? ['', ...sending.map((e) => `- ${code(`${e.method} ${e.route}`)} sends ${list(e.integrationEvents.map(code))}.`)] : []), '',
    module.schema ? `It keeps its data in the ${code(module.schema)} schema: ${list(data.tables.map(code)) || 'without tables'}.` : "It doesn't have a schema of its own.", '',
    '## Published events', '', ...publishes(model, module), '',
    '## Handled events', '', ...listens(model, module), '',
    '## Neighbours', '', ...neighbours(model, module), '',
    '## Decisions', '',
    ...(decisions.length ? decisions.map((d) => `- [${d.title}](${up}/${d.file}) (${code(d.id)})`) : ["The decisions don't mention this module."]), '',
    '## Code and tests', '',
    ...data.paths.map((path) => `- Code: ${code(path)}`),
    ...(data.tests.length ? data.tests.map((path) => `- Tests: ${code(path)}`) : ['- Tests: none under `tests/` with its name.']),
  ];
  return `${frontmatter(data)}\n\n${body.join('\n')}\n`;
}
