---
name: direct-fix
description: >-
  How to fix something small end to end without a numbered prompt. Use when
  the owner says "sửa luôn", "sửa nhanh", "làm luôn rồi mở PR" or "fix it
  directly", or gives a small task with a clear cause.
---

# Direct fix

Only for one small, low-risk concern. A wire, dependency, schema or architecture change needs an ADR first; several concerns go to `prompt-author`.

1. Find the cause before you edit. Reproduce it, preferably as a failing test. A symptom that goes away is not a cause.
2. Branch from freshly fetched `origin/master`, or use the branch your session assigns.
3. Make the smallest change that removes the cause. Fix the same defect in sibling code; mention other defects without fixing them.
4. Keep the regression test.
5. Verify and push as `review-gates` says.
6. Open a PR only when asked, with the template's headings: cause, fix, and each command run with its result.

If the change grows beyond one concern, stop, report and propose a split.
