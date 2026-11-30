# ADR-030: Khởi đầu không nghề, tay trắng

- **Date**: 2026-11-27
- **Status**: Accepted
- **Scope**: `contracts/Carbon.Contracts.Identity`, `contracts/Carbon.Contracts.Common`, `server/Carbon.Application`, `server/Carbon.Handlers`, `desktop/Carbon.Desktop`, `resources/localization`
- **Amends**: [ADR-008](ADR-008-standardized-nine-slice-ui-ranged-combat-and-station-forging.md) mục 2 (`CharacterCreate.StartingClass`).
- **Depends on**: survival bootstrap (`SpawnClearingStage`, tay không đấm được cây bậc 1, đá/cành/sợi quanh điểm xuất phát).

## Context

Chủ dự án yêu cầu bỏ chọn nghề (Vanguard/Ranger/Arcanist) khi tạo nhân vật: mọi nhân vật mới bắt đầu với hai bàn tay trắng và tự chặt cây, thu nhặt, chế đồ. Trước đây `CharacterCreate` mang `StartingClass`, `AuthService.CreateCharacterAsync` cấp bộ đồ khởi đầu theo nghề qua `StarterGameCatalog.GrantStarterLoadout`, còn chỉ số và cổng kỹ năng thực tế không phụ thuộc vào nghề ở nhân vật mới.

## Decision

- **D2 — `HeroArchetypeClass.None = 255`**: Mọi nhân vật mới lưu `Class = None`. Cột `class_id` (SQLite `INTEGER`, PostgreSQL `SMALLINT`) đã chứa được 255 nên không cần migration.
- **D3 — Túi rỗng**: Nhân vật mới có túi, hotbar, trang bị trống và 0 vàng. Khi blob túi hỏng, `CharacterPersistence.LoadInventory` chỉ cấp đồ nghề nếu nhân vật có nghề cũ; nhân vật `None` giữ túi rỗng. Cờ Debug (`CARBON_DEBUG_STARTER_ITEMS`, `CARBON_DEBUG_FORGE_KIT`, `CARBON_DEBUG_WORN_GEAR`) giữ nguyên.
- **D4 — Giữ nhân vật cũ**: Nhân vật `Class` 0..2 giữ nguyên nghề và đồ; nhân vật `None` hiển thị `"SURVIVOR"`.
- **D5 — Kỹ năng**: Giữ nguyên `SkillCatalog.CanCharacterAccessSkill`; nhân vật `None` chỉ mở kỹ năng qua mask đã học (cơ chế mở mới tách ADR riêng nếu cần).
- **D6 — Creator**: Bỏ thẻ chọn nghề, hiển thị thẻ `"FRESH START"` (`[character_creator]` trong `en.ini`/`vi.ini`), mô hình xem trước không vũ khí/giáp; xóa key `character.starting_class`, `character.class_hint.*`.

## Wire & Config

- **D1 — Wire**: Bỏ `StartingClass` khỏi `CharacterCreate` (chỉ còn `CharacterName` `[0]`, `AppearancePreset` `[1]`); `CharacterCreate.Deserialize` trả về `null` nếu còn byte thừa.
- `WireProtocol.Version` tăng từ `1` lên `2`; client cũ bị từ chối với `AuthStatus.ProtocolMismatch`.
