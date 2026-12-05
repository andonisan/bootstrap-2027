// The pure parts of scripts/site.mjs for the event catalog: its config and the rewrite of its links to the decisions.
export const REPOSITORY = 'https://github.com/andonisan/bootstrap-2027';

const DECISION_LINK = /\]\((?:\.\.\/)+decisions\/([a-z0-9-]+\.md)\)/g;

/** The catalog's .mdx files link the decisions by their path in the repository; on the site they point at GitHub. */
export const rewriteDecisionLinks = (text) => text.replace(DECISION_LINK, `](${REPOSITORY}/blob/main/docs/decisions/$1)`);

/** EventCatalog's config for a static build under `base`. The cId is fixed so that every build is the same catalog. */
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
