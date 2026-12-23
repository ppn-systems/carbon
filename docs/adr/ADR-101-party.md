# ADR-101: Tổ đội

- **Date**: 2026-12-23
- **Status**: Accepted
- **Amends**: [ADR-019](ADR-019-ground-currency-pickups-and-kill-loot-protection.md) D3
- **Builds on**: [ADR-080](ADR-080-power-potential-progression-and-timed-skill-mastery.md)
- **Scope**: `contracts/Carbon.Contracts.Social/`, `engine/`, `server/`, `desktop/`

## Context

Đánh chung hiện thiệt cho người không hạ đòn cuối: đồ rơi giữ cho người hạ quái 60 giây. Chủ dự án chọn làm và giao cho phiên điều phối quyết chi tiết.

## Decision

- **D1 — Nhóm.** Tối đa **5** người, một trưởng nhóm. Mời theo tên, từ danh sách bạn, bang hoặc khung mục tiêu; lời mời hết hạn sau **60 giây**. Trưởng nhóm mời, đuổi, nhường quyền, giải tán; trưởng nhóm rời thì người vào sớm nhất lên thay. Người đã chặn nhau không mời được nhau.
- **D2 — Mất kết nối.** Giữ chỗ **5 phút**. Nhóm chỉ ở trong bộ nhớ; server khởi động lại thì nhóm tan. Nhóm sống xuyên qua các world.
- **D3 — Gần nhau.** Chỉ chia với thành viên cùng world, còn sống và cách con quái dưới **40 ô** lúc nó chết.
- **D4 — SM và TN.** Mỗi đòn và cú hạ được gộp rồi chia đều cho `n` người ở gần, tổng nhân `1 + 0,1 × (n − 1)`. Mỗi người áp `stageDifference` của chính mình. Để chống kéo cấp, quái cao hơn cấp tương đương của một người quá **10** thì phần của người đó tính như quái cao hơn đúng 10.
- **D5 — Vàng và đồ.** Vàng rơi được chia đều khi nhặt, phần lẻ cho người nhặt (`CurrencyReason.PartyShare = 31`). Mỗi món đồ được gán lần lượt cho từng người ở gần và giữ riêng 60 giây như ADR-019. Tỉ lệ rơi không đổi.
- **D6 — Truy nã và sách quái.** Cú hạ tính cho mọi thành viên ở gần. Bộ đếm kim cương bảo hiểm chỉ tính cho người hạ.
- **D7 — Khung nhóm.** Máu, mana, cảnh giới, khoảng cách, world và trạng thái chết của từng người, cập nhật tối đa **2 lần mỗi giây** và chỉ khi đổi. Thành viên hiện trên bản đồ. Có kênh chat nhóm `/p`.
- **D8 — Gói tin.** C2S `PartyCommand` (`0x500A`). S2C `PartyStatus` (`0x5020`: danh sách) và `PartyVitals` (`0x5021`: chỉ số). `WireProtocol.Version` giữ **1**.

## Alternatives considered

- **Lưu nhóm vào database.** Bỏ: nhóm là chuyện của một buổi chơi.
- **Đổ xúc xắc cho từng món.** Hoãn: cần thêm màn hình; chia lần lượt đã công bằng.

## Consequences

- Một mình đánh vẫn như cũ, không đổi con số nào.
- Tính năng sau (hầm ngục nhóm) dựa vào danh sách nhóm này.
