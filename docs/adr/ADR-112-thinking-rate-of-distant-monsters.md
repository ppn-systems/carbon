# ADR-112: Quái ở xa người chơi suy nghĩ thưa hơn

- **Date**: 2026-12-24
- **Status**: Accepted
- **Builds on**: [ADR-017](ADR-017-tick-queued-world-commands.md)
- **Scope**: `engine/Carbon.AI`, `server/`, `docs/technical/performance.md`

## Context

Với 200 người chơi rải rác, một tick mất 36–43 ms, vượt mức 33 ms. Phần lớn chi phí AI là của những con quái không ai nhìn thấy (`docs/technical/performance.md`). Thú cưng làm tick nặng thêm.

## Decision

- **D1 — Xa là gì.** Quái không có người chơi còn sống nào trong tầm nhìn (vùng AoI) cộng thêm **8 ô**.
- **D2 — Nhịp.** Quái ở xa chạy bộ não **4 tick một lần**, chia đều theo mã thực thể, với `dt` gấp bốn. Quái ở gần chạy mỗi tick như cũ.
- **D3 — Không áp dụng.** Quái đang có mục tiêu hay đang quay về chỗ cũ, trùm, quái trong tháp, vết nứt và trận phòng thủ, thú cưng và lính gác luôn chạy mỗi tick.
- **D4 — Đổi nhịp ngay.** Quái trở lại nhịp mỗi tick ngay trong tick có người vào tầm hoặc nó bị đánh.
- **D5 — Tất định.** Cùng trạng thái thì cùng kết quả; nhịp không dùng số ngẫu nhiên và không cấp phát.

## Alternatives considered

- **Ngừng hẳn quái ở xa.** Bỏ: quái đứng im khi người chơi quay lại và bầy không còn di chuyển.
- **Chạy tick trên nhiều luồng.** Bỏ lúc này: đổi mô hình khóa của cả server.

## Consequences

- Đường đi của quái ở xa khác trước một chút; người chơi không nhìn thấy.
