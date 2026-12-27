# ADR-100: Chỉnh trị số ngọc để giữ trần 8 %

- **Date**: 2026-12-23
- **Status**: Accepted
- **Amends**: [ADR-093](ADR-093-gem-sockets.md) D2
- **Amended by**: [ADR-198](ADR-198-more-gems.md) (bảng trị số: bảy loại mới)
- **Scope**: `resources/config/`, `engine/Carbon.Items/`

## Context

Bảng D2 của ADR-093 không giữ được trần 8 % của chính D5. Bản mô phỏng cân bằng đo được (carbon#364): khảm đủ ngọc cấp 3 tăng tốc độ hạ quái tới 9,9 %, tăng sức chịu đòn tới 43 % nếu tính hút máu và 16 % nếu không tính.

## Decision

- **D1.** Bảng trị số thay cho ADR-093 D2, theo cấp 1 / 2 / 3:

| Ngọc | Trong vũ khí | Trong giáp |
| :--- | :--- | :--- |
| Hồng ngọc | Sát thương +1 / 1,75 / 2,5 % | Máu +0,3 / 0,6 / 0,9 % |
| Lam ngọc | Mana +2 / 3 / 4 % | Mana +1 / 2 / 3 % |
| Lục ngọc | Tốc độ đánh +1 / 1,5 / 2 % | Hồi thể lực +1 / 2 / 3 % |
| Hoàng ngọc | Chí mạng +0,5 / 1 / 1,5 % | Giáp +0,5 / 1 / 1,5 % |
| Tử ngọc | Sát thương lên mục tiêu dưới 25 % máu +2 / 3 / 4 % | Phản đòn +0,5 / 0,75 / 1 % |

- **D2.** Không viên ngọc nào cho hút máu. Tử ngọc trong vũ khí cộng vào cùng tổng `ExecuteDamagePercent` với phù phép.
- **D3.** Trần 8 % của ADR-093 D5 giữ nguyên, số lỗ của D1 giữ nguyên.

## Measured

Bộ đồ theo bậc, mọi lỗ khảm ngọc cấp 3 chọn cho lợi nhất, trung bình trên các quái đất liền (`GemBalanceTests`):

| Bậc | Số lỗ | Tốc độ hạ quái (+0 / +10) | Sức chịu đòn (+0 / +10) |
| :--- | :--- | :--- | :--- |
| 3 | 5 | +4,2 % / +3,7 % | +3,6 % / +3,6 % |
| 4 | 5 | +4,1 % / +3,6 % | +3,6 % / +3,6 % |
| 5 | 10 | +7,6 % / +6,8 % | +7,2 % / +7,2 % |
| 6 | 10 | +7,3 % / +6,6 % | +7,2 % / +7,2 % |

## Alternatives considered

- **Nâng trần.** Bỏ: trần 8 % là giới hạn của ADR-093 D5 và được giữ.

## Consequences

- Ngọc đã khảm nhận trị số mới ngay, vì món đồ chỉ lưu mã ngọc.
