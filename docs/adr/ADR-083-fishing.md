# ADR-083: Câu cá theo vùng nước và giờ, nối với nấu ăn

- **Date**: 2026-12-23
- **Status**: Accepted
- **Scope**: `contracts/Carbon.Contracts.Items/`, `engine/Carbon.Items/`, `engine/Carbon.Economy/`, `server/`, `desktop/`, `resources/config/`, `resources/localization/`
- **Amended by**: [ADR-153](ADR-153-others-see-a-cast.md) (người khác thấy một lượt câu; D2 và D8); 2026-12-27: [ADR-196](ADR-196-mid-and-late-game-fishing.md) (bổ sung cần, cá và món ăn bậc 4–6; D4–D6); [ADR-208](ADR-208-a-fish-that-fights.md) (cuộc giằng co sau cú giật; phương án bị bỏ đầu tiên, D1, D2, D8); [ADR-209](ADR-209-waters-with-a-character.md) (cân nặng, mồi, rác, cá của từng vùng; D4–D7)

## Context

Nước đã có năm tầng sâu ([ADR-032](ADR-032-water-depth-tiers-swimming-diving-and-underwater-life.md)) nhưng chỉ có quái để đánh. Nấu ăn phần lớn dựa vào `raw_meat`. Chủ dự án muốn có cần câu, cá thay đổi theo vùng nước và giờ, và cá dùng để nấu ăn.

## Decision

- **D1 — Vòng chơi.** Người chơi cầm cần, chọn một ô nước trong tầm **6 ô** và có đường nhìn. Server chờ ngẫu nhiên **4–12 giây** rồi báo cá cắn. Người chơi giật cần trong **1,5 giây** thì được cá; giật sớm hoặc trễ thì mất lượt. Di chuyển, đổi ô hotbar, trúng đòn, chết hoặc rời world sẽ hủy lượt.
- **D2 — Server quyết định.** Thời gian chờ và loại cá được quay trên tick bằng khóa bí mật ([ADR-026](ADR-026-server-secret-gameplay-entropy.md)) với domain riêng `GameplayDomain.Fishing`. Client không biết trước thời điểm cắn hay loại cá. Loại cá chỉ được gửi sau khi giật thành công.
- **D3 — Bảng cá chỉ ở server.** `resources/config/fishing.json` chứa loại cá, trọng số, tầng nước, biome và khung giờ, nằm trong `Program.ServerOnlyDocuments`. Có đêm và ngày; tầng `Abyss` không câu được từ bờ nếu ngoài tầm.
- **D4 — Vật phẩm (mã 371–384).** Ba cần câu: gỗ, sắt, tinh thể; cần tốt hơn rút ngắn thời gian chờ và mở cá hiếm. Tám loại cá và hai món mới từ cá; một mã dự phòng. Cần hao độ bền mỗi lần giật thành công và sửa được như công cụ khác.
- **D5 — Nấu ăn (công thức 193–200).** Mỗi loại cá có ít nhất hai công thức, theo quy tắc sẵn có cho mọi nguyên liệu rơi ra. Cá sống ôi như `raw_meat` ([ADR-016](ADR-016-perishable-food-freshness.md)).
- **D6 — Kinh tế.** Bán cá cho vàng mỗi giờ không quá **50 %** mức săn quái cùng cấp, để câu cá không thành cách cày vàng tốt nhất. Có test kiểm mức này.
- **D7 — Túi đầy.** Cá rơi xuống đất với quyền nhặt của người câu, như đồ rơi từ quái ([ADR-019](ADR-019-ground-currency-pickups-and-kill-loot-protection.md)).
- **D8 — Gói tin (`0x40F8–0x40FF`).** C2S `FishingCast` (`0x40F8`: ô nước) và `FishingReel` (`0x40F9`). S2C `FishingStatus` (`0x40FC`: trạng thái, kết quả, mã cá). `WireProtocol.Version` giữ **1** ([ADR-073](ADR-073-pre-release-protocol-version-baseline.md)).
- **D9 — Không lưu trạng thái.** Lượt câu mất khi thoát. Không có migration.

## Alternatives considered

- **Mini-game giữ thanh lực căng.** Bỏ: cần gửi input liên tục hoặc tin client, và khó chơi khi mạng trễ.
- **Client tự quay loại cá.** Bỏ: trái luật server quyết định, lộ tỉ lệ.
- **Dùng lại `waterSpawnTables`.** Bỏ: đó là bảng quái, chỉnh cá sẽ làm lệch quái.

## Consequences

- Có hoạt động nhẹ không cần chiến đấu, và nguồn thức ăn mới.
- Cửa sổ giật 1,5 giây tính ở server, nên người chơi có độ trễ cao có ít thời gian hơn.
