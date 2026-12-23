---
name: do-not-do
description: >-
  Quick lookup of what is forbidden in Carbon, what to do instead, which test
  catches it and which skill explains it. Use when unsure whether an action is
  allowed: touching the wire protocol, packages, guards, budgets, library
  binaries, server-only data, static state, master, or anything that feels
  like a shortcut.
---

# Prohibitions

If your plan matches a row, stop and take the alternative. An exception needs the owner's approval, and an ADR when it changes architecture. "none" in the third column means that nothing but you will catch it.

| Do not | Instead | Caught by | Skill |
| :--- | :--- | :--- | :--- |
| Commit to `master`, force-push a shared branch, bypass a red gate | Branch, PR, fix the cause | none | `review-gates` |
| Change the wire, architecture, stores or packages without an ADR | Write the ADR first | none | `carbon-docs-style` |
| Raise a budget, extend an allowlist or weaken a test to get green | Fix what it found | none | `testing-style` |
| Reuse a retired opcode, leave a gap in `[SerializeOrder]` | New value; renumber fields | contracts tests | `carbon-packets` |
| Reference a layer or package against the rules | Move the code or invert the dependency | `LayerDependencyTests` | `csharp-style` |
| Change world state from a handler or network thread | Submit a tick-queued command | `WorldPortTests`, partly | `carbon-handlers` |
| Use the packet context after an `await` | Copy to locals first | `HandlerContextTests` | `carbon-handlers` |
| Trust a client's price, position, target, count or time | Check inside the command on the server | none | `carbon-handlers` |
| Seed a gameplay roll from the world seed | `IGameplayEntropy` and a `GameplayDomain` | `GameplayEntropyGuardTests` | `carbon-engine-ecs` |
| Send drop rates, odds or other server-only data to clients | List the document in `ServerOnlyDocuments` | none | `carbon-engine-ecs` |
| Put a gameplay number in the client | Read synced config | `ServerAuthorityTests` | `carbon-engine-ecs` |
| Allocate, or use LINQ or `HasFlag`, on a hot path | Spans, pools, bit tests | `HotPathGuardTests`, budgets | `performance-aot` |
| `new` a packet to send it, or use one after its lease | `PacketFactory<T>.Acquire()` | budgets, partly | `carbon-handlers` |
| Keep a reusable attachment in a field or closure | Keep the `Entity` | `AttachmentReuseGuardTests` | `carbon-engine-ecs` |
| Add static mutable state | Inject an owned instance | `CodeHygieneTests` | `csharp-style` |
| Use reflection serialization, an ORM or runtime code generation | Source generators, hand-written SQL | AOT analyzers, partly | `performance-aot` |
| Suppress a warning project-wide or without a reason | Fix it | none | `csharp-style` |
| Hardcode player-facing text, or send prose from the server | Locale key; code or enum | `LocalizationLiteralTests`, `ServerTextNeutralityTests` | `carbon-engine-ecs` |
| Sleep or read the wall clock in a test | Step ticks, inject time | none | `testing-style` |
| Edit a migration that is on `master` | Add a new one | none | `carbon-repo-navigation` |
| Edit binaries in `library/` or generated files | Change the source or upstream | none | `csharp-style` |
| Commit a secret, a local database or licensed third-party art | Environment variables; `resources/thirdparty/` is ignored | art: `ResourceTests` | `review-gates` |
