# ADR-037: Login Flow and Remember-Me Tokens

- **Date**: 2026-11-27
- **Status**: Accepted (D1–D4 remember-me token protocol active; D5 external `LoginScene` / `RegisterScene` screens superseded by [ADR-074](ADR-074-profile-first-skin-and-direct-world-entry.md) and [ADR-075](ADR-075-direct-server-entry-and-in-world-profile-auth.md))
- **Scope**: `contracts/Carbon.Contracts.Items`, `server/`, `desktop/`, `resources/client/servers.ini`, `resources/localization/`, `tests/`

## Context

Previously, `LoginScene` combined Sign-In and Create-Account tabs with a raw `host:port` box, kept credentials only in memory for reconnects, and had no start screen or remember-me flow. The owner requested separate Start, Login, Register, and Server screens with a secure "Remember me" option that never stores passwords on disk.

## Decision

- **D1 — Server-issued remember-me tokens**: 32 CSPRNG bytes handled as `Nalix.Abstractions.Primitives.Bytes32` (constant-time `==`, wiped via `Bytes32.Wipe`/`Zero`). Server stores only `SHA-256(token)` with a 30-day lifetime (`AuthService.RememberTokenLifetime`) and max 10 tokens per account (`MaxRememberTokensPerAccount`, evicting oldest).
- **D3, D4, D6 — Client token store & logout**: `FileRememberedAccountStore` persists username, server host/port, hex `Bytes32` token, and expiry (never the password) to `%LOCALAPPDATA%/Carbon/account.ini` (`~/.local/share/Carbon/account.ini` mode `0600`; override `CARBON_ACCOUNT_FILE`). Logout (Start, Character, or in-game) deletes the local file and sends `RememberTokenRevoke`; logging in without "Remember me" forgets any prior token. Session reconnects reuse the in-memory token via `TokenSignInRequest`.
- **D5, D7 — Separate `MenuScene` screens (`[login]` locale)**:
  - `StartScene`: shows Continue (`TokenSignInRequest`; forgets token on `InvalidCredentials`), Log out, and Server when remembered; otherwise Login, Register, and Server.
  - `LoginScene`: username, masked password, Remember me checkbox, Login, Back (Tab order + Enter/Space).
  - `RegisterScene`: username (`3..24` `[A-Za-z0-9_]`), password (`6..128`), confirm password, Register, Back.
  - `ServerSelectScene`: friendly names from `resources/client/servers.ini` (custom address box gated by `CARBON_DEV_SERVERS=1`).
  - `CARBON_AUTO_LOGIN=1`, `CARBON_CAPTURE_SCENE`, and `CARBON_UI_PREVIEW=signed-in` remain supported.

## Wire & Persistence

- **D2 — Opcodes (`0x40A0–0x40A3`, `0x40A4–0x40A7` free, `WireProtocol.Version` unchanged)**:
  - `0x40A0` C2S `RememberTokenRequest` (`USER`): issues token.
  - `0x40A1` S2C `RememberTokenResult`: `Status` (`OpStatus`), `Token` (`Bytes32`), `ExpiresAtUnixSeconds`.
  - `0x40A2` C2S `TokenSignInRequest` (`NONE`): `Token`, `ClientProtocolVersion`; replies `AuthResult` (`InvalidCredentials`, `Locked`, `ProtocolMismatch`, or `Ok` + config manifest).
  - `0x40A3` C2S `RememberTokenRevoke` (`NONE`): `Token`; deletes hash and always replies `Ok`.
- **Persistence**: Migration `0020_remember_tokens` (SQLite & PostgreSQL) adds `remember_tokens(token_hash PK, account_id FK cascade, created_at_utc, expires_at_utc)`. `IAccountStore` adds `FindByIdAsync`.
