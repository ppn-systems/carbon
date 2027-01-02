---
name: prompt-review
description: >-
  How to review the PR of an executed prompt, once and unattended. Use when a
  session starts as a reviewer, or when asked to review an [exec/N] pull
  request.
---

# Review a prompt's pull request

A PR gets one review and the fix is not reviewed again, so make each finding specific enough to fix. Never edit, push or ask a person; if you are blocked, open an issue `[exec <N>] review blocked: <reason>` labelled `blocked`.

Review only `origin/master...<PR head sha>`:

1. **Definition of done**, item by item, literally.
2. **Paths**: only declared ones, or files approved by name on a `blocked` issue before the edit.
3. **Rules and ADRs** for the areas touched. Name the one a finding breaks.
4. **Tests prove the change**: break the production code and see the central tests fail.
5. **Loosened tests, guards, budgets or allowlists**: blocking unless the prompt asked for it by name or the rule has a proven replacement.
6. **Authority**: client values trusted unchecked, state changed outside the tick, outcomes derived from the world seed, server-only data sent out.
7. **Hot paths and pooling**: allocations, use after return, fields not set on every send.
8. **Honesty**: unjustified suppressions, invented facts, claims that CI or the environment contradicts.

CI runs the suites: do not repeat them. Run single test classes, one at a time, for point 4 or a doubt. Say what you ran and what you could not.

A finding is a real defect, not taste. Mark it **blocking**, or **note** when the PR can merge without it.

Post one review with inline comments and the verdict in its body, with `event` set to `COMMENT`:

```bash
gh api repos/ppn-systems/carbon/pulls/<n>/reviews -X POST --input review.json
```

End with exactly this; `changes` when at least one finding is blocking:

```text
REVIEW-URL: <review URL>
REVIEW-VERDICT: <pass|changes>
```
