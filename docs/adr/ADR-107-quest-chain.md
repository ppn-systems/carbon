# ADR-107: Chuỗi nhiệm vụ

- **Date**: 2026-12-23
- **Status**: Accepted
- **Builds on**: [ADR-077](ADR-077-dungeon-lighting-boss-crypts-alchemy-bounties-and-waystones.md), [ADR-079](ADR-079-codex-bestiary-and-cosmetic-wardrobe.md)
- **Amended by**: [ADR-121](ADR-121-quest-chapters-6-to-10.md) (D1, D3, D5, D7, D8); [ADR-223](ADR-223-a-story-with-a-reason.md) (Proposed: D1, D3, D4, D7, D8)
- **Scope**: `contracts/`, `engine/`, `server/`, `desktop/`, `resources/`

## Context

Người mới vào game không được dẫn đi đâu; chỉ có bảng truy nã hằng ngày. Chủ dự án chọn làm và giao cho phiên điều phối quyết chi tiết.

## Decision

- **D1 — Một chuỗi chính.** **5 chương, 25 nhiệm vụ**, làm lần lượt: sống sót đêm đầu, dựng nhà và rèn đồ, khám phá và làng, hang động và thuốc, trùm đầu tiên. Cốt truyện ngắn, mỗi nhiệm vụ không quá 3 câu thoại.
- **D2 — Người giao.** NPC `elder` (mã **215**) ở Skyhaven và người trong làng có sẵn. Nhiệm vụ đầu tự nhận khi vào game; các nhiệm vụ sau nhận và trả ngay trong sổ, trừ nhiệm vụ yêu cầu gặp NPC.
- **D3 — Loại mục tiêu.** Hạ quái, thu thập, chế tạo, xây, ngủ, tới biome, nói chuyện, câu cá, cường hóa, đạt cảnh giới, hạ trùm. Tiến độ tính từ các sự kiện server đã có, chỉ sau khi nhận; việc đã xong từ trước (cảnh giới, biome, công trình) tính ngay.
- **D4 — Dữ liệu.** `resources/config/quests.json` đồng bộ cho client, chữ nằm trong file ngôn ngữ (`vi`, `en`). Thêm nhiệm vụ không cần sửa code.
- **D5 — Thưởng.** Cả chuỗi bằng khoảng **3 giờ** săn quái ở cấp của từng chương: vàng (`CurrencyReason.Quest = 29`), TN, đồ dùng. Không có đồ mạnh hơn đồ chế tạo cùng lúc.
- **D6 — Trên màn hình.** Một dòng theo dõi mục tiêu, tắt được; sổ nhiệm vụ phím `L`; dấu trên bản đồ khi mục tiêu có chỗ cố định.
- **D7 — Gói tin.** C2S `QuestCommand` (`0x408C`: nhận, trả, theo dõi). S2C `QuestStatus` (`0x408D`). `WireProtocol.Version` giữ **1**.
- **D8 — Lưu trữ (migration `0043_character_quests`).** Nhiệm vụ hiện tại, tiến độ, số đã xong. Nhân vật cũ bắt đầu từ đầu chuỗi.

## Alternatives considered

- **Nhiều nhánh.** Hoãn: một chuỗi hay trước đã.
- **Nhiệm vụ sinh tự động.** Bỏ: bảng truy nã đã làm việc đó.

## Consequences

- Đổi tên hay xóa một món đồ, quái, công trình dùng trong nhiệm vụ phải bị test chặn.
