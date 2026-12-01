# Prompt #29 — Chat system: World / Nearby / Whisper / System / Guild channels, bottom-left translucent panel (ADR-058)

## Findings & Evidence
- Verified: no chat exists (grep for chat/whisper over contracts/server/desktop finds nothing relevant). HUD widgets live in `desktop/Carbon.Desktop.Rendering/Hud/`; minimap in `Hud/Minimap/`; target frame `Hud/MonsterTargetWidget.cs`. Wire at `contracts/Carbon.Contracts.Common/WireProtocol.cs` (Version line); latest ADR ADR-057 (audio, in flight).
- Owner spec: panel at BOTTOM-LEFT, always visible, continuously scrolling, tabs to switch channel, translucent (fade when idle), long text must not break layout. System notices (e.g. trade requests from prompt #30) may appear in chat.

> Scope: `docs/adr/ADR-058-chat.md`, `contracts/` (chat packets), `server/` (chat service, rate limit, routing, persistence of mutes/blocks only), `desktop/` (chat widget, input), localization, `docs/chat.md`, `tests/`.

=== PROMPT START ===
# ROLE
Network + Client UI Engineer.
# GOAL
A robust MMO chat: channels World, Nearby (AoI radius), Whisper (by character name), Guild (hook for prompt #31; ships disabled until guilds exist), System (server notices, trade/friend/guild events). Bottom-left translucent panel with tabs (All, World, Nearby, Whisper, Guild, System), auto-fade when idle, scrollback, unread badges.
# TASKS
1. ADR-058 (Accepted): packets (C2S `ChatSend{channel,targetName?,text}`, S2C `ChatMessage{channel,senderId,senderName,text,serverTick}`, S2C `SystemNotice{kind,args}` for localized system lines), opcode block, bump WireProtocol to the next free version at merge time.
2. Server: validate length (≤160 chars), strip control chars, per-player rate limit (token bucket e.g. 5 msgs/10 s World 1 msg/5 s) with mute escalation, Nearby via AoI grid, Whisper by online name (offline → system reply), block list (`/block`), simple profanity mask list (data file). Pooled packets; world tick-safe.
3. Client: chat widget bottom-left (respect HUD layout, never overlap hotbar/vitals); translucent background that fades after N s idle and returns on hover/new message/Enter; tabs with unread counts; channel colours; Enter to type, `/w name`, `/g`, `/n`, `/world`, Esc to cancel; long lines wrap inside the panel (no overflow), name clickable → context menu (Whisper, Trade [prompt #30], Add Friend/Invite to Guild [prompt #31] — hidden until those exist); IME/Unicode Vietnamese input works.
4. System lines for: level up, boss spawned nearby, server announcements, and an API other features can call (trade/friend/guild invites with clickable Accept/Decline).
5. Localization en/vi; owner UI rule: no explanatory sentences in chrome.
6. Tests: rate limit, length/control-char validation, Nearby radius, whisper offline, block list, packet round-trip, widget layout never overlaps hotbar at common resolutions, text wrap.
# CONSTRAINTS
Zero-alloc on hot paths where possible (pooled packets, ring buffer scrollback). Follow carbon-packets, carbon-handlers, carbon-network, csharp-style, testing-style, review-gates, carbon-docs-style. Concurrent prompts #28 audio, #30 P2P trade (also bumps wire): merge origin/master on conflicts and take the next free version, no force-push. Never ask; never send_message/send_later.
# DEFINITION OF DONE (DOD)
- [ ] ADR-058, packets, server service, widget, commands, system-line API.
- [ ] Named tests pass; build/test Contracts, Server, Host, Desktop slnx (Release) → 0 warnings.
- [ ] Screenshot of the chat panel (idle-faded and active); commit `[exec/29]`; draft PR `feature/chat`.
=== PROMPT END ===
