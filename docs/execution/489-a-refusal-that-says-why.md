# 489 — A refusal that says why

> **Type:** fix
> **Scope:** app/networking
> **Depends on:** none. Prompts 460 to 492 run beside this one; put new tests in new files where you can.
> **Declared paths:**
> - `app/Carbon.App.Networking/Session/OneWayRequests.cs`
> - `app/Carbon.App.Networking/Session/RefusalNotices.cs`
> - `app/Carbon.App.Networking/Player/Activities/QuestSession.cs`
> - `resources/localization/en.ini`
> - `resources/localization/vi.ini`
> - `tests/desktop/Carbon.Desktop.Tests/QuestStoryTests.cs`
> - `tests/desktop/Carbon.Desktop.Tests/Refusal*Tests.cs`
> - `tests/architecture/Carbon.Architecture.Tests/OneWayRequest*Tests.cs`
> - `docs/execution/489-a-refusal-that-says-why.md`

## Context

Some presses are refused and the player hears nothing: handing in a quest too fast, the next floor of the tower, a prayer at a shrine.

## Findings

- Verified: `OneWayRequests` lacks `StartNextTowerFloor` and `PrayAtShrine`.
- Verified: `QuestSession.SendAsync` catches a rejection, a timeout and a closed link in one empty block, and `RefusalKey` maps `RateLimited` to nothing. Fishing, farming, trading and repair show `net.rate_limited`.

## Tasks

1. Add the two requests.
2. Too fast shows `net.rate_limited`; another rejected quest request shows the key its caller has for a refusal.
3. A timeout never claims that nothing happened: word it neutrally or stay silent.
4. A guard: every request sent without a waiter is in `OneWayRequests` or in a short list of named exceptions.
5. Tests: a directive for each missing request gives one notice; a rejected quest request gives one.

## Constraints

- Texts in both languages in the style of those beside them, few and together in the files.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] No press named here stays without a word when the server refuses it.
- [ ] Each new test fails when its change is taken out.
- [ ] `CI OK` is green.

## Verification

```bash
dotnet test tests/desktop/Carbon.Desktop.Tests -c Release --filter "FullyQualifiedName~QuestStory"
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
```

## Out of scope

- `AnvilRequests`, the charge that is refused in silence, `SessionServices.cs`, the server.
