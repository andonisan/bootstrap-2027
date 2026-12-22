import { spawnSync } from 'node:child_process';

const git = (root, ...args) => {
  const r = spawnSync('git', args, { cwd: root, encoding: 'utf8', maxBuffer: 64 << 20 });
  return r.status === 0 ? r.stdout : null;
};

export function changeBase(root, env = process.env) {
  if (env.BASE_REF) return env.BASE_REF;
  if (git(root, 'rev-parse', '--verify', '-q', 'origin/main') === null) return 'HEAD';
  return git(root, 'merge-base', 'HEAD', 'origin/main')?.trim() || 'HEAD';
}

export function committedVersions(root, file, env = process.env) {
  const head = git(root, 'rev-parse', 'HEAD')?.trim();
  const base = changeBase(root, env);
  const baseSha = git(root, 'rev-parse', '--verify', '-q', `${base}^{commit}`)?.trim();
  const refs = [{ rev: 'HEAD', where: 'HEAD' }];
  if (baseSha && baseSha !== head) refs.push({ rev: baseSha, where: `the base of the change (${baseSha.slice(0, 7)})` });
  return refs.flatMap(({ rev, where }) => {
    const text = git(root, 'show', `${rev}:${file}`);
    return text === null ? [] : [{ where, text }];
  });
}
