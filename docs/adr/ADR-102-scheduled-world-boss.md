# ADR-102: Trùm thế giới theo giờ

- **Date**: 2026-12-23
- **Status**: Accepted
- **Builds on**: [ADR-026](ADR-026-server-secret-gameplay-entropy.md), [ADR-048](ADR-048-race-skills-visual-evolution-and-elite-tiers.md)
- **Scope**: `contracts/`, `engine/`, `server/`, `desktop/`, `resources/`
- **Amended by**: [ADR-201](ADR-201-a-horn-for-the-world-boss.md) (D1, D3)

## Context

Mười trùm đang nằm rải rác theo hang; người chơi hiếm khi cùng gặp một con. Chủ dự án chọn làm và giao cho phiên điều phối quyết chi tiết.

## Decision

- **D1 — Lịch.** Cứ **2 giờ** một lần (giờ chẵn UTC) một trùm mặt đất xuất hiện ở Overworld. Báo trước **10 phút** cho cả server kèm vị trí trên bản đồ. Loài và chỗ chọn bằng khóa bí mật, không trùng loài lần trước.
- **D2 — Chỗ.** Trên cạn, cách điểm hồi sinh của Overworld 80–400 ô, ngoài vùng an toàn làng, cách công trình của người chơi ít nhất **30 ô**. Không tìm được chỗ thì bỏ lượt và ghi log.
- **D3 — Sức mạnh.** Cấp là trung vị cấp tương đương của người đang online ở Overworld, trong khoảng 10–100. Máu gốc của trùm hang × **3**, thêm × 0,6 cho mỗi người tham gia sau người đầu, tối đa 30 người; khi có người mới vào thì giữ nguyên tỉ lệ máu còn lại.
- **D4 — Thời hạn.** **20 phút**. Hết giờ thì trùm bỏ đi, không thưởng.
- **D5 — Ai được thưởng.** Người gây ít nhất **1 %** máu tối đa của trùm, hoặc đánh trúng ít nhất 10 đòn và ở trong 30 ô ít nhất 60 giây. Không cần vào nhóm.
- **D6 — Thưởng.** Mỗi người một phần riêng, giá trị khoảng **15 phút** săn quái theo cấp của chính người đó: vàng (`CurrencyReason.WorldBoss = 27`), nguyên liệu, cơ hội vật liệu riêng của trùm. Vào túi; túi đầy thì rơi dưới chân và giữ riêng. Người vừa ngắt kết nối nhận khi quay lại trong 5 phút. Mỗi lượt một lần. Trùm theo giờ không rơi đồ thường và không cho SM quá phần thưởng thường của một trùm hang.
- **D7 — Không phá nhà.** Trùm theo giờ không đánh công trình và bị kéo về nếu đi quá 40 ô.
- **D8 — Khởi động lại.** Lượt đang diễn ra bị hủy, lượt sau đúng giờ. Không lưu gì.
- **D9 — Gói tin.** S2C `WorldBossStatus` (`0x1137`: giai đoạn, loài, vị trí, thời gian, phần đóng góp của mình, kết quả). Trùm là thực thể thường. `resources/config/world_boss.json` nằm trong `Program.ServerOnlyDocuments`. `WireProtocol.Version` giữ **1**.

## Alternatives considered

- **Thưởng theo thứ hạng sát thương.** Bỏ: người mới sẽ không tới.
- **Lưu lượt đang đánh.** Bỏ: hai giờ sau lại có lượt khác.

## Consequences

- Nhiều người đứng cùng chỗ là ca nặng nhất cho tick và gói tin; phải đo với 50 người.
