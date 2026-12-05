// A reader for the subset of Gherkin the specifications use: one feature per file with its description, a
// background, scenarios and outlines with their steps, data tables, doc strings, examples and tags.
const HEADING = /^(Feature|Background|Rule|Scenario Outline|Scenario Template|Scenario|Example|Examples|Scenarios):\s*(.*)$/;
const STEP = /^(Given|When|Then|And|But|\*)\s+(.*)$/;
const FENCE = /^("""|```)/;
const OUTLINES = new Set(['Scenario Outline', 'Scenario Template']);
const TABLES = new Set(['Examples', 'Scenarios']);

const cells = (line) => line.replace(/^\|/, '').replace(/\|$/, '').split('|').map((cell) => cell.trim());

function heading(state, keyword, name, tags) {
  state.examples = null;
  state.step = null;
  if (keyword === 'Feature') {
    Object.assign(state.feature, { name, tags });
    state.block = state.feature;
  } else if (keyword === 'Background') {
    state.feature.background = { description: '', steps: [] };
    state.block = state.feature.background;
  } else if (TABLES.has(keyword)) {
    state.examples = [];
    state.scenario?.examples.push(state.examples);
  } else if (keyword === 'Rule') {
    state.block = null;
  } else {
    state.scenario = { name, outline: OUTLINES.has(keyword), tags, description: '', steps: [], examples: [] };
    state.feature.scenarios.push(state.scenario);
    state.block = state.scenario;
  }
}

function row(state, line) {
  if (state.examples) state.examples.push(cells(line));
  else if (state.step) (state.step.table ??= []).push(cells(line));
}

function prose(state, line) {
  if (state.block && !state.step) state.block.description = `${state.block.description} ${line}`.trim();
}

/** A .feature file as { name, description, tags, background, scenarios }; each scenario has steps and, for an outline, examples. */
export function parseFeature(text) {
  const state = { feature: { name: '', description: '', tags: [], background: null, scenarios: [] }, block: null, scenario: null, step: null, examples: null };
  let tags = [];
  let doc = null;
  for (const raw of text.split(/\r?\n/)) {
    const line = raw.trim();
    if (doc) {
      if (FENCE.test(line)) doc = null;
      else doc.push(raw.trim());
      continue;
    }
    if (line === '' || line.startsWith('#')) continue;
    const head = HEADING.exec(line);
    const step = STEP.exec(line);
    if (line.startsWith('@')) tags.push(...line.split(/\s+/).map((tag) => tag.slice(1)));
    else if (head) {
      heading(state, head[1], head[2], tags);
      tags = [];
    } else if (line.startsWith('|')) row(state, line);
    else if (FENCE.test(line) && state.step) doc = state.step.doc = [];
    else if (step && state.block?.steps) {
      state.step = { keyword: step[1], text: step[2] };
      state.block.steps.push(state.step);
    } else prose(state, line);
  }
  return state.feature;
}

/** How many times a scenario runs: once, or once per example row of an outline. */
export const casesOf = (scenario) => scenario.examples.reduce((sum, table) => sum + Math.max(table.length - 1, 0), 0) || 1;
