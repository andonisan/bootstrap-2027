# Integrating milestone 5: the issue loop

What the shared files need once the `hito-5` branch merges. This branch leaves `scripts/verify.mjs`, `CiPipeline.cs`, `AppHost.cs`, `AGENTS.md`, `ARCHITECTURE.md`, `README.md` and `quality.config.json` as they were. The decision is in `docs/decisions/2026-12-05-issue-loop-on-conductor.md`.

## Shared files this branch did change

- `mise.toml`: Conductor from 0.1.50 to 0.1.47 (0.1.50 was a day old), `actionlint`, `zizmor`, `shellcheck` and `yamllint` from `latest` to pinned versions (shellcheck 0.11.0, since 0.12.0 was two days old), and `pipx:check-jsonschema` 0.39.0 added.
- `.gitignore`: `.loop/`, where a run keeps the issue's files.
- `.vale.ini`: a section that turns `ai-tells.FormalRegister` off for the two files named `implement`, the name of a loop stage.

## Steps for `scripts/verify.mjs`

These entries go in `STEPS`. `CiPipeline.cs` picks them up from `--list` as it is. They use `spawnSync`, `quiet` and `has`, which the file already has. The helpers go above `STEPS`:

```js
// A script whose exit code says SKIP: lint-loop exits 3 when a linter is missing, check-change 2 when it cannot read the change.
const exitStep = (cmd, args, skipCode, why) => {
  const r = spawnSync(cmd, args, { cwd: ROOT, stdio: 'inherit' });
  return r.status === 0 ? PASS : r.status === skipCode ? [SKIP, why] : FAIL;
};
const changeBase = () => process.env.BASE_REF
  ?? (quiet('git', ['rev-parse', '--verify', '-q', 'origin/main'], { cwd: ROOT }) ? quiet('git', ['merge-base', 'HEAD', 'origin/main'], { cwd: ROOT })?.trim() : 'HEAD');
```

```js
  { id: 'loop-lint', name: 'loop: flow, skills, schemas and workflow files lint', run: () => exitStep('node', ['scripts/lint-loop.mjs'], 3, 'a loop linter is not on the PATH: run mise install') },
  {
    id: 'loop-test', name: 'loop: tests of the loop and change-check scripts',
    run: () => has('check-jsonschema') ? verdict(run('node', ['--test', 'scripts/**/*.test.mjs'])) : [SKIP, 'no check-jsonschema on the PATH: run mise install'],
  },
  {
    id: 'change-checks', name: 'change: no test lost or skipped against the base',
    run: () => exitStep('node', ['scripts/check-change.mjs', '--base', changeBase(), '--only', 'tests-lost-or-skipped'], 2, 'check-change could not read the change against its base'),
  },
```

| id | dependsOn | command |
| --- | --- | --- |
| `loop-lint` | none | `node scripts/lint-loop.mjs` |
| `loop-test` | none | `node --test 'scripts/**/*.test.mjs'` |
| `change-checks` | none | `node scripts/check-change.mjs --base <merge base with origin/main> --only tests-lost-or-skipped` |

`tests-touched` and `out-of-seam` need the paths a plan declares, which only the loop has, so `aspire do ci` runs only `tests-lost-or-skipped`. They add three steps to `aspire do ci`.

## AGENTS.md

Lines for the `Commands` block:

```bash
node scripts/loop/run.mjs <issue> [--dry-run]            # the issue loop for one issue, in its own worktree; nothing reaches the tracker
node scripts/loop/publish.mjs <issue> [--apply]          # what the loop proposes for the tracker; --apply writes it with your gh
node scripts/check-change.mjs --base <ref> [--seam <file>]   # tests touched, lost or skipped, and paths outside the declared ones
node scripts/lint-loop.mjs                               # yamllint, conductor validate, schemas, shellcheck, actionlint for the loop's files
```

A rule, after "A piece enters with its check":

```markdown
- **Agents propose, scripts write.** An agent in the issue loop writes files in `.loop/<n>/` and ends with a done record (`.agents/schemas/done.v1.json`). Only `scripts/loop/publish.mjs`, run by a person, writes to the tracker or pushes.
```

Rows for `Where things are`:

```markdown
| The agent skills (refine, propose, implement, review-diff, retro) and their rules | `.agents/README.md`, `.agents/skills/<name>/SKILL.md`; Claude Code's slash commands in `.claude/commands/` |
| The issue loop | `.conductor/workflows/issue-loop.yaml`, `scripts/loop/` |
| Change checks (tests touched, lost or skipped, outside the declared paths) | `scripts/check-change.mjs`, `scripts/change/` |
```

How other agents find the skills, for the top of `AGENTS.md` or the skills row: any agent reads `.agents/skills/<name>/SKILL.md`, in the open skill format, and follows `.agents/README.md`. Claude Code users type `/refine 42` and so on, and Conductor loads the folder through `runtime.skills`.

## ARCHITECTURE.md

A section after "The pipeline":

```markdown
## The issue loop

`.conductor/workflows/issue-loop.yaml` takes one issue through refine, propose, implement, verify, review-diff and retro. Each stage but verify is an agent that follows its skill in `.agents/skills/` and ends with a done record that `scripts/loop/done.mjs` checks against `.agents/schemas/done.v1.json`. After each agent, a script step (`scripts/loop/read-done.mjs`) validates the record and the flow routes on its outcome. Verify is a script, `scripts/loop/verify.mjs`: `aspire do ci` with `CI` set, then `scripts/check-change.mjs` against the base, with no credential in the environment. A rejected review goes back to implement twice at most.

`scripts/loop/run.mjs <issue>` runs it in three phases: `context.mjs` reads the issue with the person's `gh`; Conductor runs the agents without the tracker's credential, in the issue's worktree on `loop/<issue>`; `publish.mjs` prints what the done records propose and writes it only with `--apply`. Publishing refuses a branch that changes the loop, the CI pipeline or the thresholds.
```

Rows for the pipeline table:

```markdown
| `loop-lint` | The loop's own files: yamllint, `conductor validate`, the done schema and its examples (check-jsonschema), shellcheck, actionlint and zizmor, a slash command per skill |
| `loop-test` | `node --test` over the loop's scripts and the change checks, with fixture repositories |
| `change-checks` | No test lost by name, and no skip or `.only` added, against the merge base |
```
