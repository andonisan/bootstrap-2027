// One paragraph per line: prose is not hard-wrapped at a column, so a diff shows the sentence that changed.
module.exports = {
  names: ['no-hard-wrapped-prose'],
  description: 'A paragraph stays on one line',
  tags: ['prose'],
  function: (params, onError) => {
    for (const token of params.tokens) {
      if (token.type !== 'paragraph_open' || !Array.isArray(token.map)) continue;
      const [first, end] = token.map;
      if (end - first > 1)
        onError({ lineNumber: first + 1, detail: `The paragraph spans ${end - first} lines; keep it on one.` });
    }
  },
};
