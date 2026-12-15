import assert from 'node:assert/strict';
import { mkdirSync, mkdtempSync, rmSync, utimesSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { test } from 'node:test';
import { keepsReleaseOutput } from './release-output.mjs';

const DLL = 'src/Api/bin/Release/net11.0/Api.dll';
const OPENAPI = 'src/Api/obj/openapi/Api.json';

function repository(t) {
  const root = mkdtempSync(join(tmpdir(), 'release-output-'));
  t.after(() => rmSync(root, { recursive: true, force: true }));
  for (const file of ['src/Api/Api.csproj', DLL, OPENAPI]) write(root, file);
  return root;
}

function write(root, file) {
  mkdirSync(join(root, file, '..'), { recursive: true });
  writeFileSync(join(root, file), '');
}

async function check(root, step) {
  const lines = [];
  const passed = await keepsReleaseOutput(root, step, (line) => lines.push(line));
  return { passed, text: lines.join('\n') };
}

test('a step that writes no Release output keeps its own verdict', async (t) => {
  const root = repository(t);
  assert.deepEqual(await check(root, async () => true), { passed: true, text: '' });
  assert.deepEqual(await check(root, async () => false), { passed: false, text: '' });
});

test('a step that rewrites an assembly fails and names it', async (t) => {
  const root = repository(t);
  const result = await check(root, async () => { utimesSync(join(root, DLL), 1, 1); return true; });
  assert.equal(result.passed, false);
  assert.match(result.text, /src\/Api\/bin\/Release\/net11\.0\/Api\.dll/);
});

test('a step that removes the OpenAPI document fails', async (t) => {
  const root = repository(t);
  const result = await check(root, async () => { rmSync(join(root, OPENAPI)); return true; });
  assert.equal(result.passed, false);
  assert.match(result.text, /obj\/openapi\/Api\.json/);
});

test('another configuration is not the Release output', async (t) => {
  const root = repository(t);
  const result = await check(root, async () => { write(root, 'src/Api/bin/Mutation/net11.0/Api.dll'); return true; });
  assert.equal(result.passed, true);
});
