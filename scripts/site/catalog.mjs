export const REPOSITORY = 'https://github.com/andonisan/bootstrap-2027';

const DECISION_LINK = /\]\((?:\.\.\/)+decisions\/([a-z0-9-]+\.md)\)/g;

export const rewriteDecisionLinks = (text) => text.replace(DECISION_LINK, `](${REPOSITORY}/blob/main/docs/decisions/$1)`);

export const catalogConfig = (base) => `export default ${JSON.stringify({
  title: 'Bootstrap',
  tagline: 'The events between the modules of Bootstrap, extracted from the code by scripts/model.mjs',
  organizationName: 'Bootstrap',
  homepageLink: REPOSITORY,
  output: 'static',
  base,
  trailingSlash: false,
  cId: '6f1c2b8e-4d3a-4e5f-9a7b-2c1d0e9f8a7b',
  telemetry: false,
  linkValidation: { onBrokenLinks: 'error', onBrokenAnchors: 'error' },
}, null, 2)};\n`;
