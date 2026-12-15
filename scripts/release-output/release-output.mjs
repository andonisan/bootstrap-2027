import { existsSync, readdirSync, statSync } from 'node:fs';
import { join, relative } from 'node:path';

const RELEASE = ['bin/Release', 'obj/Release', 'obj/openapi'];

function projects(root) {
  return readdirSync(join(root, 'src'), { recursive: true, withFileTypes: true })
    .filter((entry) => entry.isFile() && entry.name.endsWith('.csproj'))
    .map((entry) => entry.parentPath);
}

export function releaseOutput(root) {
  const files = new Map();
  for (const directory of projects(root).flatMap((project) => RELEASE.map((path) => join(project, path)))) {
    if (!existsSync(directory)) continue;
    for (const entry of readdirSync(directory, { recursive: true, withFileTypes: true })) {
      if (!entry.isFile()) continue;
      const file = join(entry.parentPath, entry.name);
      files.set(relative(root, file), statSync(file).mtimeMs);
    }
  }
  return files;
}

export function rewritten(before, after) {
  return [...new Set([...before.keys(), ...after.keys()])].filter((file) => before.get(file) !== after.get(file)).sort();
}

export async function keepsReleaseOutput(root, step, report = console.error) {
  const before = releaseOutput(root);
  const passed = await step();
  const files = rewritten(before, releaseOutput(root));
  if (!files.length) return passed;
  report(`the Release output of src/ changed while this step ran, and other steps read it (${files.length} files): ${files.slice(0, 5).join(', ')}`);
  report('the AppHost of a test calls builder.UseBuiltOutput() (src/Bootstrap.AppHost/BuiltOutput.cs), so Aspire builds nothing');
  return false;
}
