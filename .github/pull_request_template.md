<!-- markdownlint-disable-file MD041 -- a pull request body starts at its first section -->

## Summary

<!-- What changes and why, in a few sentences. -->

## Evidence

What was run, and its result:

- `aspire do ci`: <!-- green, or which step failed and why -->
- The verification report in the Artifacts tab, which CI publishes at the head commit: evidence of another commit does not count.

Not run:

- <!-- Every check that was not run, said plainly, or "nothing". -->

## Merge Danger

- **Door:** <!-- one-way (hard to undo: a migration that drops data, a published contract) or two-way (a revert undoes it) -->
<!-- vale ai-tells.FigurativeIdioms = NO -->
- **Blast radius:** <!-- who or what breaks if this is wrong; Vale skips the field name -->
<!-- vale ai-tells.FigurativeIdioms = YES -->
- **Why:** <!-- the reason for both answers -->
