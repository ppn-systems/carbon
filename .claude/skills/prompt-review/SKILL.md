---
name: prompt-review
description: >-
  How to review the pull request of an executed prompt, once and unattended:
  what to check against the prompt, the ADRs and the skills, how to test that
  the tests prove anything, what counts as a finding, and how to post the
  single review with its verdict. Use when a session starts as a reviewer for
  a PR, or when asked to review an [exec/N] pull request.
---

# Review a prompt's pull request

Each PR gets exactly one review. The executor's fix is not reviewed again, so a finding has to be specific enough to fix without a second look. You do not edit, commit or push, and you never ask a person; if the review itself is blocked, open an issue titled `[exec <N>] review blocked: <reason>` with the label `blocked`.

## What to review

Only the range `origin/master...<PR head sha>` you were given (`git fetch origin master <branch>` first; unshallow if needed).

1. **Definition of done**, item by item, literally. An item that is met "in spirit" is unmet.
2. **Declared paths**: `git diff --name-only` of the range against the prompt's list. A path outside it is a finding, unless the coordinator approved that file by name on a `blocked` issue of this prompt before the edit.
3. **Rules and ADRs**: `AGENTS.md`, the skills for the areas touched, and the ADRs the change cites or contradicts. Name the rule or ADR a finding breaks. A wire, dependency or architecture change without an ADR is a finding.
4. **Tests prove the change.** For the central tests, revert or break the production change locally and see them fail. Look for tests that cannot fail, that assert on source text or counts, or that cover one of several required cases.
5. **Deleted or loosened tests and guards.** Each needs a named rule and a replacement shown to fail (see `testing-style`). A raised allocation budget or a new allowlist line is a blocking finding unless the prompt asked for it by name.
6. **Server authority**: a client-supplied value trusted without a check, world state changed outside the tick queue, a gameplay outcome derived from the world seed, a drop rate or other server-only number reaching a packet or a synced document.
7. **Pooling and hot paths**: a packet or context used after its lease or first `await`, a pooled field not set on every send, an allocation on the tick, dispatch or frame path.
8. **Warning suppressions and invented facts**: a new suppression without a written justification; numbers or API behaviour that nothing in the repository supports.
9. **Honest reporting**: the PR body claims only commands that could have been run and matches what CI shows.

You may run scoped, sequential builds and tests. Say in the review what you ran and what you could not.

## What is a finding

Real defects only: an unmet item, a bug, an authority or security gap, a layer or naming violation, a wire break, an undeclared path, a missing or empty test. Not taste. Mark each finding **blocking** or **note**; a note is something the PR can merge without.

## Posting

One review through the REST API, with inline comments on the lines concerned and a summary that states the verdict:

```bash
gh api repos/ppn-systems/carbon/pulls/<n>/reviews -X POST --input review.json
```

with `event` set to `COMMENT`, a `body` and a `comments` array. End your final message with exactly:

```text
REVIEW-URL: <review URL>
REVIEW-VERDICT: <pass|changes>
```

`changes` when at least one finding is blocking.
