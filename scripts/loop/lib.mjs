// Shared by the loop's scripts. The scripts come from the checkout that holds the flow (the policy);
// the issue's files come from the working directory they run in (the subject).
import { spawnSync } from 'node:child_process';
import { join } from 'node:path';

export const SCHEMAS = join(import.meta.dirname, '..', '..', '.agents', 'schemas');
export const DONE_SCHEMA = join(SCHEMAS, 'done.v1.json');
export const STAGES = ['refine', 'propose', 'implement', 'review-diff', 'retro'];

export const issueDir = (issue, root = process.cwd()) => join(root, '.loop', String(issue));
export const doneFile = (stage, issue, root) => join(issueDir(issue, root), `${stage}.done.json`);

export function validate(schema, file) {
  const result = spawnSync('check-jsonschema', ['--schemafile', schema, file], { encoding: 'utf8' });
  if (result.error) return { ok: false, why: `check-jsonschema did not run (${result.error.code}); run \`mise install\`` };
  return { ok: result.status === 0, why: `${result.stdout}${result.stderr}`.trim() };
}

export function parseIssue(text) {
  const issue = Number(text);
  if (!Number.isInteger(issue) || issue < 1) throw new Error(`"${text}" is not an issue number`);
  return issue;
}

const TRACKER = /^(GH_|GITHUB_|GIT_ASKPASS$|SSH_AUTH_SOCK$|.*_PAT$)/;
const MODEL = /^(ANTHROPIC_|OPENAI_|CLAUDE_CODE_OAUTH_TOKEN$|AZURE_OPENAI_|COPILOT_)/;
const SECRET = /(TOKEN|SECRET|PASSWORD|API_KEY|APIKEY)/i;

// The agent step keeps the model's credential and loses the tracker's; the verify step loses both.
export function withoutCredentials(env, { keepModel }) {
  const kept = Object.entries(env).filter(([name]) => {
    if (TRACKER.test(name)) return false;
    if (MODEL.test(name)) return keepModel;
    return !SECRET.test(name);
  });
  return { ...Object.fromEntries(kept), GIT_TERMINAL_PROMPT: '0', GIT_CONFIG_NOSYSTEM: '1' };
}
