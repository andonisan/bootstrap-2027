// The ratchet: every signal has a floor (min) or a ceiling (max) in health-baseline.json, or is listed
// as report-only with its reason. A floor only moves towards better, and never by hand.

export const better = (direction, a, b) => (direction === 'min' ? a >= b : a <= b);

/** The report-only reason for a signal id: an exact key, or a `prefix.*` key. */
export function reportOnly(id, list = {}) {
  if (Object.hasOwn(list, id)) return list[id];
  const prefix = Object.keys(list).find((key) => key.endsWith('.*') && id.startsWith(key.slice(0, -1)));
  return prefix ? list[prefix] : null;
}

const bound = (floor) => (floor && 'min' in floor ? ['min', floor.min] : floor && 'max' in floor ? ['max', floor.max] : [null, null]);

/** A floor's `noise` is how far a measurement may wander below it on unchanged code; the floor still moves only up. */
const noiseOf = (floor) => floor?.noise ?? 0;
const effective = (floor) => {
  const [kind, value] = bound(floor);
  return kind === 'min' ? value - noiseOf(floor) : kind === 'max' ? value + noiseOf(floor) : null;
};
const withNoise = (floor) => (noiseOf(floor) ? ` (noise ${noiseOf(floor)})` : '');
const asFloor = (floor) => {
  const [kind, value] = bound(floor);
  return kind ? { [kind]: value, ...(noiseOf(floor) ? { noise: noiseOf(floor) } : {}) } : null;
};

/** Floors that are looser than, or missing from, the committed baseline. */
export function loosened(baseline, committed) {
  if (!committed) return [];
  const problems = [];
  for (const [id, was] of Object.entries(committed.floors ?? {})) {
    const [kind, before] = bound(was);
    const [nowKind, now] = bound(baseline.floors?.[id]);
    if (nowKind === null) problems.push(`${id}: the floor ${kind} ${before} of HEAD is gone`);
    else if (nowKind !== kind) problems.push(`${id}: the floor changed from ${kind} to ${nowKind}`);
    else if (!better(kind, effective(baseline.floors[id]), effective(was))) problems.push(`${id}: ${kind} ${now}${withNoise(baseline.floors[id])} is looser than ${before}${withNoise(was)} in HEAD`);
  }
  return problems;
}

/** Each signal with its floor and a status: ok, better, worse, skip, report; plus the failures of the whole run. */
export function evaluate(signals, baseline, committed) {
  const failures = loosened(baseline, committed).map((p) => `baseline loosened: ${p}`);
  const results = signals.map((signal) => {
    const reason = reportOnly(signal.id, baseline.reportOnly);
    if (reason !== null) {
      if (committed?.floors?.[signal.id]) failures.push(`${signal.id}: report-only now, but HEAD had a floor`);
      return { ...signal, status: signal.skip ? 'skip' : 'report', floor: null, reportOnly: reason };
    }
    const entry = baseline.floors?.[signal.id];
    const [kind, floor] = bound(entry);
    if (signal.skip) return { ...signal, status: 'skip', floor: asFloor(entry) };
    if (kind === null) {
      failures.push(`${signal.id}: measured ${signal.value} but has no floor in the baseline (run with --raise to set it)`);
      return { ...signal, status: 'worse', floor: null };
    }
    if (kind !== signal.direction) {
      failures.push(`${signal.id}: the baseline has a ${kind}, the signal needs a ${signal.direction}`);
      return { ...signal, status: 'worse', floor: asFloor(entry) };
    }
    if (!better(kind, signal.value, effective(entry))) {
      failures.push(`${signal.id}: ${signal.value} is worse than its ${kind} ${floor}${withNoise(entry)}`);
      return { ...signal, status: 'worse', floor: asFloor(entry) };
    }
    return { ...signal, status: signal.value === floor || !better(kind, signal.value, floor) ? 'ok' : 'better', floor: asFloor(entry) };
  });
  const measured = new Set(signals.map((s) => s.id));
  for (const id of Object.keys(baseline.floors ?? {}).filter((key) => !measured.has(key)))
    failures.push(`${id}: has a floor but no signal measures it any more`);
  return { results, failures };
}

/** The baseline with every floor moved to what was measured, when that is better, and a floor for every new signal. */
export function raise(baseline, signals) {
  const floors = { ...baseline.floors };
  for (const signal of signals) {
    if (signal.skip || reportOnly(signal.id, baseline.reportOnly) !== null) continue;
    const [kind, floor] = bound(floors[signal.id]);
    if (kind === null) floors[signal.id] = { [signal.direction]: signal.value };
    else if (kind === signal.direction && better(kind, signal.value, floor)) floors[signal.id] = asFloor({ ...floors[signal.id], [kind]: signal.value });
  }
  return { ...baseline, floors: Object.fromEntries(Object.entries(floors).sort(([a], [b]) => a.localeCompare(b))) };
}

/** 1 when something failed, 3 when a signal that is not report-only could not be measured, else 0. */
export const exitCode = ({ results, failures }) =>
  failures.length ? 1 : results.some((r) => r.status === 'skip' && !r.reportOnly) ? 3 : 0;
