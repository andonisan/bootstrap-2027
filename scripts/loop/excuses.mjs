export const EXCUSES = [
  {
    stage: 'refine', excuse: 'The issue is clear enough to mark ready as it is.',
    answer: 'A clear request still hides assumptions. refine.md tells the author what you filled in and what would close each gap.',
    gate: { contract: /^refine\.md is missing or empty$/ },
  },
  {
    stage: 'refine', excuse: 'This related idea can ride along in the same issue.',
    answer: 'Growth in the middle of a change is how it slips. Say how to split the issue; a path outside the seam fails the change.',
    gate: { change: 'out-of-seam' },
  },
  {
    stage: 'propose', excuse: 'The change is obvious; I will work it out while I build it.',
    answer: 'Building without a plan is typing. plan.md says what changes, where, what a bad merge breaks and what is left out, so a reviewer can check it line by line.',
    gate: { contract: /^plan\.md (is missing or empty|lacks "\*\*(What changes|Where|Merge danger|Not in this change)\.\*\*")$/ },
  },
  {
    stage: 'propose', excuse: 'It is too simple to need acceptance.',
    answer: 'Two lines of acceptance are fine; none is not. "How it is checked" names each test and what it asserts.',
    gate: { contract: /^plan\.md lacks "\*\*How it is checked\.\*\*"$/ },
  },
  {
    stage: 'propose', excuse: 'I can keep the paths in my head.',
    answer: 'The next stage does not share your context. seam.txt holds the change to one path, folder or glob per line, and verify fails what lies outside it.',
    gate: { contract: /^seam\.txt/ },
  },
  {
    stage: 'implement', excuse: 'I tested it by hand.',
    answer: 'A manual run leaves nothing behind for the next change. Record the build and the steps you ran with --passed.',
    gate: { contract: /^no --passed evidence/ },
  },
  {
    stage: 'implement', excuse: 'Verify runs everything anyway, so nothing is left to list as not run.',
    answer: 'The reviewer reads the evidence before the log. "Not run" lists at least aspire do ci.',
    gate: { contract: /^pull-request\.md (is missing or empty|lacks )/ },
  },
  {
    stage: 'implement', excuse: 'I will write the tests after the code works.',
    answer: 'A test written after the code passes by construction. The coverage floors fail code that arrives without its tests.',
    gate: { step: 'api-coverage' },
  },
  {
    stage: 'implement', excuse: 'This test is flaky; skipping it for now unblocks the change.',
    answer: 'A skip outlives its excuse. Fix the test or the code: an added skip or a test lost by name fails the change.',
    gate: { change: 'tests-lost-or-skipped' },
  },
  {
    stage: 'implement', excuse: 'The assertion was wrong, so I loosened it.',
    answer: 'A test keeps its assertions. Changing a test that stood at the base fails the change unless the plan put it in the seam.',
    gate: { change: 'tests-touched' },
  },
  {
    stage: 'implement', excuse: 'This refactor is small enough to include.',
    answer: 'A refactor inside a feature makes both harder to review and to revert. A file outside the seam goes in --problem, or in an issue of its own.',
    gate: { change: 'out-of-seam' },
  },
  {
    stage: 'implement', excuse: 'The floor is too strict for this change; I will lower it once.',
    answer: 'The checks only tighten. Fix the code: health fails a floor looser than its baseline, and the thresholds belong to a person.',
    gate: { step: 'health' },
  },
  {
    stage: 'review-diff', excuse: 'The checks are green, so there is nothing to review.',
    answer: 'Green checks are where the review starts. They miss a diff that does something other than the plan; review.md says what you found, or that there was nothing.',
    gate: { contract: /^review\.md is missing or empty$/ },
  },
  {
    stage: 'review-diff', excuse: 'The author will get the gist.',
    answer: 'A finding nobody can locate does not get fixed. Each one is "<file>:<line>: what is wrong".',
    gate: { contract: /^--problem ".*" is not "<file>:<line>: <finding>"$/ },
  },
  {
    stage: 'review-diff', excuse: 'An agent wrote it, so it is probably fine.',
    answer: 'Generated code is confident and plausible even when it is wrong. It gets more scrutiny, not less.',
    gate: { unenforced: 'Scrutiny has no count a script can read. What the loop does hold: review.md is a comment, and approving stays a person\'s act, because no stage has the tracker\'s credential.' },
  },
  {
    stage: 'retro', excuse: 'Nothing went wrong, so there is nothing to write.',
    answer: 'A run that taught nothing and a skipped retro look the same. Say why in one line with --reason.',
    gate: { contract: /^no retro\.md and no --reason$/ },
  },
  {
    stage: 'retro', excuse: 'A summary of the change will do.',
    answer: 'A summary repeats the diff. An entry names the check that was missing, and says that an agent wrote it.',
    gate: { contract: /^retro\.md (is missing or empty|lacks )/ },
  },
];

export const answered = (stage, problem) => EXCUSES.filter((row) => row.stage === stage && row.gate.contract?.test(problem));

export function explain(stage, problems) {
  const rows = [...new Set(problems.flatMap((problem) => answered(stage, problem)))];
  return rows.map((row) => `  The excuse: "${row.excuse}" ${row.answer}`);
}

const gateText = ({ contract, change, step, unenforced }) => {
  if (contract) return 'done.mjs refuses the record';
  if (change) return `check-change.mjs: \`${change}\``;
  if (step) return `verify.mjs: \`${step}\``;
  return `nothing: ${unenforced}`;
};

export function excuseTable() {
  const rows = EXCUSES.map((row) => `| ${row.stage} | ${row.excuse} | ${row.answer} | ${gateText(row.gate)} |`);
  return ['| Stage | Excuse | Answer | What refuses it |', '| --- | --- | --- | --- |', ...rows].join('\n');
}
