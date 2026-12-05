// The share of commits that an AI assistant co-wrote, read from their Co-Authored-By trailers. Report-only:
// it says who wrote the changes, next to the checks that every change passes whoever wrote it.

// Matched as whole words in the trailer's name, case-insensitive. Small on purpose: add one when it shows up.
export const AI_ASSISTANTS = ['Claude', 'Copilot', 'Cursor', 'Codex', 'Gemini', 'Aider'];
const TRAILER = /^Co-Authored-By:[ \t]*(.+)$/gim;
const DAY = 86_400_000;

/** The assistant a commit message names in a Co-Authored-By trailer, or null. */
export function assistantOf(message, assistants = AI_ASSISTANTS) {
  for (const [, who] of message.matchAll(TRAILER)) {
    const words = who.toLowerCase().split(/[^a-z0-9]+/);
    const found = assistants.find((name) => words.includes(name.toLowerCase()));
    if (found) return found;
  }
  return null;
}

const share = (commits) => {
  const ai = commits.filter((c) => c.assistant).length;
  return { ai, total: commits.length, percent: commits.length ? Math.round((ai / commits.length) * 10_000) / 100 : null };
};

/** `commits` are { date (ms), message }; the share over all of them and over the last `days`, and the count per assistant. */
export function aiShare(commits, { now = Date.now(), days = 30 } = {}) {
  const tagged = commits.map((c) => ({ ...c, assistant: assistantOf(c.message) }));
  const by = {};
  for (const c of tagged.filter((t) => t.assistant)) by[c.assistant] = (by[c.assistant] ?? 0) + 1;
  return { all: share(tagged), recent: share(tagged.filter((c) => c.date >= now - days * DAY)), days, by };
}

const detail = ({ ai, total }, by) => `${ai} of ${total} commits${Object.keys(by).length ? ` (${Object.entries(by).map(([k, v]) => `${k} ${v}`).join(', ')})` : ''}`;

/** The two signals of the ai group: the whole history of main, and its last `days`. */
export function aiSignals(result, source) {
  const make = (id, name, part, text) => ({ id, group: 'ai', name, unit: '%', direction: null, source, value: part.percent, detail: text, count: part.ai, total: part.total });
  return [
    make('ai.assisted-commits', 'Commits on main co-written by an AI assistant', result.all, detail(result.all, result.by)),
    make('ai.assisted-commits.recent', `The same, in the last ${result.days} days`, result.recent, detail(result.recent, {})),
  ];
}

const pct = (value) => `${Number.isInteger(value) ? value : value.toFixed(1)}%`;

/** The one sentence that puts the AI share next to the checks; null when the share was not measured. */
export function aiSentence(signal, { blocking, floors }) {
  if (!signal || signal.value === null || signal.value === undefined) return null;
  const who = signal.count !== undefined ? ` (${signal.count} of ${signal.total})` : '';
  return `AI assistants co-wrote ${pct(signal.value)} of the commits on main${who}. The checks don't ask who wrote a change: since CI started, every push and pull request runs the same ${blocking} blocking steps and ${floors} floors.`;
}
