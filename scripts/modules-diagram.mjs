#!/usr/bin/env node
import { existsSync, readdirSync, readFileSync, writeFileSync } from 'node:fs';
import { basename, dirname, join, relative, resolve } from 'node:path';

const HELP = `Writes docs/modules.mmd, a Mermaid diagram generated from the code: the projects under src/ grouped
by module, their project references, and the resources the AppHost declares.

  node scripts/modules-diagram.mjs            rewrite it
  node scripts/modules-diagram.mjs --check    fail if it differs from what the code says`;
if (process.argv.includes('--help')) {
  console.log(HELP);
  process.exit(0);
}

const ROOT = join(import.meta.dirname, '..');
const DIAGRAM = join(ROOT, 'docs/modules.mmd');

const id = (text) => text.replace(/[^A-Za-z0-9]/g, '_');

function projects(dir, found = []) {
  for (const entry of readdirSync(dir, { withFileTypes: true })) {
    const path = join(dir, entry.name);
    if (entry.isDirectory() && !['bin', 'obj'].includes(entry.name)) projects(path, found);
    else if (entry.name.endsWith('.csproj')) found.push(path);
  }
  return found;
}

function projectGraph() {
  const all = projects(join(ROOT, 'src')).sort();
  const lines = [];
  const groups = new Map();
  for (const path of all) {
    const name = basename(path, '.csproj');
    const module = relative(ROOT, path).match(/^src\/Modules\/([^/]+)\//)?.[1];
    const group = module ? `Module ${module}` : 'Host and shared';
    groups.set(group, [...(groups.get(group) ?? []), name]);
  }
  for (const [group, names] of groups) {
    lines.push(`  subgraph ${id(group)}["${group}"]`);
    for (const name of names) lines.push(`    ${id(name)}["${name}"]`);
    lines.push('  end');
  }
  for (const path of all) {
    const xml = readFileSync(path, 'utf8');
    for (const m of xml.matchAll(/<ProjectReference\s+Include="([^"]+)"/g)) {
      const target = basename(resolve(dirname(path), m[1].replaceAll('\\', '/')), '.csproj');
      lines.push(`  ${id(basename(path, '.csproj'))} --> ${id(target)}`);
    }
  }
  return lines;
}

function appHostGraph() {
  const file = join(ROOT, 'src/Bootstrap.AppHost/AppHost.cs');
  if (!existsSync(file)) return [];
  const code = readFileSync(file, 'utf8');
  const lines = ['  subgraph AppHost_resources["AppHost resources"]'];
  const variables = new Map();
  const edges = [];
  for (const statement of code.split(/;\s*\n/)) {
    const variable = statement.match(/var\s+(\w+)\s*=/)?.[1];
    const added = [...statement.matchAll(/\.Add(\w+?)(?:Project|App)?\("([^"]+)"/g)];
    let previous = null;
    for (const [, kind, name] of added) {
      const shape = /Postgres|Database/.test(kind) ? `[("${name}")]` : `["${name}"]`;
      lines.push(`    res_${id(name)}${shape}`);
      if (previous) edges.push(`  res_${id(previous)} --- res_${id(name)}`);
      previous = name;
    }
    if (variable && previous) variables.set(variable, previous);
    const from = added.at(-1)?.[2] ?? null;
    const uses = [
      ...[...statement.matchAll(/\.(WithReference|WaitFor)\((\w+)/g)].map(([, kind, target]) => [kind, target]),
      ...[...statement.matchAll(/(\w+)\.GetEndpoint\(/g)].map(([, target]) => ['endpoint', target]),
    ];
    for (const [kind, target] of uses) {
      const to = variables.get(target);
      if (from && to && from !== to) edges.push(`  res_${id(from)} -. ${kind} .-> res_${id(to)}`);
    }
  }
  lines.push('  end');
  const project = code.match(/AddDotnetProject\("([^"]+)",\s*"[^"]*\/([^/"]+)\.csproj"/);
  if (project) edges.push(`  res_${id(project[1])} -. runs .-> ${id(project[2])}`);
  return [...lines, ...[...new Set(edges)]];
}

const diagram = ['flowchart LR', ...projectGraph(), ...appHostGraph()].join('\n') + '\n';

if (process.argv.includes('--check')) {
  const stale = !existsSync(DIAGRAM) || readFileSync(DIAGRAM, 'utf8') !== diagram;
  if (stale) console.error('FAIL docs/modules.mmd is not the diagram the code gives: run node scripts/modules-diagram.mjs');
  else console.log('docs/modules.mmd matches the code');
  process.exit(stale ? 1 : 0);
}
writeFileSync(DIAGRAM, diagram);
console.log('wrote docs/modules.mmd');
