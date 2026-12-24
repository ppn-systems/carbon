---
name: do-not-do
description: >-
  Short list of what is forbidden in Carbon and what to do instead. Use when
  an action feels like a shortcut or you are unsure whether it is allowed.
---

# Prohibitions

If your plan matches a row, take the alternative. An exception needs the owner's approval.

| Do not | Instead |
| :--- | :--- |
| Commit to `master`, force-push a shared branch, bypass a red gate | Branch, PR, fix the cause |
| Change wire, architecture, stores or packages without an ADR | Write the ADR first |
| Raise a budget, extend an allowlist, weaken a test, suppress a warning | Fix what it found |
| Trust a client's price, position, target, count or time | Check on the server, inside the command |
| Change world state outside the tick | Submit a command |
| Roll gameplay from the world seed | Use the server's secret entropy |
| Send rates, odds or other server-only data to clients | Mark it server-only |
| Hardcode a gameplay number or player-facing text | Config; locale key |
| Allocate on a hot path | Spans and pools |
| Use a pooled object after returning it | Copy first |
| Add static mutable state | Inject an owned instance |
| Edit a prebuilt binary or a generated file | Change the source |
| Change the schema and keep its version number, or read an old format | Raise the version; refuse the old data (ADR-119) |
| Commit a secret, a local database or licensed art | Environment variables; ignored folders |
