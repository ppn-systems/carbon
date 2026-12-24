# 113 — Close the portal hole and protect sign-in

> **Type:** fix
> **Scope:** `server`
> **Depends on:** none
> **ADR:** none
> **Declared paths:**
> - `server/Carbon.Application/World/**`
> - `server/Carbon.Application/Identity/**`
> - `server/Carbon.Handlers/**`
> - `server/Carbon.Host/**`
> - `tests/**`
> - `docs/**`
> - `resources/localization/**`

## Context

Any client can change worlds from anywhere, lock a known name out, and use up the password hashing.

Found by reading master `13dc7997`; nothing was run. More than twenty prompts run at the same time as this one: keep edits narrow, add to shared lists instead of reordering them, and merge `origin/master` before the last gate. An opcode, a schema version, a goal kind or another number that a merged prompt took first moves to the next free one on your branch.

## Findings

- **PortalInteract never checks that a portal exists: teleport between overworld and town from anywhere.** Verified by reading: WorldDirectory.cs and :744 check only IsNearPortalTile, which (AuthoritativeWorld.cs) measures the distance to the client-supplied tile. Only Dungeon transitions also resolve a real cave site. TrySnapshotAndLeaveForTransfer has no death or combat check, and Admit revives a record with health <= 0 at spawn. The handler (MapHandlers.cs) adds no guard. The reported fix is wrong for the overworld: the real balloon is placed by FindFlatBalloonPad (SkyhavenLayout.cs, first flat pad at radius 4 or more, starting at offset -4,-4), not at the worlds.json spawn+4 tile. Matching the template tile would reject real players.
  Fix to start from: For a packet-driven non-cave transfer, require source.TryValidateStructureAccess(connectionId, x, y, StructureKind.AirshipBalloon, out _) (AuthoritativeWorld.Features.cs). The server materializes both balloons (AuthoritativeWorld.cs). Also restrict the target to the source template's Portals targetWorldId, and refuse a dead player. Apply both only when requirePortalTile is set, so respawn and admin transfers still work. WorldDirectoryTransferTests.cs assumes spawn+4 and must use the real balloon tile.
- **Anyone can lock another player out of password sign-in by knowing their name.** Verified by reading: AuthService.cs refuses a locked account before hashing, and LoginRateLimiter counts by account id only (5 failures per 5 minutes; 20 per address). The name is the character name (ADR-075:18). AuthServiceLoginThrottlingTests.cs asserts the account lock, but with a null address, and I found no ADR that requires a lock across addresses. Partial mitigation: remember-token sign-in (LoginWithRememberTokenAsync) does not consult the limiter, so only password sign-in is blocked.
  Fix to start from: Key the 5-failure limit on (account id, address), treating a null address as one bucket. Keep a higher account-wide ceiling and the per-address limit, and clear the pair on success.
- **Registration has no per-address limit and shares the password-hashing queue with sign-in.** Verified by reading: AuthService.cs takes no client address and never uses _throttle, and it hashes before TryCreateAsync, so a taken name still costs a hash. _hashGate (:46, half the cores) is shared with login. IdentityHandlers.cs has only PacketRateLimit(5,5) and a 10 s timeout. Startup.cs sets connection guard limits, but none for registration. Unverified: whether Nalix limits connections or packet rate per address by default, because its source is not in the repository.
  Fix to start from: Pass the client address into RegisterAsync and apply a per-address registration budget before hashing. Check that the username exists before hashing. Singleplayer already returns early, so no loopback exemption is needed.
- **Trade requests get through the block list.** Verified by reading: PlayerTradeService.RequestLocked and CheckPair have no block check. ChatService.Offer, which mirrors the request in chat, has none either, and no desktop trade code filters blocked names. Duels, parties, friends and guilds all check IsBlocking (PartyService.cs, FriendCommands.cs, GuildCommands.cs). docs/social.md says blocked players' requests never reach you. Rate and decline limits only bound the repetition.
  Fix to start from: Inject Func<IChatBlockList?> as DuelService does (AuthoritativeWorld.cs), and refuse in RequestLocked with the neutral Busy when the target blocks the requester (either direction, as parties do). A recheck on accept is optional.

## Tasks

1. Fix every finding at its cause. If one turns out wrong, prove it in the PR with path and line instead.
2. Update the documents that describe the changed behaviour, and both languages for each new text.

## Constraints

- No path, field or fallback stays for older versions, saves or configs.
- Server-only data (drop rates, spawn tables, the gameplay secret) never reaches a client.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (composition, a caller, a double, an allowlist) is allowed and listed in the PR; anything larger is a blocker issue.

## Definition of done

- [ ] Each finding has a test that fails without its fix, or a proof that it cannot happen.
- [ ] The PR lists what differs from this prompt and what was not run.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Password change and reports (prompt 137).
