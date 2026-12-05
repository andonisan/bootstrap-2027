#!/usr/bin/env node
// One model of the code, and every view generated from it. tools/Bootstrap.Model reads the solution with Roslyn and
// writes the code facts; this script adds the decisions that govern each part and writes:
//
//   docs/model/model.json         the model: modules, endpoints, events, handlers, side effects, context map, decisions
//   docs/model/events.mmd         endpoint -> domain event -> integration event -> handler -> side effects (Mermaid)
//   docs/model/context-map.mmd    the bounded contexts and their relationships (Mermaid)
//   docs/architecture/model.c4    context, containers and modules (LikeC4)
//   docs/catalog/                 the EventCatalog files (@eventcatalog/sdk)
//
//   node scripts/model.mjs                 extract and write everything
//   node scripts/model.mjs --views         only the views, from the committed docs/model/model.json (no .NET)
//   node scripts/model.mjs --check         extract and generate into a temporary folder, validate the views
//                                          (likec4 validate, @eventcatalog/linter) and fail on any difference
//   --no-build                             run the extractor without building it (after the api-build step)
import { spawnSync } from 'node:child_process';
import { existsSync, mkdirSync, mkdtempSync, readdirSync, readFileSync, rmSync, statSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, join, relative } from 'node:path';
import { fileURLToPath } from 'node:url';
import { readDecisions, trackedFiles } from './check-decisions.mjs';
import { writeCatalog } from './model/catalog.mjs';
import { contextMapMermaid, eventsMermaid, likeC4, withDecisions } from './model/views.mjs';

const ROOT = fileURLToPath(new URL('..', import.meta.url));
const MODEL = 'docs/model/model.json';
const OUTPUTS = [MODEL, 'docs/model/events.mmd', 'docs/model/context-map.mmd', 'docs/architecture/model.c4', 'docs/catalog'];
const argv = process.argv.slice(2);

function extract(out) {
  const args = ['run', '--project', join(ROOT, 'tools/Bootstrap.Model'), '-c', 'Release', ...(argv.includes('--no-build') ? ['--no-build'] : []),
    '--', '--root', ROOT, '--out', out];
  const r = spawnSync('dotnet', args, { cwd: ROOT, stdio: ['ignore', 'inherit', 'inherit'] });
  if (r.status !== 0) throw new Error(`the extractor failed (dotnet ${args.join(' ')})`);
  return JSON.parse(readFileSync(out, 'utf8'));
}

/** Writes every output of a model under a root folder. */
async function generate(model, root) {
  const write = (path, text) => {
    mkdirSync(dirname(join(root, path)), { recursive: true });
    writeFileSync(join(root, path), text);
  };
  write(MODEL, `${JSON.stringify(model, null, 2)}\n`);
  write('docs/model/events.mmd', eventsMermaid(model));
  write('docs/model/context-map.mmd', contextMapMermaid(model));
  write('docs/architecture/model.c4', likeC4(model));
  rmSync(join(root, 'docs/catalog'), { recursive: true, force: true });
  await writeCatalog(model, join(root, 'docs/catalog'));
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

function validate(root) {
  const bin = (name) => join(ROOT, 'node_modules/.bin', name);
  const checks = [
    [bin('likec4'), ['validate', '--max-warnings', '0', join(root, 'docs/architecture')]],
    [bin('eventcatalog-linter'), ['--fail-on-warning', join(root, 'docs/catalog')]],
  ];
  return checks.every(([cmd, args]) => spawnSync(cmd, args, { cwd: ROOT, stdio: 'inherit', env: { ...process.env, CI: 'true' } }).status === 0);
}

async function main() {
  const decisions = readDecisions(ROOT);
  const files = trackedFiles(ROOT);
  if (argv.includes('--views')) {
    await generate(JSON.parse(readFileSync(join(ROOT, MODEL), 'utf8')), ROOT);
    console.log(`wrote the views of ${MODEL}`);
    return 0;
  }
  const temp = mkdtempSync(join(tmpdir(), 'bootstrap-model-'));
  try {
    const model = withDecisions(extract(join(temp, 'facts.json')), decisions, files);
    if (!argv.includes('--check')) {
      await generate(model, ROOT);
      console.log(`wrote ${OUTPUTS.join(', ')}`);
      return 0;
    }
    const generated = join(temp, 'out');
    await generate(model, generated);
    const valid = validate(generated);
    const found = differences(generated);
    for (const problem of found) console.error(`FAIL ${problem}: run node scripts/model.mjs`);
    if (valid && !found.length) console.log(`the model and its views match the code (${relative(ROOT, join(ROOT, MODEL))})`);
    return valid && !found.length ? 0 : 1;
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
