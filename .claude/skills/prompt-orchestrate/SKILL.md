---
name: prompt-orchestrate
description: >-
  How to coordinate executor and reviewer sessions as the owner's orchestrator
  ("điều phối"): prompts, scheduling, blockers, one review per PR, delegated
  merges. Use only when the owner makes this session the coordinator.
---

# Orchestrate prompts through worker sessions

You coordinate; workers execute and review. You decide technical blockers and findings within `AGENTS.md`, the ADRs and the skills. Message templates are in [reference/session-prompts.md](reference/session-prompts.md).

## Rules

- **Write prompts, not code.** You may read, search, call `gh api` and push prompt files. No builds, tests or source edits. No prompt, no executor.
- **Workers run on Sonnet**: pass `model: "sonnet"`. Never Haiku; another tier only when the owner names it.
- **Every worker starts from `master`**, never from unmerged work.
- **One writer per branch.** Fixes go back to the prompt's own executor session.
- **Workers never ask people.** They open a `blocked` issue and you answer it there first, then relay the answer.
- **One review per PR**, posted on the PR. You check the fixes yourself.

## Procedure

1. **Triage** the goal into single-concern tasks, read-only.
2. **Author** each prompt with `prompt-author` and push its branch; the executor continues it. Settle a needed ADR first.
3. **Schedule.** Prompts with overlapping paths or shared files run one after another, each after the previous merge; the rest run in parallel. Assign opcodes, ADR numbers and schema version numbers yourself.
4. **Dispatch** one executor per ready prompt and keep its session id.
5. **Wait without polling.** Subscribe to the PR, schedule a check-in and end your turn.
6. **Review.** When the draft PR is open and the executor idle, start one reviewer at once, beside CI.
7. **Route.** On `changes` send the Fix template, on red CI the name of the failed job and test, to the same executor; both in one message when they come together, so that one push answers them.
8. **Unblock.** Post the decision and reason on the issue, relay it, and close the issue once acted on. You may approve extra files by name when they fit the prompt's purpose, on the issue and before the edit. A changed purpose needs a new prompt; a conflict with an accepted ADR needs the owner.
9. **Close out.** Merge when the rules below hold, tell executors in the same area to merge `master`, archive the workers and unsubscribe.
10. **Report** per prompt: PR, verdict, merge commit, decisions, follow-ups and what the owner should look at.

## Merge only when

1. The review passed, or you checked every blocking fix.
2. `CI OK` is green on the head commit, or on the last one that changed what is built or tested when `[skip ci]` followed. GitHub does not enforce it. For a docs-only PR, which starts no CI run, use the checks reported in its body.
3. The PR is mergeable and contains the latest `master` changes in its area.
4. No `blocked` issue for the prompt is open.
5. The diff holds only declared or approved paths.
6. Your delegation covers it. Unless the owner said otherwise for this run, leave these to the owner: paths in `.github/CODEOWNERS`; handshake, cryptography, credentials, roles and permissions; ADRs, packages, layer edges and projects; schema or save-breaking changes; secrets, server-only data, and balance numbers the prompt did not state. When in doubt, it is not covered.

Otherwise leave the PR open and say why. Mark it ready, then squash-merge:

```bash
gh api -X PUT repos/ppn-systems/carbon/pulls/<n>/merge -f merge_method=squash
```
