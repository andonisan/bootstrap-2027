const RAW = [
  /#(?:[0-9a-f]{8}|[0-9a-f]{6}|[0-9a-f]{3,4})\b/gi,
  /\b(?:rgba?|hsla?|oklch|oklab|lab|lch|color-mix)\(/g,
  /(?<![\w-])(?:text|bg|border|ring|outline|fill|stroke|decoration|from|to|via|divide|accent|caret|shadow|placeholder)-(?:red|orange|amber|yellow|lime|green|emerald|teal|cyan|sky|blue|indigo|violet|purple|fuchsia|pink|rose|slate|gray|zinc|neutral|stone|black|white)(?:-\d{2,3})?(?![\w-])/g,
];

export function rawColours(text) {
  const found = [];
  for (const [index, line] of text.split('\n').entries())
    for (const pattern of RAW) for (const [colour] of line.matchAll(pattern)) found.push({ line: index + 1, colour });
  return found;
}
