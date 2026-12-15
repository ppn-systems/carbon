# ADR-004: Dual-Transport TCP + Nalix Authenticated UDP (NDP) & Luồng Đăng nhập Online

- **Date**: 2026-11-26
- **Status**: Accepted (D5 online-only boot & external `LoginScene` → `CharacterSelectScene` flow superseded by [ADR-064](ADR-064-offline-singleplayer-and-multiplayer-server-browser.md), [ADR-074](ADR-074-profile-first-skin-and-direct-world-entry.md), and [ADR-075](ADR-075-direct-server-entry-and-in-world-profile-auth.md))
- **Scope**: `server/`, `desktop/`, `tests/desktop/`, `docs/adr/`

## Context

Dồn di chuyển 30Hz (`EntityMoveInput`) và snapshot (`EntityDeltaBatch`) lên một stream duy nhất gây Head-of-Line blocking khi mất gói, trong khi desktop cần chạy thuần online thay cho sandbox offline.

## Decision

- **D1 — Song song kênh vận chuyển trên `Carbon.Host`:** `MapTcp<DefaultProtocol>` (port `57207`, `NoDelay = true`), `MapDatagram<DefaultProtocol>` (port `57208`, NDP trên UDP), và `MapWebSocket<DefaultProtocol>` (`WebSocketPort = 57206`, tắt khi `CARBON_WS_PORT=0`).
- **D2 — Bắt tay mật mã & cấp vé UDP:** TCP thực hiện X25519 ECDH AEAD (`ServerPublicKey` hoặc `AllowTofu` dev) -> `AuthLogin`/`AuthRegister` (`PermissionLevel.USER`) -> `CharacterSelect` -> `CharacterEnterWorld` -> xin single-use UDP ticket qua TCP rồi mở `DatagramSession` với ChaCha20-Poly1305 AEAD + replay window; fallback về TCP nếu UDP bị chặn.
- **D3 — Phân kênh gói tin:**
  - TCP (`TcpSession`, Reliable Ordered): `Auth*`, `Character*`, `Inventory*`, `CraftItem`, `SelectHotbarSlot`, `MapChunk*`, `MapProp*`, `MapStructure*`, `EntitySpawn`, `EntityDespawn`, `InventorySlotChanged`.
  - UDP (`DatagramSession`, `UnreliableSequenced` ch `1`): `EntityMoveInput` (C2S), `EntityDeltaBatch` (S2C).
  - UDP (`DatagramSession`, `ReliableUnordered` ch `0`, `2`): `EntityAttackInput` (C2S ch `0`), `CombatHit` (S2C ch `2`).
- **D4 — `ISessionTransportRegistry`:** Quy đổi `IConnection` (`DatagramConnection` -> `StreamConnectionId`; TCP/WS -> `ConnectionId`) về một mã phiên logic; đóng TCP tự ngắt UDP ghép đôi, rớt UDP không tự kick nhân vật.
- **D5 — Desktop thuần Online:** Xóa chế độ offline; `Program.cs` chạy luồng `LoginScene` -> `CharacterSelectScene` -> `WorldGameplayScene` (`CARBON_AUTO_LOGIN=1` cho kiểm thử/chụp ảnh).
