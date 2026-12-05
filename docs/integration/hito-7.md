# Integrating milestone 7: CI, project health and public-ready

What the `hito-7` branch leaves for the shared files. The decisions are in [CI on GitHub Actions](../decisions/2026-12-05-ci-on-github-actions.md), [project health and DORA without deployment](../decisions/2026-12-05-health-and-dora-without-deployment.md) and [public-ready](../decisions/2026-12-05-public-ready.md).

## Already in the branch

- `.github/workflows/ci.yml`: one job that runs `aspire do ci` with `CI` set on every pull request and push to `main`, and uploads the reports health reads. The `loop-lint` step already lints it: `scripts/lint-loop.mjs` runs actionlint and zizmor over `.github/workflows/*.yml`. Nothing to change there.
- `scripts/health.mjs`, `scripts/health/` (parsers, ratchet, DORA, board, tests and fixtures) and `health-baseline.json`, with floors measured on 2026-12-05 from the reports of a full run at `78d9a57`.
- `scripts/check-public-ready.mjs`, `scripts/public-ready/` (the list of names and the tests).
- `LICENSE` (MIT) and a License section at the end of `README.md`.
- `.gitignore`: `docs/health/`, where health writes `health.json` and `index.html`.
- The tests run in the existing `loop-test` step (`node --test 'scripts/**/*.test.mjs'`).

## `scripts/verify.mjs`

### Timings for the CI signals

Each step appends its result and duration to `.verify/timings.jsonl`, which health reads (`ci.step.<id>`, report-only). Add `appendFileSync` to the `node:fs` import, and this helper above `STEPS`:

```js
// Each step appends its verdict and duration here; scripts/health.mjs reads the last line per step.
const TIMINGS = join(OUT, 'timings.jsonl');
function recordTiming(id, result, ms) {
  mkdirSync(OUT, { recursive: true });
  appendFileSync(TIMINGS, `${JSON.stringify({ id, result, ms, at: new Date().toISOString() })}\n`);
}
```

In the `--step` branch, time the step and record it:

```js
  const t0 = Date.now();
  const [result, note] = await runStep(step);
  recordTiming(step.id, result, Date.now() - t0);
  console.log(`${result}  ${step.name}${note ? `  (${note})` : ''}`);
```

In the loop that runs every step, after `results.set(step.id, { result, note, ms: Date.now() - t0 });`:

```js
  recordTiming(step.id, result, results.get(step.id).ms);
```

### The `health` and `public-ready` steps

They use `exitStep`, which the file already has. Health depends on every step whose report it reads:

```js
  {
    id: 'health', name: 'project health against health-baseline.json (scripts/health.mjs)',
    dependsOn: ['install', 'api-restore', 'web-test', 'api-coverage', 'complexity', 'duplication', 'mutation'],
    run: () => exitStep('node', ['scripts/health.mjs'], 3, 'a signal with a floor could not be measured; its reason is in the list above'),
  },
  {
    id: 'public-ready', name: 'public-ready: license, names and secrets in the whole git history',
    run: () => exitStep('node', ['scripts/check-public-ready.mjs'], 3, 'no gitleaks CLI and no container runtime to run its image'),
  },
```

| id | dependsOn | command |
| --- | --- | --- |
| `health` | `install`, `api-restore`, `web-test`, `api-coverage`, `complexity`, `duplication`, `mutation` | `node scripts/health.mjs` |
| `public-ready` | none | `node scripts/check-public-ready.mjs` |

Enable `public-ready` right away: it passes on the tree today. Health runs `npx aislop@0.24.0`. Keep that pin equal to `NPX.aislop` (the `AISLOP` constant in `scripts/health.mjs`).

The `loop-test` step's name can say what it now covers: `'tests of the loop, change-check, decisions, health and public-ready scripts'`.

### After the history is settled

Before the repository is made public, the owner decides about the authors and committers of the history (see the public-ready decision). Once that is done, the step becomes:

```js
    run: () => exitStep('node', ['scripts/check-public-ready.mjs', '--identities'], 3, 'no gitleaks CLI and no container runtime to run its image'),
```

`node scripts/check-public-ready.mjs --identities` fails today.

## The decisions, once the steps exist

In `docs/decisions/2026-12-05-health-and-dora-without-deployment.md`, replace the `enforced-by` and `unenforced-reason` lines with:

```yaml
enforced-by: [health, loop-test]
```

In `docs/decisions/2026-12-05-public-ready.md`:

```yaml
enforced-by: [public-ready, loop-test]
```

`node scripts/check-decisions.mjs` checks that both steps exist.

## `AGENTS.md`

Lines for the `Commands` block:

```bash
node scripts/health.mjs                 # the project's health against health-baseline.json; writes docs/health/index.html
node scripts/health.mjs --raise         # also move each floor to what was measured, when it is better (never looser)
node scripts/check-public-ready.mjs     # license, names that must not be public, and gitleaks over the whole history
```

A sentence after "Before calling a change done": `CI (.github/workflows/ci.yml) runs the same CI=1 aspire do ci on every pull request and push to main.`

Rows for `Where things are`:

```markdown
| CI | `.github/workflows/ci.yml`: one job that runs `aspire do ci` with `CI` set and uploads the reports health reads |
| The project's health, its floors and its board | `scripts/health.mjs`, `scripts/health/`, `health-baseline.json`; the board is `docs/health/index.html`, generated, and a CI artifact |
| What must hold before the repository is public | `scripts/check-public-ready.mjs`, the names in `scripts/public-ready/config.json`, `LICENSE` |
```

Change the "Coverage floors" row to say there are two: `quality.config.json` (fixed floors, checked by scripts/check-coverage.mjs) and `health-baseline.json` (the measured floors that only rise).

## `ARCHITECTURE.md`

Rows for the table in "The pipeline", after `semgrep`, `gitleaks`, `trivy`:

```markdown
| `health` | Every signal of `scripts/health.mjs` against its floor in `health-baseline.json`, which only tightens; writes `docs/health/health.json` and the board |
| `public-ready` | A license, a README line about it, none of the names of `scripts/public-ready/config.json` in the tree, its paths or the commit messages, and gitleaks over every commit of every ref |
```

A section after "The pipeline":

```markdown
## CI and project health

`.github/workflows/ci.yml` runs `aspire do ci` with `CI` set on every pull request and push to `main`, in one job on Ubuntu with the tools of `mise.toml`, and uploads the reports. Each step appends its duration to `.verify/timings.jsonl`.

The `health` step (`scripts/health.mjs`) reads the coverage, mutation and complexity reports and runs jscpd, Vale, aislop, slopwatch, the test inventory and the outdated-package commands. It compares each number with its floor in `health-baseline.json`. It fails when a number got worse, when a number has no floor, and when the baseline is looser than in `HEAD`. `--raise` moves the floors to what was measured when that is better. Signals that change without a commit here (outdated packages, durations, the DORA keys) are report-only, each with its reason in the baseline. It writes `docs/health/index.html`, a static board.

There is no deployment. For the DORA keys, a merge or push to `main` stands for one: frequency, lead time from a change's first commit to `main`, change failure rate from reverts, `Fixes: <sha>` trailers and red CI on `main`, and time to restore as the time `main` remains red. They come from git, and from this workflow's runs when `gh api` answers.
```

## `README.md`

The License section is already in the branch. A line for the Setup section:

```markdown
CI runs the same `aspire do ci` on every pull request and push to `main` (`.github/workflows/ci.yml`). `node scripts/health.mjs` writes the project's health board to `docs/health/index.html`.
```

## Pending

- The first real run of `.github/workflows/ci.yml`. Nothing here ran on GitHub's runners. The workflow passes actionlint and zizmor (offline and online audits). Linux differences show up on that run: `mise install` of the `dotnet:` and `pipx:` tools, Chromium's system libraries, and the container runtime for SQL Server, Mailpit and the scanners.
- Until the workflow has runs on `main`, health computes the DORA keys from git alone and says so on the board. `ci.workflow-duration` stays SKIP (report-only) until then.
- `mise.toml` keeps `latest` for `uv`, `semgrep`, `gitleaks` and `trivy`, and `node = "24"`. CI installs whatever those resolve to on the day. Pinning them is outside this milestone.
