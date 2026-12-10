export const MODES = ['report', 'threshold', 'blocking'];
const rank = (mode) => MODES.indexOf(mode);
const stepKey = (id) => `step:${id}`;

export const signalMode = (result) => (result.reportOnly ? 'report' : 'threshold');

const matches = (key, practice) => key === practice || (key.endsWith('.*') && practice.startsWith(key.slice(0, -1)));
const lookup = (practice, expected) => (Object.hasOwn(expected, practice) ? expected[practice]
  : Object.entries(expected).find(([key]) => matches(key, practice))?.[1] ?? null);

function problemsOf(expected, committed, keys, where) {
  const problems = [];
  for (const [key, entry] of Object.entries(expected)) {
    if (!MODES.includes(entry?.mode)) problems.push(`expectedModes ${key}: mode must be one of ${MODES.join(', ')}`);
    else if (!entry.why) problems.push(`expectedModes ${key}: says no why`);
    if (!keys.some((k) => matches(key, k))) problems.push(`expectedModes ${key}: no step or signal has that id`);
  }
  for (const [key, was] of Object.entries(committed ?? {})) {
    const now = expected[key];
    if (!now) problems.push(`expectedModes ${key}: the expectation of ${where} (${was.mode}) is gone`);
    else if (rank(now.mode) < rank(was.mode)) problems.push(`expectedModes ${key}: ${now.mode} is looser than ${was.mode} in ${where}`);
  }
  return problems;
}

export function modes({ steps, signals, expected = {}, committed = null, where = 'HEAD' }) {
  const practices = [
    ...steps.map((s) => ({ kind: 'step', id: s.id, key: stepKey(s.id), name: s.name, mode: s.mode ?? 'blocking' })),
    ...signals.map((s) => ({ kind: 'signal', id: s.id, key: s.id, name: s.name, mode: signalMode(s) })),
  ].map((p) => {
    const entry = lookup(p.key, expected);
    const expectedMode = MODES.includes(entry?.mode) ? entry.mode : null;
    return { ...p, expected: expectedMode, why: expectedMode ? entry.why : null, gap: expectedMode !== null && rank(p.mode) < rank(expectedMode) };
  });
  const count = (kind, mode) => practices.filter((p) => p.kind === kind && p.mode === mode).length;
  return {
    practices,
    gaps: practices.filter((p) => p.gap),
    counts: {
      steps: { blocking: count('step', 'blocking'), report: count('step', 'report') },
      signals: { threshold: count('signal', 'threshold'), report: count('signal', 'report') },
    },
    problems: problemsOf(expected, committed, practices.map((p) => p.key), where),
  };
}
