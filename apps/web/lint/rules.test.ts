import { spawnSync } from 'node:child_process';
import { copyFileSync, mkdirSync, mkdtempSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, join, resolve } from 'node:path';
import { afterAll, describe, expect, it } from 'vitest';

const web = resolve(import.meta.dirname, '..');
const project = mkdtempSync(join(tmpdir(), 'web-lint-'));
copyFileSync(join(web, 'biome.json'), join(project, 'biome.json'));

afterAll(() => rmSync(project, { recursive: true, force: true }));

function rulesBroken(path: string, source: string): string[] {
  const file = join(project, path);
  mkdirSync(dirname(file), { recursive: true });
  writeFileSync(file, source);
  const result = spawnSync(join(web, 'node_modules', '.bin', 'biome'), ['lint', '--reporter=json', path], {
    cwd: project,
    encoding: 'utf8',
  });
  rmSync(file);
  const report = JSON.parse(result.stdout) as { diagnostics: { category: string }[] };
  return report.diagnostics.map((diagnostic) => diagnostic.category.split('/').at(-1) ?? diagnostic.category);
}

describe('the web is a client of the API', () => {
  it.each([
    ['src/entities/list/api/listApi.ts', "export const load = () => fetch('/api/lists');"],
    ['src/pages/flags/ui/FlagsPage.tsx', "export const socket = () => new WebSocket('wss://elsewhere.example');"],
    ['src/features/add-item/model/stream.ts', "export const stream = () => new EventSource('/api/stream');"],
    ['src/shared/lib/request.ts', 'export const request = () => new XMLHttpRequest();'],
  ])('refuses a request made outside http() in %s', (path, source) => {
    expect(rulesBroken(path, source)).toEqual(['noRestrictedGlobals']);
  });

  it.each([
    ['src/shared/api/http.ts', 'export const send = (path: string) => fetch(path);'],
    [
      'src/entities/list/api/listApi.ts',
      "import { http } from '@/shared/api';\nexport const load = () => http('/api/lists');",
    ],
    ['src/entities/list/api/listApi.test.ts', 'export const stub = () => vi.mocked(fetch);'],
  ])('lets %s reach the network through http() or stub it in a test', (path, source) => {
    expect(rulesBroken(path, source)).toEqual([]);
  });

  it('refuses a Node module in the code that runs in the browser', () => {
    expect(
      rulesBroken(
        'src/shared/lib/files.ts',
        "import { readFileSync } from 'node:fs';\nexport const read = () => readFileSync('x');",
      ),
    ).toEqual(['noNodejsModules']);
  });

  it.each(['e2e/files.ts', 'vite.config.ts'])('lets %s, which runs in Node, import a Node module', (path) => {
    expect(rulesBroken(path, "import { join } from 'node:path';\nexport const where = join('a', 'b');")).toEqual([]);
  });
});

describe('the tokens stay on the server', () => {
  it('refuses a script that writes a cookie', () => {
    const source = 'export const keep = (token: string) => {\n  document.cookie = token;\n};';
    expect(rulesBroken('src/shared/api/session.ts', source)).toEqual(['noDocumentCookie']);
  });

  it('lets an end-to-end test set a cookie of its own', () => {
    expect(rulesBroken('e2e/session.spec.ts', "export const set = () => {\n  document.cookie = 'a=b';\n};")).toEqual(
      [],
    );
  });
});

describe('a value typed any is read only after it gets a type', () => {
  it.each([
    ['src/shared/lib/draft.ts', 'export const title = (stored: string) => JSON.parse(stored).title;'],
    ['src/shared/lib/pick.ts', "export const pick = (key: string) => JSON.parse('{}')[key];"],
  ])('refuses reading a member of an any in %s', (path, source) => {
    expect(rulesBroken(path, source)).toEqual(['noUnsafeMemberAccess']);
  });

  it('lets the code read a member once the value has a type', () => {
    const source = 'export const title = (stored: string) => (JSON.parse(stored) as { title: string }).title;';
    expect(rulesBroken('src/shared/lib/draft.ts', source)).toEqual([]);
  });
});
