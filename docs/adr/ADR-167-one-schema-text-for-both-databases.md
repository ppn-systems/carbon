# ADR-167: Một văn bản lược đồ cho cả hai cơ sở dữ liệu

- **Date**: 2026-12-26
- **Status**: Accepted (theo ủy quyền của owner, prompt 328)
- **Scope**: `server/Carbon.Infrastructure`, `server/Carbon.Abstractions`, `server/Carbon.Application/World/Bounties`, `engine/Carbon.Economy/Bounties`
- **Amends**: [ADR-119](ADR-119-no-readers-for-old-data.md) D1 và D3; [ADR-077](ADR-077-dungeon-lighting-boss-crypts-alchemy-bounties-and-waystones.md) (cách lưu một bảng truy nã, D5)

## Context

Mỗi hệ cơ sở dữ liệu có một văn bản lược đồ riêng, khoảng 470 dòng mỗi bản. Bỏ chú thích và dòng trống còn 312 dòng cùng thứ tự, 122 dòng khác nhau, gần như chỉ ở tên kiểu. Một phần khác biệt là cần thiết, phần còn lại do hai bản lớn lên riêng: tên người chơi là `VARCHAR(32)` ở chỗ này và `TEXT` ở chỗ khác, cờ của thư là `BIGINT`, sáu số nhỏ là `SMALLINT`, địa hình là `DOUBLE PRECISION`, và `_utc` có nghĩa là `TIMESTAMPTZ` ở 11 cột nhưng là mili giây ở các cột khác. Việc kiểm tra phiên bản, tạo và đánh dấu cũng được viết hai lần.

## Decision

- **D1 — Một văn bản.** Lược đồ là một câu lệnh, mỗi loại cột một từ. Phương ngữ của từng hệ cho từ, và chỉ bốn từ khác nhau:

  | Loại | SQLite | PostgreSQL |
  | :--- | :--- | :--- |
  | id | `TEXT` | `UUID` |
  | số lớn | `INTEGER` | `BIGINT` |
  | bytes | `BLOB` | `BYTEA` |
  | có hay không | `INTEGER` | `BOOLEAN` |

  Tên là `TEXT`, số nhỏ là `INTEGER`, địa hình là `REAL`, cờ là có hay không ở mọi chỗ. Một thời điểm là mili giây Unix trong cột tên tận cùng `_ms`. Giờ của luống đất (`farm_plots`) là giây Unix ở cả hai hệ và giữ nguyên: đó là đơn vị của luật mọc cây, không phải khác biệt giữa hai hệ.
- **D2 — Một cách khởi động.** Một lớp (`DatabaseSchema`) nhìn, tạo, đánh dấu và từ chối. Phương ngữ nói nhìn thế nào, làm gì trước (SQLite: nhìn qua kết nối chỉ đọc; PostgreSQL: khóa advisory), cơ sở dữ liệu tên gì và người vận hành làm được gì. File bị từ chối giữ nguyên từng byte, và lời từ chối không đổi.
- **D3 — Một phiên bản.** Một số phiên bản cho cả hai; nó tăng khi văn bản đổi.
- **D4 — Cột phải có người đọc.** Thời điểm ghi mà không mã nào dùng, mặc định mà không câu chèn nào cần (trừ `vault_level`, `donated_gold`, `renown` của `guilds`), ràng buộc và chỉ mục trùng đều bị bỏ. `mail_send_days` giữ một dòng mỗi người gửi kèm ngày nó đang đếm.
- **D5 — Một bảng truy nã là một dòng.** Bảng `bounty_boards`, khóa là người chơi: ngày, dấu đã gieo, số lượt đã dùng, và ô, mục tiêu, số lượng, tiến độ của hợp đồng đang giữ (để trống khi không có). Hoàn thành là tiến độ đạt số lượng, không lưu lần thứ hai. Chỉ `BountyDay` nói một bảng đã lưu còn đứng ở hôm nay hay không. Kho đọc một dòng, ghi nhiều bảng trong một giao dịch, và lúc khởi động quên các bảng không giữ hợp đồng. Bảng ghi không được vẫn là bảng đã đổi; lần ghi sau lấy trạng thái hiện tại, nên trạng thái cũ không đè lên trạng thái mới.

## Alternatives considered

- **Giữ hai văn bản và thêm kiểm thử so sánh.** Bỏ: mỗi thay đổi vẫn phải viết hai lần, kiểm thử chỉ báo sau.
- **Sinh lược đồ từ kiểu C# hoặc dùng ORM.** Bỏ: cần reflection (Native AOT), và lược đồ không còn đọc được từ trên xuống.

## Consequences

- Cơ sở dữ liệu tạo trước thay đổi này bị từ chối (ADR-119 D2); không có đường nâng cấp.
- Đổi lược đồ là sửa một văn bản, tăng một số và cập nhật hai bản ghi trong `tests/server/Carbon.Host.Tests/Schema`.
- Một kiểm thử so hai bản ghi: ngoài bốn từ trên, chúng không được khác nhau.
