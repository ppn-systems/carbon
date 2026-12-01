# Prompt #31 — Friend list and Guilds (with guild chat) (ADR-060)

## Findings & Evidence
- Verified: no friends/guild code exists. Persistence: server SQLite/Postgres stores under `server/Carbon.Infrastructure/Persistence/`. Depends on prompt #29 chat (Guild channel + system-line API) — run after #29 is merged.
- Owner spec: Guild/Bang hội + Friend list; actions reachable from player target frame/chat name menu.

> Scope: `docs/adr/ADR-060-friends-guilds.md`, `contracts/`, `server/` (services + persistence migrations), `desktop/` (social panel, target-frame/chat actions), localization, `docs/social.md`, `tests/`.

=== PROMPT START ===
# ROLE
Backend + Client UI Engineer (social systems).
# GOAL
Persistent friend list (with online status) and guilds (create, invite, ranks, kick/leave, disband, guild chat, member list), compact UI.
# TASKS
1. ADR-060 (Accepted): data model, packets, persistence schema/migrations, limits (friends ≤ 100, guild ≤ 50 members, name rules), next free wire version.
2. Friends: request/accept/decline/remove, block integration with chat, online/offline presence ONLY (owner decision: never reveal a friend's location — no world/biome/position), whisper shortcut; rate limit requests.
3. Guilds: create (gold cost from economy, name/tag validation, profanity list), ranks Leader/Officer/Member with permissions, invite (proximity not required) with system-line Accept/Decline, kick, leave, promote/demote, transfer leadership, disband; guild tag above player names (replicated compactly); enable the Guild chat channel from #29.
4. UI: one Social panel (hotkey, tabs Friends | Guild), compact, visual-first; actions added to player target frame and chat name menu; localization en/vi; follow owner UI rule.
5. Tests: persistence round-trip, permission matrix, limits, invite expiry, presence updates, guild chat routing, disband cleanup.
# CONSTRAINTS
Based on master after #29 (verify chat Guild channel exists; else stop and open an issue). Follow carbon-packets, carbon-handlers, csharp-style, testing-style, review-gates, carbon-docs-style. Merge origin/master on conflicts, no force-push. Never ask; never send_message/send_later.
# DEFINITION OF DONE (DOD)
- [ ] ADR-060; friends + guilds end-to-end incl. persistence and guild chat.
- [ ] Named tests pass; build/test Contracts, Server, Host, Desktop slnx (Release) → 0 warnings.
- [ ] Screenshots; commit `[exec/31]`; draft PR `feature/friends-guilds`.
=== PROMPT END ===
