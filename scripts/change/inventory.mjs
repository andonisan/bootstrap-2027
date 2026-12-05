// What a test file is, and the tests a test file declares, read from source without building it.
// C# (xunit.v3): Class.Method for every [Fact] and [Theory]. TypeScript (Vitest, Playwright):
// the describe titles and the test title, joined by " > ". Gherkin (Reqnroll): the feature and the
// scenario, and for a Scenario Outline one test per Examples row, as Reqnroll generates them.

export function isTest(path) {
  const name = path.split('/').pop();
  if (/(^|\/)__tests__\//.test(path)) return true;
  if (/\.(test|spec)\.[cm]?[jt]sx?$/.test(name)) return true;
  if (/(^|\/)e2e\/.+\.[cm]?[jt]sx?$/.test(path)) return true;
  if (name.endsWith('.feature')) return true;
  return /Tests?\.cs$/.test(name);
}

export function language(path) {
  if (path.endsWith('.cs')) return 'csharp';
  if (path.endsWith('.feature')) return 'gherkin';
  return /\.[cm]?[jt]sx?$/.test(path) ? 'typescript' : null;
}

export const SKIP_PATTERNS = {
  csharp: [/\bSkip\s*=/, /\bAssert\.Skip(Unless|When)?\s*\(/, /\bExplicit\s*=\s*true/, /\[Ignore/],
  typescript: [/\.(skip|only|todo|fixme|skipIf)\s*\(/, /(^|[^\w.])x(it|describe|test)\s*\(/],
  gherkin: [/^\s*(@\S+\s+)*@ignore\b/i],
};

function stripCsharpNoise(line) {
  return line.replace(/"(?:[^"\\]|\\.)*"/g, '""').replace(/\/\/.*$/, '');
}

export function csharpTests(source) {
  const tests = [];
  const types = [];
  let depth = 0;
  let declared = '';
  let pending = false;
  for (const raw of source.split('\n')) {
    const line = stripCsharpNoise(raw);
    if (/^\s*\*/.test(line)) continue;
    const type = /\b(?:class|record|struct)\s+([A-Za-z_]\w*)/.exec(line);
    if (type) declared = type[1];
    if (/\[\s*(?:Fact|Theory)\b/.test(line)) pending = true;
    const signature = line.replace(/^\s*(\[[^\]]*\]\s*)+/, '');
    const method = pending && /\b(?:void|Task|ValueTask)\s+([A-Za-z_]\w*)\s*\(/.exec(signature);
    if (method) {
      tests.push(`${types[depth] ?? ''}.${method[1]}`);
      pending = false;
    }
    for (const c of line) {
      if (c === '{') {
        depth += 1;
        types[depth] = declared || types[depth - 1];
        declared = '';
      } else if (c === '}' && depth > 0) depth -= 1;
      else if (c === ';') declared = '';
    }
  }
  return tests;
}

const CALL = /\b(describe|it|test)((?:\.\w+)*)\s*\(\s*(['"`])((?:\\.|(?!\3).)*)\3/g;

export function typescriptTests(source) {
  const tests = [];
  const scopes = [];
  const depthAt = depthIndex(source);
  for (const match of source.matchAll(CALL)) {
    const [, fn, modifiers, , title] = match;
    const depth = depthAt(match.index);
    while (scopes.length && scopes.at(-1).depth >= depth) scopes.pop();
    const isDescribe = fn === 'describe' || modifiers.startsWith('.describe');
    if (isDescribe) scopes.push({ title, depth });
    else if (!/^\.(each|for|step|use|extend|beforeEach|afterEach|beforeAll|afterAll)\b/.test(modifiers))
      tests.push([...scopes.map((s) => s.title), title].join(' > '));
  }
  return tests;
}

function depthIndex(source) {
  const depths = new Int32Array(source.length + 1);
  let depth = 0;
  let quote = null;
  for (let i = 0; i < source.length; i += 1) {
    const c = source[i];
    if (quote) {
      if (c === '\\') i += 1;
      else if (c === quote) quote = null;
    } else if (c === '"' || c === "'" || c === '`') quote = c;
    else if (c === '{' || c === '(') depth += 1;
    else if (c === '}' || c === ')') depth -= 1;
    depths[i + 1] = depth;
  }
  return (index) => depths[index];
}

export function gherkinTests(source) {
  const tests = [];
  let feature = '';
  let outline = null;
  let examples = 'none';
  for (const raw of source.split('\n')) {
    const line = raw.trim();
    const keyword = /^(Feature|Rule|Background|Scenario Outline|Scenario Template|Scenario|Example|Examples|Scenarios):\s*(.*)$/.exec(line);
    if (keyword) {
      const [, word, title] = keyword;
      if (word === 'Feature') feature = title;
      if (word === 'Examples' || word === 'Scenarios') examples = outline === null ? 'none' : 'header';
      else {
        outline = word.startsWith('Scenario ') ? title : null;
        examples = 'none';
        if (word === 'Scenario' || word === 'Example') tests.push(`${feature} > ${title}`);
      }
    } else if (line.startsWith('|') && examples !== 'none') {
      if (examples === 'header') examples = 'rows';
      else tests.push(`${feature} > ${outline} > ${line.split('|').slice(1, -1).map((cell) => cell.trim()).join(', ')}`);
    }
  }
  return tests;
}

export function testsIn(path, source) {
  const kind = language(path);
  if (kind === 'csharp') return csharpTests(source);
  if (kind === 'typescript') return typescriptTests(source);
  if (kind === 'gherkin') return gherkinTests(source);
  return null;
}
