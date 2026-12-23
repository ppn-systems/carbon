# 33 — Tell the player at once when the server rejects a request

> **Type:** feat
> **Scope:** `desktop/networking`
> **Depends on:** 32 (Nalix 14.4.5)
> **Declared paths:**
> - `desktop/Carbon.Desktop.Networking/**`
> - `desktop/Carbon.Desktop.Hud/**`
> - `resources/localization/*.ini`
> - `tests/desktop/Carbon.Desktop.Tests/**`

## Context

Server handlers carry `PacketRateLimit`. When a limit is hit, the handler does not run and Nalix sends a `FAIL` directive instead of a reply. The client ignores it, waits 3 to 5 seconds for the timeout, and then shows a generic failure or nothing.

## Findings

- Verified in the documentation of `Nalix.SDK` 14.4.5: `RequestOptions.WithFailOnDirective(true)` makes `RequestAsync` throw `RequestRejectedException` at once, with `Reason`, `Action`, `RetryAfter` and `IsRetryable`. It is off by default. `RetryOnRejection` resends and is safe only for idempotent requests.
- Verified: `RequestAsync` is called in `LuckyWheelSession`, `RepairSession`, `TraderSession`, `ForgeSession`, `MultiplayerSession.Auth`, `MultiplayerSession.Death` and `MultiplayerSession.Packets`. Each builds its own `RequestOptions`.
- Verified: a timeout ends differently per caller. `ForgeSession` swallows it and shows nothing, `LuckyWheelSession` reports `InvalidRequest`, `RepairSession` and `TraderSession` report `OpStatus.Invalid`, and sign-in tears the transports down and reports a connection failure.
- Verified: `OpStatus.RateLimited` exists, and `en.ini` has rate-limit texts for player trade, chat and commands only.
- Suspected: `StreamAsync` ignores the option. Confirm before you decide about config, asset, roster and chunk streams.

## Tasks

1. Every `RequestAsync` call made for a player action fails as soon as the server rejects it.
2. The player sees a localized message that the request was refused because it came too fast, through the notice that the feature already uses. A rejection for another reason gets the feature's existing failure text.
3. A rejected sign-in, registration or profile check says so. It does not claim that the server is unreachable.
4. Tests: a rejection ends the request well before its timeout and yields the rate-limit message, for one commerce session, for `ForgeSession` and for sign-in. A plain timeout behaves as before.

## Constraints

- Never resend automatically. Spins, forging, enchanting, trades and repairs spend items.
- Wrong result to avoid: a pending flag that stays set after a rejection, which locks the window until the player reconnects.
- Automatic reconnect keeps its present rules: a rejection is not a wrong password and must not sign the player out.
- Every locale file gets the new keys.
- No server or contract change.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] The tests of task 4 pass, and fail when the change is reverted.
- [ ] `git grep -n "WithRetryOnRejection" -- desktop` prints nothing.
- [ ] The PR lists each `RequestAsync` caller and what the player now sees.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- The limits themselves, and requests that are sent without waiting for a reply.
