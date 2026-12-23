# ADR-090: Hệ số sát thương đấu tay đôi là 0,17

- **Date**: 2026-12-23
- **Status**: Accepted
- **Amends**: [ADR-084](ADR-084-consensual-duels.md) D6
- **Scope**: `server/`

## Context

ADR-084 D6 chọn hệ số 0,35 để hai người ngang nhau đấu khoảng 15 giây. Đo trên world thật với cấu hình đang phát hành (carbon#335), hai bên đánh thường liên tục, trận chỉ kéo dài 4 đến 10,5 giây.

## Decision

- **D1.** Hệ số sát thương trong đấu tay đôi là **0,17** thay cho 0,35. Theo số đo trên, trận ước tính kéo dài khoảng 8 đến 22 giây.
- **D2.** Các phần còn lại của ADR-084 giữ nguyên. Hệ số vẫn là chỗ chỉnh duy nhất.

## Alternatives considered

- **Giữ 0,35.** Bỏ: ở cấp 75 với đồ huyền thoại, trận kết thúc trong 4 giây, không kịp phản ứng.
- **Hệ số theo cấp.** Bỏ: thêm một bảng phải cân bằng trong khi một số đã đưa mọi mức vào khoảng chấp nhận được.

## Consequences

- Trận giữa hai người cấp thấp mặc đồ tốt có thể dài hơn 20 giây. Giới hạn 3 phút của ADR-084 D3 vẫn bao được.
