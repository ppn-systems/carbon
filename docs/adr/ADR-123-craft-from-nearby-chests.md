# ADR-123: Chế tạo và xây dựng bằng đồ trong rương gần đó, cất nhanh

- **Date**: 2026-12-24
- **Status**: Accepted
- **Builds on**: [ADR-072](ADR-072-storage-chests-and-house-furnishing.md), [ADR-046](ADR-046-construction-upgrades.md)
- **Scope**: `contracts/`, `server/`, `desktop/`, `resources/localization/`

## Context

Muốn chế tạo hay xây thì phải chuyển đồ từ rương vào túi trước. Chủ dự án giao phiên điều phối quyết chi tiết.

## Decision

- **D1 — Thứ tự lấy.** Lấy trong túi trước, thiếu mới lấy trong `WoodChest` người chơi được mở (cùng luật quyền với mở rương), xếp theo khoảng cách rồi tọa độ.
- **D2 — Tầm.** Rương cách người chơi tối đa **8** ô. Rương trong phòng kho (`Storeroom`) còn được tính khi cách bàn chế tạo hoặc chỗ đang xây tối đa **16** ô. Khoảng cách đo theo ô, mỗi trục riêng, như tầm bàn chế tạo. Thế giới chỉ có một tầng nên không có kiểm tra tầng.
- **D3 — Không bao giờ dùng** `CryptChest`, rương của làng hay phe, kho bang, rương người khác đang mở.
- **D4 — Chỉ đồ nguyên.** Chồng đồ mất độ bền, có phù phép, ngọc hay cấp rèn thì không bị lấy.
- **D5 — Nguyên tử.** Đồ làm ra vào túi; túi đầy thì không lấy gì. Túi đang khóa (trao đổi, đang ghi kho bang) thì không lấy gì. Túi và chunk của rương được lưu cùng nhau qua đánh dấu trao đổi sẵn có (`MarkExchanged`).
- **D6 — Tổng số.** C2S `StorageWatch` (`0x40D3`) nói cửa sổ nào đang mở (chế tạo, xây, hoặc không) và mở hoặc đóng việc theo dõi. S2C `NearbyStorage` (`0x40D5`) mang mã vật phẩm và tổng số lấy được, gửi khi bắt đầu theo dõi và khi tổng đổi, tối đa hai lần mỗi giây. Với cửa sổ chế tạo, bàn chế tạo dùng cho phòng kho là bàn đã dựng gần người chơi nhất; không có thì tính từ người chơi. Với cửa sổ xây, **tổng hiển thị được đo từ người chơi**, vì chỗ xây chưa được chọn; khi lấy thật thì đo từ chỗ đang xây (D2), nên hai con số có thể khác nhau với rương phòng kho.
- **D7 — Cất nhanh.** C2S `QuickStack` (`0x40D2`) mang mặt nạ bit các ô túi không được cất. Máy chủ chuyển chồng đồ ngoài thanh nhanh vào rương trong tầm (D2, tính từ người chơi) đã có sẵn món đó và trả S2C `QuickStackResult` (`0x40D6`) kèm số món đã cất. Đồ không nguyên cũng được cất, vì chỉ đổi chỗ chứ không bị dùng.
- **D8 — Phiên bản.** `WireProtocol.Version` giữ **1**.

## Alternatives considered

- **Gửi nội dung từng rương cho client.** Bỏ: lộ nhiều hơn cần thiết và gói lớn.
- **Theo dõi từng thay đổi rương để đẩy tổng.** Bỏ: tính lại hai lần mỗi giây cho người đang mở cửa sổ đơn giản hơn và bắt được cả việc đi lại, đổi quyền.

## Consequences

- Rương gần nhà trở thành phần nối dài của túi khi chế tạo và xây.
- Người được phép xây cho chủ nhà cũng dùng được đồ trong rương của chủ.
