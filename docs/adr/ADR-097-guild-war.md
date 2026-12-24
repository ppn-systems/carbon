# ADR-097: Bang chiến có hẹn

- **Date**: 2026-12-23
- **Status**: Accepted
- **Builds on**: [ADR-084](ADR-084-consensual-duels.md), [ADR-085](ADR-085-guild-vault-and-levels.md), [ADR-090](ADR-090-duel-damage-factor.md)
- **Scope**: `contracts/Carbon.Contracts.Social/`, `engine/`, `server/`, `desktop/`, `resources/`

## Context

Bang hội có kho và cấp nhưng chưa có hoạt động đối đầu. Chủ dự án chọn làm bang chiến và giao cho phiên điều phối quyết chi tiết.

## Decision

- **D1 — Thách đấu có đồng ý.** Trưởng hoặc phó bang thách một bang khác đang có người online. Bên kia có **5 phút** để nhận. Hai bên có 5 phút để thành viên ghi danh.
  Trước khi được trả lời, bên thách được rút lại lời thách. Sau khi lời thách bị từ chối, bị rút lại hoặc hết hạn, hai bang đó không thách nhau được trong **10 phút** (chỉ giữ trong bộ nhớ).
- **D2 — Quân số.** Từ **3** đến **10** người mỗi bên; bên đông hơn chỉ được nhiều hơn 1 người. Phải vào bang trước đó 24 giờ. Người ghi danh đang bận lúc đưa vào trận được bỏ qua để người kế tiếp vào thay; ai không được vào đều được báo một lần.
- **D3 — Chiến trường.** World `warfield` riêng, một bản đồ đối xứng có ba cờ, tối đa **4** trận cùng lúc ở bốn khu tách nhau.
- **D4 — Tính điểm.** Trận dài **15 phút**. Mỗi cờ đang giữ cho 1 điểm mỗi 5 giây, mỗi lần hạ gục cho 5 điểm. Chạm **600** điểm trước thì thắng; hết giờ thì bên nhiều điểm hơn thắng. Khi một bên không còn ai trên sân, sau **30 giây** bên còn lại thắng với danh vọng của một trận thắng thường, bất kể điểm số; người rớt kết nối quay lại kịp thì dừng đếm ngược. Cả hai bên đều trống thì hủy trận.
- **D5 — Không mất gì.** Luật của đấu tay đôi áp dụng cho cả trận: không ai chết, không mòn đồ, không vật phẩm tiêu hao, khôi phục trạng thái khi rời trận, và trạng thái trong trận không bao giờ được lưu. Bị hạ gục thì về chỗ xuất phát sau **10 giây**.
- **D6 — Sát thương.** Hệ số **0,17** của ADR-090. Đồng đội không trúng đòn của nhau.
- **D7 — Phần thưởng.** Chỉ có điểm danh vọng bang: thắng +20, thua +5, tối đa 3 trận tính điểm mỗi ngày và một lần mỗi ngày với cùng một đối thủ. Danh vọng hiện trong danh bạ bang. Không vàng, không đồ.
- **D8 — Gói tin.** C2S `GuildWarCommand` (`0x5009`: thách, nhận, từ chối, ghi danh, rời). S2C `GuildWarStatus` (`0x501E`: giai đoạn, điểm, cờ, thời gian, kết quả). `WireProtocol.Version` giữ **1**.
- **D9 — Lưu trữ (migration `0038_guild_war`).** Danh vọng trên `guilds`, bảng `guild_war_results` để tính giới hạn ngày. Trận đang diễn ra không lưu; server khởi động lại thì trận bị hủy, không tính điểm.

## Alternatives considered

- **Chiếm lãnh thổ ở Overworld.** Bỏ: ảnh hưởng người ngoài bang và công trình của họ.
- **Cược vàng của bang.** Bỏ: kho bang không giữ vàng (ADR-085 D4).

## Consequences

- Đường sát thương và khôi phục của đấu tay đôi phải dùng lại được cho hai phe, không chỉ hai người.
- Hai bang có thể dàn xếp trận; giới hạn ở D7 và phần thưởng không quy ra vàng giữ cho việc đó vô hại.
