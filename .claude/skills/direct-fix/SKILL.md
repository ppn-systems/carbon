---
name: direct-fix
description: >-
  How to fix something directly, end to end, without a numbered prompt: when
  this route is allowed, finding the root cause, the smallest change, a
  regression test, verification, branch and pull request. Use when the owner
  asks for it ("sửa luôn", "sửa nhanh", "làm luôn rồi mở PR", "fix it
  directly") or gives a small task with a clear cause.
---

# Direct fix

## Is this the right route?

| Situation | Route |
| :--- | :--- |
| Small, low risk, the cause is clear or quickly found | This skill |
| Wire change, new dependency, new architecture, schema change | Say so and propose an ADR first (`carbon-docs-style`), then a prompt or a direct change |
| Several concerns, or work for another session | `prompt-author` |
| A prompt number was given | `prompt-execute` |

## Steps

1. **Find the cause before you edit.** Reproduce it, preferably as a failing test. Name the type and method that is wrong; a symptom that goes away is not a cause.
2. **Branch** from freshly fetched `origin/master`: `fix/<slug>` or `feature/<slug>`, or the branch your session assigns.
3. **Make the smallest change** that removes the cause, under the skills for the area. Search for the same defect in sibling code; fix it when it is the same cause, otherwise mention it.
4. **Keep the regression test.** It fails without the fix and passes with it.
5. **Verify and push** as `review-gates` describes.
6. **Open the PR** against `master` when the owner asked for one, with the headings of `.github/pull_request_template.md`. State the cause, the fix, and each command run with its result.

If the change grows beyond one concern while you work, stop, report what you found and propose how to split it.
