#!/usr/bin/env node
// One model of the code, and every view generated from it: tools/Bootstrap.Model extracts the code facts, this script
// adds the decisions and writes docs/model/ (model.json, events.mmd, context-map.mmd), docs/architecture/model.c4,
// docs/catalog/ and docs/contracts/ (the OpenAPI document the Release build of the API wrote, and the AsyncAPI document
// of the integration events), and GLOSSARY-MAP.md, the map of the GLOSSARY.md written by hand next to each module. --views:
// only the views, from the committed model and OpenAPI document. --check: generate into a temporary folder, validate with likec4, the EventCatalog linter and the JSON Schemas of OpenAPI and AsyncAPI,
// and fail on any difference, or on an integration event changed in a way its consumers can't read (scripts/model/compat.mjs) against the
// base commit (BASE_REF, else the merge base with origin/main, else HEAD). --no-build: run the extractor, and read the OpenAPI document, as api-build left them.
import { spawnSync } from 'node:child_process';
import { existsSync, mkdirSync, mkdtempSync, readdirSync, readFileSync, rmSync, statSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, join, relative } from 'node:path';
import { fileURLToPath } from 'node:url';
import { readDecisions, trackedFiles } from './check-decisions.mjs';
import { writeCatalog } from './model/catalog.mjs';
import { describeChange, eventChanges } from './model/compat.mjs';
import { ASYNCAPI, BUILT_OPENAPI, OPENAPI, asyncApi, asyncApiProblems, asyncApiText, openApiProblems, openApiText } from './model/contracts.mjs';
import { GLOSSARY_MAP, glossaryMap, glossaryPath } from './model/glossary.mjs';
import { contextMapMermaid, eventsMermaid, likeC4, withDecisions } from './model/views.mjs';

const ROOT = fileURLToPath(new URL('..', import.meta.url));
const MODEL = 'docs/model/model.json';
const OUTPUTS = [MODEL, 'docs/model/events.mmd', 'docs/model/context-map.mmd', 'docs/architecture/model.c4', 'docs/catalog', 'docs/contracts', GLOSSARY_MAP];
const argv = process.argv.slice(2);

function extract(out) {
  const args = ['run', '--project', join(ROOT, 'tools/Bootstrap.Model'), '-c', 'Release', ...(argv.includes('--no-build') ? ['--no-build'] : []),
    '--', '--root', ROOT, '--out', out];
  const r = spawnSync('dotnet', args, { cwd: ROOT, stdio: ['ignore', 'inherit', 'inherit'] });
  if (r.status !== 0) throw new Error(`the extractor failed (dotnet ${args.join(' ')})`);
  return JSON.parse(readFileSync(out, 'utf8'));
}

/** The OpenAPI document of the last Release build of the API, as the committed file holds it. */
function builtOpenApi() {
  const file = join(ROOT, BUILT_OPENAPI);
  if (!existsSync(file)) throw new Error(`${BUILT_OPENAPI} is missing: build the API in Release (dotnet build -c Release)`);
  return openApiText(readFileSync(file, 'utf8'));
}

/** The GLOSSARY.md of each module, written by hand, by module name. A module without one is left out, and the map fails on it. */
const glossaries = (model) => Object.fromEntries(model.modules.map((m) => [m.name, join(ROOT, glossaryPath(m))])
  .filter(([, file]) => existsSync(file)).map(([name, file]) => [name, readFileSync(file, 'utf8')]));

/** Writes every output of a model, and the OpenAPI document given, under a root folder. */
async function generate(model, root, openApi) {
  const write = (path, text) => {
    mkdirSync(dirname(join(root, path)), { recursive: true });
    writeFileSync(join(root, path), text);
  };
  write(MODEL, `${JSON.stringify(model, null, 2)}\n`);
  write('docs/model/events.mmd', eventsMermaid(model));
  write('docs/model/context-map.mmd', contextMapMermaid(model));
  write('docs/architecture/model.c4', likeC4(model));
  write(OPENAPI, openApi);
  write(ASYNCAPI, asyncApiText(model));
  write(GLOSSARY_MAP, glossaryMap(model, glossaries(model)));
  rmSync(join(root, 'docs/catalog'), { recursive: true, force: true });
  await writeCatalog(model, join(root, 'docs/catalog'), { openApi, asyncApi: asyncApiText(model) });
}

function filesUnder(root, path) {
  const full = join(root, path);
  if (!existsSync(full)) return [];
  if (!statSync(full).isDirectory()) return [path];
  return readdirSync(full, { recursive: true }).map((name) => join(path, String(name))).filter((file) => statSync(join(root, file)).isFile());
}

function differences(generated) {
  const found = [];
  for (const output of OUTPUTS) {
    const ours = new Set(filesUnder(generated, output));
    const theirs = new Set(filesUnder(ROOT, output));
    for (const file of [...new Set([...ours, ...theirs])].sort()) {
      if (!theirs.has(file)) found.push(`${file} is missing`);
      else if (!ours.has(file)) found.push(`${file} is not generated from the code: delete it`);
      else if (readFileSync(join(generated, file), 'utf8') !== readFileSync(join(ROOT, file), 'utf8')) found.push(`${file} differs from what the code gives`);
    }
  }
  return found;
}

async function validate(root) {
  const bin = (name) => join(ROOT, 'node_modules/.bin', name);
  const checks = [
    [bin('likec4'), ['validate', '--max-warnings', '0', join(root, 'docs/architecture')]],
    [bin('eventcatalog-linter'), ['--fail-on-warning', join(root, 'docs/catalog')]],
  ];
  const tools = checks.every(([cmd, args]) => spawnSync(cmd, args, { cwd: ROOT, stdio: 'inherit', env: { ...process.env, CI: 'true' } }).status === 0);
  const read = (path) => JSON.parse(readFileSync(join(root, path), 'utf8'));
  const contracts = [
    ...(await openApiProblems(read(OPENAPI))).map((problem) => `${OPENAPI}: ${problem}`),
    ...asyncApiProblems(read(ASYNCAPI)).map((problem) => `${ASYNCAPI}: ${problem}`),
  ];
  for (const problem of contracts) console.error(`FAIL ${problem}`);
  return tools && !contracts.length;
}

/** The AsyncAPI document of the base commit, or null when that commit has none. */
function baseAsyncApi() {
  const git = (...args) => spawnSync('git', args, { cwd: ROOT, encoding: 'utf8' });
  const base = process.env.BASE_REF
    ?? (git('rev-parse', '--verify', '-q', 'origin/main').status === 0 ? git('merge-base', 'HEAD', 'origin/main').stdout.trim() : 'HEAD');
  const shown = git('show', `${base}:${ASYNCAPI}`);
  return shown.status === 0 ? JSON.parse(shown.stdout) : null;
}

/** Prints how the integration events changed against the base commit; false when a change breaks a consumer. */
function eventsCompatible(asyncApiDocument) {
  const changes = eventChanges(baseAsyncApi(), asyncApiDocument);
  for (const change of changes) (change.breaking ? console.error : console.log)(describeChange(change));
  return !changes.some((change) => change.breaking);
}

async function main() {
  const decisions = readDecisions(ROOT);
  const files = trackedFiles(ROOT);
  if (argv.includes('--views')) {
    await generate(JSON.parse(readFileSync(join(ROOT, MODEL), 'utf8')), ROOT, readFileSync(join(ROOT, OPENAPI), 'utf8'));
    console.log(`wrote the views of ${MODEL}`);
    return 0;
  }
  const temp = mkdtempSync(join(tmpdir(), 'bootstrap-model-'));
  try {
    const model = withDecisions(extract(join(temp, 'facts.json')), decisions, files);
    if (!argv.includes('--check')) {
      await generate(model, ROOT, builtOpenApi());
      console.log(`wrote ${OUTPUTS.join(', ')}`);
      eventsCompatible(asyncApi(model));
      return 0;
    }
    const generated = join(temp, 'out');
    await generate(model, generated, builtOpenApi());
    const valid = await validate(generated);
    const compatible = eventsCompatible(asyncApi(model));
    const found = differences(generated);
    for (const problem of found) console.error(`FAIL ${problem}: run node scripts/model.mjs`);
    if (valid && !found.length) console.log(`the model and its views match the code (${relative(ROOT, join(ROOT, MODEL))})`);
    return valid && compatible && !found.length ? 0 : 1;
  } finally {
    rmSync(temp, { recursive: true, force: true });
  }
}

try {
  process.exitCode = await main();
} catch (error) {
  console.error(`model: ${error.message}`);
  process.exitCode = 2;
}
