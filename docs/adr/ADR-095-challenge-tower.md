# ADR-095: Tháp thử thách

- **Date**: 2026-12-23
- **Status**: Accepted
- **Scope**: `contracts/Carbon.Contracts.Items/`, `engine/`, `server/`, `desktop/`, `resources/`
- **Amended by**: [ADR-225](ADR-225-a-tower-without-a-top.md) (2027-01-02: no last floor, one level a floor, each floor pays once, the rest can be skipped)

## Context

Cuối game thiếu một thử thách lặp lại có độ khó tăng dần. Chủ dự án chọn làm tháp thử thách và giao cho phiên điều phối quyết chi tiết.

## Decision

- **D1 — Ba mươi tầng, một người.** Vào từ NPC `tower_keeper` (mã **213**) ở Skyhaven. Mỗi tầng là một đợt quái phải hạ hết trong **3 phút**; tầng chia hết cho 5 có trùm. Cấp quái từ 5 ở tầng 1 tới 100 ở tầng 30.
- **D2 — World riêng.** World `tower` (`WorldKind.Dungeon`) có **16** đấu trường tách nhau. Mỗi lượt chiếm một đấu trường; hết chỗ thì bị từ chối kèm thông báo, không có hàng đợi.
- **D3 — Điểm dừng.** Qua tầng 5, 10, 15, 20, 25 thì lần sau được bắt đầu từ đó. Giữa hai tầng nghỉ 10 giây, máu và mana không tự đầy.
- **D4 — Thua.** Chết hoặc hết giờ thì về Skyhaven với máu đầy, không mất vàng. Ngắt kết nối quá 60 giây tính là thua.
- **D5 — Thưởng theo tuần.** Mỗi mốc 5 tầng thưởng một lần mỗi tuần (đổi tuần 00:00 UTC thứ Hai): vàng, cuộn phù phép, nguyên liệu. Tổng cả tuần bằng khoảng **2 giờ** săn quái cùng cấp. Quái trong tháp không cho vàng, đồ, SM hay tiến độ truy nã.
- **D6 — Cấu hình.** `resources/config/tower.json` nằm trong `Program.ServerOnlyDocuments`. Đợt quái chọn bằng khóa bí mật.
- **D7 — Gói tin (`0x40D8–0x40DF`).** C2S `TowerCommand` (`0x40D8`: vào, rời, nhận thưởng). S2C `TowerStatus` (`0x40DC`: tầng, quái còn lại, thời gian, mốc, thưởng). `WireProtocol.Version` giữ **1**.
- **D8 — Lưu trữ (migration `0037_tower_progress`).** Tầng cao nhất, tuần, các mốc đã nhận. Lượt đang chơi không lưu; server khởi động lại thì người chơi về Skyhaven. Vàng ghi sổ bằng `CurrencyReason.Tower = 25`.

## Alternatives considered

- **Đi theo nhóm.** Hoãn: game chưa có hệ thống nhóm.
- **Bảng xếp hạng.** Hoãn: cần màn hình và truy vấn riêng; dữ liệu D8 đủ để thêm sau.
- **Tạo world mới cho mỗi lượt.** Bỏ: tốn bộ nhớ và thời gian tạo, trong khi 16 đấu trường cố định đã đủ.

## Consequences

- Tối đa 16 người leo tháp cùng lúc. Tăng số này là đổi dữ liệu bản đồ.
