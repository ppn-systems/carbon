# ADR-106: Vết nứt: hầm ngục cho nhóm

- **Date**: 2026-12-23
- **Status**: Accepted
- **Builds on**: [ADR-026](ADR-026-server-secret-gameplay-entropy.md), [ADR-095](ADR-095-challenge-tower.md), [ADR-101](ADR-101-party.md)
- **Scope**: `contracts/`, `engine/`, `server/`, `desktop/`, `resources/`
- **Amended by**: [ADR-120](ADR-120-lasting-rift-rewards.md) (D6), [ADR-189](ADR-189-a-rift-for-one.md) (D1, D2, D4, D7; 2026-12-27)

## Context

Tháp chỉ cho một người; nhóm chưa có nơi thử sức lặp lại được. Chủ dự án chọn làm và giao cho phiên điều phối quyết chi tiết.

## Decision

- **D1 — Vào.** NPC `rift_keeper` (mã **214**) ở Skyhaven. Trưởng nhóm mở, **2–4** người cùng đồng ý trong 30 giây, tất cả phải ở Skyhaven.
- **D2 — World riêng.** World `rift` (`WorldKind.Dungeon`) có **8** khu tách nhau; hết chỗ thì từ chối kèm thông báo.
- **D3 — Một lượt.** Ba phòng quái rồi một trùm, tổng **15 phút**. Chết thì hồi sinh ở phòng hiện tại sau 10 giây và mất **30 giây** của đồng hồ; không mất vàng hay đồ. Hết giờ là thua.
- **D4 — Bậc.** 1–**20**. Mỗi người có bậc cao nhất riêng; nhóm chọn tới bậc cao nhất của người thấp nhất cộng 1. Cấp quái từ 10 tới 100, máu theo số người.
- **D5 — Biến thể.** Mỗi lượt **2** trong **10** luật, tung bằng khóa bí mật và **hiện trước khi đồng ý vào**. Từ chối thì cặp luật đó giữ nguyên 10 phút, để không thử lại tới khi được cặp dễ. Ví dụ: quái nổ khi chết, trùm có hộ vệ, sàn độc, quái nhanh hơn, hồi máu giảm.
- **D6 — Thưởng.** Khi hạ trùm, mỗi người một phần khoảng **20 phút** săn quái cùng cấp, tăng theo bậc, còn đồng hồ thì thêm 20 %. Tối đa **5** phần mỗi người mỗi ngày UTC. Quái trong vết nứt không cho vàng, đồ, SM hay tiến độ khác. `CurrencyReason.Rift = 28`.
- **D7 — Rời và ngắt kết nối.** Quay lại được trong 60 giây; quá hạn thì về Skyhaven và lượt đi tiếp với người còn lại. Thú cưng không vào.
- **D8 — Gói tin.** C2S `RiftCommand` (`0x4084`). S2C `RiftStatus` (`0x4085`: đề nghị, luật, phòng, đồng hồ, kết quả). `resources/config/rift.json` nằm trong `Program.ServerOnlyDocuments`. `WireProtocol.Version` giữ **1**.
- **D9 — Lưu trữ (migration `0042_rift_progress`).** Bậc cao nhất, ngày, số phần đã nhận. Lượt đang chơi không lưu. Ngày 2026-12-27: số phần đã nhận phải lưu trước túi và ví; chưa lưu được thì nhân vật bị giữ lại như khi cuộc săn kho báu chưa lưu (ADR-088), và vàng còn nợ chưa trả.

## Alternatives considered

- **Sinh bản đồ ngẫu nhiên.** Bỏ: luật ngẫu nhiên cho nhiều khác biệt hơn trên mỗi công sức.
- **Chìa khóa rơi từ quái.** Bỏ: giới hạn theo ngày dễ hiểu hơn.

## Consequences

- Code đấu trường của tháp phải dùng lại được cho nhiều người.
