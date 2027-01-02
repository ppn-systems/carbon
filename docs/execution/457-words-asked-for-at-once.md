# 457 — Words asked for at once

> **Type:** fix
> **Scope:** `app/Carbon.App.Abstractions/Localization`
> **Depends on:** none. Runs beside every open prompt.
> **Declared paths:**
> - `app/Carbon.App.Abstractions/Localization/**`
> - `tests/desktop/**`

## Context

`LiveRunTests.RunAsync_SixBots_EnterPlayReconnectAndMeasureTheHost` failed once: one of six sign-ins ended with `InvalidOperationException: Operations that change non-concurrent collections must have exclusive access`.

## Findings

- Verified: `Localizer` keeps `_reportedMissing` (`HashSet`) and `_missingKeys` (`Dictionary`) and changes both without a lock in `Missing` and `TryResolve`.
- Verified: `GameText` holds one `Localizer` for the whole process. Words are asked for by receive callbacks, join tasks and the frame.
- Verified: the load bots never load the words, so every key is missing there and the first bots all write at once. `WorldEntry` asks for `auth.entered` outside every catch, so the exception ends the sign-in.
- Suspected: this is the cause of the failure. It was found by reading and has not been reproduced. In the client only a key missing from the language files gets here.

## Tasks

1. Asking for words is safe from any thread, for both collections. A key already known costs no allocation and no wait.
2. Look over the rest of `Localization/` for state that is changed after loading, and fix it in the same way.
3. A test that asks one `Localizer` for many missing keys from many threads at once; each key is reported once and gives the same text every time.

## Constraints

- What is shown for a missing key, and that it is reported once, stay.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] The test of task 3 passes on 20 runs, and fails or throws within 20 runs when the change is reverted. Give both results.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

Run one `dotnet` command at a time.

```bash
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Loading the words in the load bots: it would only hide the fault.
