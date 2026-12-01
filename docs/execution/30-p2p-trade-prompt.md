# Prompt #30 — Player-to-player trade with request icon, proximity, two-step confirm and rate limit (ADR-059)

## Findings & Evidence
- Verified: only NPC trading exists (`desktop/Carbon.Desktop.Rendering/Hud/Trade/TradeModalWidget.cs`, trader config `resources/config/traders.json`); no P2P trade.
- Verified: target frame exists for monsters only (`desktop/Carbon.Desktop.Rendering/Hud/MonsterTargetWidget.cs`).
- Owner spec: target frame must work for PLAYERS too (multiple targets selectable); on a player target show a small Trade icon → sends a request; the other side gets a small notice placed just ABOVE the minimap/map label area (small, marquee-scroll if text too long, or show it in chat); must be NEAR each other; anti-spam limit on requests per minute; sensible confirm mechanic.

> Scope: `docs/adr/ADR-059-p2p-trade.md`, `contracts/`, `server/` (trade sessions), `desktop/` (target frame for players, request notice, trade window), localization, `docs/trade.md`, `tests/`.

=== PROMPT START ===
# ROLE
Gameplay Systems + Network + UI Engineer (server-authoritative, anti-dupe).
# GOAL
Safe, dupe-proof P2P trading of items and gold between nearby players.
# TASKS
1. ADR-059 (Accepted): state machine Request → Accepted → Open(both edit offers) → Locked(each locks) → Confirmed(both confirm after a 3 s countdown that resets on any change) → Executed / Cancelled; packets; next free WireProtocol version at merge.
2. Server: proximity ≤ 4 tiles at request, accept and execute (cancel if they walk apart); both alive, not in combat (last hit < 5 s), not in another trade/modal; request rate limit (e.g. max 3 requests/min per sender, 1 pending request per target, 30 s cooldown after a decline); request timeout 20 s; atomic swap inside the world tick with inventory-space check, no partial transfers; items locked in offer can't be moved/dropped/sold; enchant/forge/durability data preserved; bound/quest items rejected (if such flag exists); audit log line per trade; gold capped by economy caps.
3. Client: target frame for players (click a player to target; Tab/clicks cycle targets; multi-target list shown compactly) with small icons [Trade] (and placeholders for Whisper/Friend/Guild when those prompts land); incoming request notice: small toast directly above the minimap, Accept/Decline buttons, marquee for long names, also mirrored as a clickable system line in chat if prompt #29 exists (feature-detect); trade window: two offer grids, gold fields, Lock/Confirm with countdown, item tooltips incl. enchants; visual-only status (owner UI rule: no explanatory sentences).
4. Localization en/vi; SFX hooks if audio (prompt #28) exists.
5. Tests: proximity gate at each stage, rate limit/cooldown, timeout, change-resets-confirm, atomic swap with full inventory → cancel w/o loss, locked item cannot move, disconnect mid-trade → rollback, gold caps, no dupes under concurrent commands (property test).
# CONSTRAINTS
Follow carbon-packets, carbon-handlers, carbon-network, performance-aot, csharp-style, testing-style, review-gates, carbon-docs-style. Concurrent #29 chat also bumps wire — merge origin/master, take next free version, no force-push. Never ask; never send_message/send_later.
# DEFINITION OF DONE (DOD)
- [ ] ADR-059; server sessions; player target frame + Trade icon; request toast above minimap; trade window.
- [ ] Named tests pass; build/test Contracts, Server, Host, Desktop slnx (Release) → 0 warnings.
- [ ] Screenshots (request toast, trade window); commit `[exec/30]`; draft PR `feature/p2p-trade`.
=== PROMPT END ===
