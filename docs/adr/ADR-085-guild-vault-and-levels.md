# ADR-085: Kho chung và cấp bang hội

- **Date**: 2026-12-23
- **Status**: Accepted
- **Amends**: [ADR-060](ADR-060-friends-guilds.md), [ADR-066](ADR-066-social-hub-guild-directory-and-presence-metadata.md)
- **Scope**: `contracts/Carbon.Contracts.Social/`, `engine/Carbon.Economy/`, `server/`, `desktop/`, `resources/config/economy.json`, `resources/localization/`
- **Amended**: 2026-12-26, [ADR-182](ADR-182-goods-change-hands-in-one-way.md): D5 is kept by one way through the world for all three.

## Context

Bang hội có thành viên, cấp bậc và chat, nhưng không có tài sản chung hay mục tiêu chung. Chủ dự án muốn có kho chung và cấp bang lên bằng vàng đóng góp, đồng thời là chỗ tiêu vàng.

## Decision

- **D1 — Cấp bang.** Năm cấp. Vàng đóng góp bị hủy, không rút lại được, ghi sổ với `CurrencyReason.GuildDonation = 20`. Đủ vàng thì tự lên cấp.

  | Cấp | Vàng cần thêm | Số ô kho |
  | ---: | ---: | ---: |
  | 1 | 0 | 18 |
  | 2 | 10.000 | 27 |
  | 3 | 25.000 | 36 |
  | 4 | 60.000 | 45 |
  | 5 | 150.000 | 54 |

  Số ô là luật của engine, không phải cấu hình: cấp 1 có hai hàng 9 ô, mỗi cấp mở thêm một hàng (`GuildVaultRules.Rooms`), nhờ đó client biết cấp nào mở một ô mà không cần bảng của server. Host từ chối `guild.vaultLevels` có số ô khác; số vàng mỗi cấp vẫn đổi được.

- **D2 — Chỉ mở thêm ô kho.** Không cộng chỉ số chiến đấu, SM hay vàng, để người không vào bang không bị thiệt sức mạnh. Giới hạn 50 thành viên giữ nguyên.
- **D3 — Quyền.** Ai cũng gửi đồ và góp vàng được. Trưởng bang và phó bang rút không giới hạn. Thành viên rút tối đa **5 chồng mỗi ngày**, và chỉ sau khi vào bang **24 giờ**. Người rời hoặc bị đuổi mất quyền ngay.
- **D4 — Kho giữ đồ, không giữ vàng.** Món đồ giữ nguyên cấp rèn, độ bền, phù phép và độ tươi. Mở kho tại rương bang ở quảng trường Skyhaven.
- **D5 — Không nhân đôi, không mất đồ.** Mỗi lần gửi hoặc rút chạy trên tick như một lệnh, và thay đổi của kho cùng túi người chơi được ghi trong **một transaction database**. Server sập giữa chừng thì khôi phục về trước hoặc sau thao tác, không bao giờ ở giữa. Hai người rút cùng một ô: người sau bị từ chối.
- **D6 — Nhật ký.** Lưu 100 thao tác gần nhất (ai, gì, bao nhiêu, khi nào). Mọi thành viên xem được.
- **D7 — Giải tán.** Không giải tán được khi kho còn đồ. Người cuối cùng rời bang cũng vậy.
- **D8 — Cấu hình.** Bảng ở D1 nằm trong `economy.json → guild`. Tài liệu này chỉ ở server, nên client nhận cấp, tiến độ và mốc kế tiếp qua gói tin.
- **D9 — Gói tin (Social band).** C2S `GuildVaultCommand` (`0x5008`: mở, gửi, rút, góp vàng). S2C `GuildVaultStatus` (`0x501C`: cấp, tiến độ, các ô) và `GuildVaultLog` (`0x501D`). `WireProtocol.Version` giữ **1**.
- **D10 — Lưu trữ (migration `0034_guild_vault`, SQLite và PostgreSQL).** Thêm cột cấp và vàng đã góp vào `guilds`; bảng mới `guild_vault_slots` và `guild_vault_log`.

## Alternatives considered

- **Cộng chỉ số theo cấp bang.** Bỏ: ép mọi người vào bang lớn và phá cân bằng của ADR-080.
- **Kho vàng rút được.** Bỏ: không còn là chỗ tiêu vàng, và dễ bị một người lấy hết.
- **Lưu kho trong `ChunkDelta` như rương thường.** Bỏ: kho thuộc về bang, không thuộc một ô bản đồ.

## Consequences

- Từ stage 20, người chơi đã tiêu 92–99 % thu nhập, nên lên cấp sẽ chậm. Tổng 245.000 vàng là mục tiêu dài hạn cho cả bang và cần xem lại khi có số liệu thật.
- `SocialService` hiện không giữ khóa world. Kho cần đi qua lệnh world, nên thứ tự khóa phải được giữ một chiều.
