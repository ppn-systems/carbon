# ADR-111: Mỗi tính năng của thế giới là một class riêng

- **Date**: 2026-12-24
- **Status**: Accepted
- **Amends**: [ADR-007](ADR-007-ddd-solid-and-mmorpg-systems-hardening.md) — phần chia `AuthoritativeWorld` thành các file `partial`
- **Amended by**: [ADR-130](ADR-130-the-world-lends-itself-to-nobody.md) (D2, D3)
- **Builds on**: [ADR-017](ADR-017-tick-queued-world-commands.md), [ADR-043](ADR-043-pooled-outbound-packets.md)
- **Scope**: `engine/`, `server/`, `desktop/`, `tests/`

## Context

`AuthoritativeWorld` là một class gồm 41 file `partial`, hơn 16.000 dòng: mọi tính năng đọc và ghi được trường của mọi tính năng khác. `MultiplayerSession` ở client cũng vậy với 26 file. File `partial` chia chữ chứ không chia trách nhiệm. Các dịch vụ đã tách đúng cách, như `MailWorldService`, `TradeService` và `ConstructionService`, cho thấy cách làm được. Chủ dự án yêu cầu chuẩn hóa theo DDD, SOLID và SRP, giao cho phiên điều phối quyết chi tiết.

## Decision

- **D1 — Một tính năng, một class.** Trạng thái và luật chạy của một tính năng nằm trong class riêng ở `server/Carbon.Application/World/<Tính năng>/`. Class đó là nơi duy nhất ghi trạng thái ấy.
- **D2 — Phần còn lại của `AuthoritativeWorld`.** Khóa, thứ tự các bước trong tick, vào và ra thế giới, và các cổng `IWorld*` chuyển lời gọi tới class phụ trách.
  - *2026-12-26 (prompt 168, nửa đầu):* một hành động của người chơi đi thẳng tới tính năng của nó: cổng `IConnectionPort` tìm thế giới của kết nối, class yêu cầu của tính năng xếp lệnh vào tick và tự chạy lệnh đó (`IWorldCommandHandler`), handler chỉ nhận cổng nó gọi. `AuthoritativeWorld` và `WorldDirectory` không còn chuyển lời gọi cho các tính năng đã chuyển; phần còn lại chuyển ở nửa sau.
- **D3 — Phụ thuộc.** Constructor nhận đúng những dịch vụ cần dùng, hoặc một interface hẹp do chính tính năng định nghĩa. Không class nào nhận `AuthoritativeWorld`, `WorldDirectory` hay một interface gom hết mọi thứ. Tính năng này cần tính năng kia thì gọi qua interface hẹp, không đọc trường.
  - *2026-12-25 (prompt 170):* hành trình giữa các thế giới theo cùng quy tắc: `WorldSessions` giữ kết nối đang ở thế giới nào, `WorldTransfers` chuyển người chơi; tính năng đi qua thế giới khác gọi interface hẹp `IWorldJourneys`.
- **D4 — Luật miền ở `engine/`.** Phép tính và chuyển trạng thái không cần khóa, mạng, database hay đồng hồ thì nằm trong module miền của `engine/`. `Carbon.Application` điều phối. Một luật chỉ có một chỗ ở, server và client cùng gọi.
- **D5 — Khóa và tick.** Hậu tố `Locked` giữ nguyên nghĩa: gọi khi đang giữ khóa thế giới. Tách class không thêm khóa, không đổi thứ tự bước trong tick, không cấp phát trên đường nóng.
- **D6 — Client.** Mỗi mảng của phiên chơi là một class `<Mảng>Session`; `MultiplayerSession` chỉ giữ kết nối, vòng đời và chuyển lời gọi. HUD và scene theo cùng nguyên tắc D1 và D3.
- **D7 — Không đổi hành vi.** Mỗi bước tách cho ra đúng các gói tin và bản ghi như trước. Lỗi tìm thấy khi tách thì báo riêng, không sửa lẫn vào.
- **D8 — Chốt chặn.** Một test kiến trúc giữ danh sách file `partial` còn được phép của hai class trên. Danh sách chỉ được ngắn đi.

## Alternatives considered

- **Bus sự kiện hoặc mediator.** Bỏ: che mất thứ tự trong tick và cấp phát mỗi sự kiện.
- **Mỗi module miền thành bốn project.** Bỏ: nhiều project hơn mà không thêm ranh giới nào compiler chưa giữ được.
- **Viết lại một lần.** Bỏ: không review được; tách từng tính năng thì mỗi PR đều chạy được.

## Consequences

- Tính năng mới không còn thêm file `AuthoritativeWorld.*.cs`.
- Test của một tính năng dựng được class của nó mà không cần cả thế giới.
