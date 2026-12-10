# ADR-075: Direct Server Entry & In-World Profile Authentication

- **Date**: 2026-12-10
- **Status**: Accepted
- **Amends**:
  - [ADR-037](ADR-037-account-authentication-and-remember-me.md) (retains remember-me token issuance/sign-in; moves sign-in and registration into an in-world overlay over the world backdrop)
  - [ADR-064](ADR-064-offline-singleplayer-and-multiplayer-server-browser.md) (replaces external `LoginScene` / `RegisterScene` with `ServerJoinScene` directly after `ServerSelectScene`)
  - [ADR-073](ADR-073-pre-release-protocol-version-baseline.md) (`WireProtocol.Version` remains `1` pre-release)
  - [ADR-074](ADR-074-profile-first-skin-and-direct-world-entry.md) (unifies `[profile] character_name` as both multiplayer account username and hero name)

## Context

After ADR-074 allowed players to configure their hero name and skin on the Title Screen, clicking a multiplayer server in `ServerSelectScene` still dropped players onto external `LoginScene` / `RegisterScene` forms requiring them to type a separate account username before entering. Additionally, players using a shared default profile name (such as `adventurer`) could encounter a `name_taken` conflict only *after* registering/logging in.

## Decision

1. **D1 — Unified Profile Identity**:
   - The player's `[profile] character_name` (`2–20` lowercase `a-z0-9`, `CharacterNameRules`) serves as both the multiplayer account username and the character's display name (`AuthService.RegisterAsync` accepts `CharacterNameRules.MinLength..24`).
2. **D2 — Pre-Auth Profile Status Probe (`0x010A` / `0x0113`)**:
   - Add unauthenticated encrypted packet pair `C2S.ProfileStatusRequest` (`0x010A`) / `S2C.ProfileStatusReply` (`0x0113`) protected by IP throttling and rate limiting (`PermissionLevel.NONE`, `[PacketEncryption(true)]`, `[PacketRateLimit(10, 5)]`).
   - Returns `ProfileAvailability` (`Available`, `Registered`, `Online`, `NameTaken`, `InvalidName`, `ProtocolMismatch`, `Locked`) plus public default world spawn metadata (`WorldSeed`, `TileSize`, `Frequency`, `SpawnX`, `SpawnY`). Never leaks private account/inventory state and never evicts an already-online player.
3. **D3 — Direct Server Entry (`ServerJoinScene`) & Inline Conflict Resolution**:
   - `ServerSelectScene` transitions directly into `ServerJoinScene`. `LoginScene`, `RegisterScene`, `LoginForm`, `RegisterForm`, `LoginFocus`, and `RegisterFocus` are retired.
   - If a stored Remember-Me token matches the current profile name, `ServerJoinScene` authenticates and enters `WorldGameplayScene` immediately with zero prompts.
   - Otherwise, `ServerJoinScene` renders a compact floating auth dialog over the live world backdrop (`ShowGlobalTitle = false`):
     - `Available` → password creation form for the profile name (`Register`).
     - `Registered` → password sign-in form (`Login`), plus optional "Continue as `<remembered>`" shortcut if another account is remembered on that server.
     - `Online`, `NameTaken`, `InvalidName`, or concurrent creation `name_taken` → inline Change Name step that saves the updated name to `[profile]` (`UiSettings`) and re-probes immediately.
