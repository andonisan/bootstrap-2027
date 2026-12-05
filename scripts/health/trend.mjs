// The trend of every signal without a database: the site keeps history.json next to the board, fetches the
// one it published last, appends the current run and publishes it again. The sparklines are plain SVG paths.

export const HISTORY_CAP = 100;
export const emptyHistory = () => ({ version: 1, runs: [] });

const isNumber = (value) => typeof value === 'number' && Number.isFinite(value);
const numbers = (object) => Object.fromEntries(Object.entries(object ?? {}).filter(([, v]) => isNumber(v)));

/** A history read from JSON, keeping only well-formed runs; anything else is an empty history. */
export function parseHistory(text) {
  let data;
  try {
    data = JSON.parse(text);
  } catch {
    return emptyHistory();
  }
  if (!Array.isArray(data?.runs)) return emptyHistory();
  const runs = data.runs.filter((r) => typeof r?.commit === 'string' && typeof r.date === 'string')
    .map((r) => ({ commit: r.commit, date: r.date, values: numbers(r.values), floors: numbers(r.floors) }));
  return { version: 1, runs };
}

const boundOf = (floor) => (floor ? floor.min ?? floor.max : undefined);

/** The history with the report's run appended (a run of the same commit replaced), at most `cap` runs. */
export function appendRun(history, report, cap = HISTORY_CAP) {
  const run = {
    commit: report.commit,
    date: report.measured,
    values: numbers(Object.fromEntries(report.signals.map((s) => [s.id, s.value]))),
    floors: numbers(Object.fromEntries(report.signals.map((s) => [s.id, boundOf(s.floor)]))),
  };
  return { version: 1, runs: [...history.runs.filter((r) => r.commit !== run.commit), run].slice(-cap) };
}

const fixed = (n) => Number(n.toFixed(1));

/** The line of values and the floor line of one signal, as SVG path data in a width x height box; null under two values. */
export function sparkline(history, id, { width = 120, height = 28, pad = 3 } = {}) {
  const points = history.runs.map((r) => ({ value: r.values[id], floor: r.floors[id] }));
  if (points.filter((p) => isNumber(p.value)).length < 2) return null;
  const all = points.flatMap((p) => [p.value, p.floor]).filter(isNumber);
  const [low, high] = [Math.min(...all), Math.max(...all)];
  const x = (i) => fixed(pad + (i * (width - 2 * pad)) / (points.length - 1));
  const y = (v) => fixed(high === low ? height / 2 : height - pad - ((v - low) * (height - 2 * pad)) / (high - low));
  const path = (key) => {
    let d = '';
    let pen = false;
    points.forEach((p, i) => {
      if (!isNumber(p[key])) {
        pen = false;
        return;
      }
      d += `${pen ? 'L' : 'M'}${x(i)} ${y(p[key])}`;
      pen = true;
    });
    return d || null;
  };
  const last = points.findLastIndex((p) => isNumber(p.value));
  return { width, height, line: path('value'), floor: path('floor'), end: [x(last), y(points[last].value)], runs: points.length };
}

const escape = (text) => String(text).replace(/[&<>"']/g, (c) => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' })[c]);

/** A sparkline as an inline SVG string, coloured by the page's CSS (classes spark, spark-line, spark-floor). */
export function sparklineSvg(spark, label) {
  if (!spark) return '';
  const floor = spark.floor ? `<path class="spark-floor" d="${spark.floor}"/>` : '';
  return `<svg class="spark" viewBox="0 0 ${spark.width} ${spark.height}" width="${spark.width}" height="${spark.height}" role="img" aria-label="${escape(label)}">${floor}<path class="spark-line" d="${spark.line}"/><circle class="spark-end" cx="${spark.end[0]}" cy="${spark.end[1]}" r="2"/></svg>`;
}
