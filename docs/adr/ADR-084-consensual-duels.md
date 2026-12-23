# ADR-084: Đấu tay đôi có đồng ý, không mất gì khi thua

- **Date**: 2026-12-23
- **Status**: Accepted
- **Amended by**: [ADR-090](ADR-090-duel-damage-factor.md) (D6: hệ số sát thương 0,17)
- **Amends**: [ADR-031](ADR-031-player-death-state-respawn-and-gold-drop.md) D8 (chỉ riêng đấu tay đôi: không rơi vàng)
- **Scope**: `contracts/Carbon.Contracts.Entities/`, `server/`, `desktop/`, `resources/localization/`

## Context

Người chơi chưa thể đánh nhau: `CombatService` chỉ xử lý đòn của người chơi lên quái. Chủ dự án muốn có thách đấu cần hai bên đồng ý, người thua không mất vàng hay đồ. ADR-031 D8 nói PvP về sau dùng cùng công thức rơi vàng, nên cần một ngoại lệ.

## Decision

- **D1 — Lời mời.** Thách đấu từ khung mục tiêu người chơi hoặc `/duel tên`. Hai người cách nhau tối đa **4 ô**, lời mời sống **20 giây**, tối đa 3 lời mời mỗi phút. Chặn khi một bên đang giao dịch, đang chiến đấu, đã chết, hoặc đã chặn bên kia.
- **D2 — Nơi đấu.** Chỉ ở overworld và hang động. Skyhaven là vùng an toàn, không đấu.
- **D3 — Trận đấu.** Đếm ngược **3 giây**, sân tròn bán kính **12 ô** quanh điểm giữa hai người, tối đa **3 phút**. Hết giờ là hòa. Ra khỏi sân quá **5 giây**, ngắt kết nối hoặc đầu hàng là thua.
- **D4 — Không ai chết.** Đòn kết liễu dừng ở **1 HP** và kết thúc trận. Đường chết của ADR-031 không chạy: không rơi vàng, không về sanctuary.
- **D5 — Khôi phục.** Khi trận kết thúc vì bất kỳ lý do nào, máu, mana, thể lực và hiệu ứng của hai người trở về như trước trận. Trạng thái trong trận không bao giờ được lưu xuống database.
- **D6 — Sát thương.** Dùng chung chỉ số và giáp như với quái, nhân thêm **0,35**. Theo báo cáo cân bằng, không giảm thì nhiều trận chỉ kéo dài khoảng 5 giây; hệ số này nhắm khoảng 15 giây giữa hai người ngang nhau.
- **D7 — Không hao tổn, không phần thưởng.** Không mòn vũ khí và giáp, không SM, TN, vàng hay điểm truy nã. Không dùng được vật phẩm tiêu hao và không nhặt đồ trong trận.
- **D8 — Cô lập.** Đòn trong trận chỉ trúng đối thủ, người ngoài không trúng và không can thiệp được. Quái đánh trúng một trong hai người thì trận bị hủy, không tính thắng thua.
- **D9 — Gói tin.** C2S `DuelCommand` (`0x120B`: Invite, Accept, Decline, Forfeit; id mục tiêu). S2C `DuelStatus` (`0x123D`: trạng thái, đối thủ, tâm sân, thời gian còn lại, kết quả). `WireProtocol.Version` giữ **1**.
- **D10 — Không lưu lịch sử.** Không có migration và không có bảng xếp hạng.

## Alternatives considered

- **PvP tự do hoặc theo vùng.** Bỏ: cần hệ thống trừng phạt và chống quấy rối riêng.
- **Cược vàng.** Bỏ: trái yêu cầu không mất gì, và mở đường chuyển vàng trá hình.
- **Đưa hai người vào world riêng.** Bỏ: thêm chuyển vùng và mất khán giả, trong khi sân tròn đã đủ.

## Consequences

- Đường sát thương người với người là mới, và phải giữ ngân sách không cấp phát trên tick.
- Kỹ năng thiết kế cho quái có thể lệch khi đấu người. Hệ số D6 là chỗ chỉnh duy nhất.
