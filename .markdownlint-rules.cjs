// One paragraph per line: prose is not hard-wrapped at a column, so a diff shows the sentence that changed.
// One exception, in a GLOSSARY.md only: a term entry of the domain-modeling format of mattpocock/skills, which puts
// the bold term, its definition and an optional `_Avoid_:` line on consecutive lines (see GLOSSARY-MAP.md).
const TERM = /^\*\*[^*]+\*\*:$/;
const ENTRY = [TERM, /^(?!_Avoid_:).+$/, /^_Avoid_: .+$/];

const glossaryEntry = (lines) =>
  (lines.length === 2 || lines.length === 3) && lines.every((line, index) => ENTRY[index].test(line) && (index === 0 || !TERM.test(line)));

module.exports = {
  names: ['no-hard-wrapped-prose'],
  description: 'A paragraph stays on one line',
  tags: ['prose'],
  function: (params, onError) => {
    const glossary = /(?:^|\/)GLOSSARY\.md$/.test(params.name);
    for (const token of params.tokens) {
      if (token.type !== 'paragraph_open' || !Array.isArray(token.map)) continue;
      const [first, end] = token.map;
      if (end - first <= 1) continue;
      if (glossary && glossaryEntry(params.lines.slice(first, end))) continue;
      onError({ lineNumber: first + 1, detail: `The paragraph spans ${end - first} lines; keep it on one.` });
    }
  },
};
