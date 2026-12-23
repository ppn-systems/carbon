# ADR-098: Hạ thưởng bộ Sắt và Vảy bão

- **Date**: 2026-12-23
- **Status**: Accepted
- **Amends**: [ADR-087](ADR-087-armour-set-bonuses.md) D2
- **Scope**: `resources/config/`

## Context

Bảng D2 của ADR-087 không giữ được trần 5 % của chính D4. Bản mô phỏng cân bằng đo được (carbon#340): đủ bộ Sắt tăng sức chịu đòn 6,1–6,3 %, đủ bộ Vảy bão tăng tốc độ hạ quái 6,9 %. Bốn bộ còn lại tăng tối đa 1,4 %.

## Decision

- **D1.** Bộ Sắt, mốc 4 món: máu tối đa **+3,5 %** thay cho +5 %.
- **D2.** Bộ Vảy bão: mốc 2 món sát thương **+2 %** thay cho +3 %, mốc 4 món tốc độ đánh **+2,5 %** thay cho +4 %.
- **D3.** Trần 5 % của ADR-087 D4 áp dụng cho cả sáu bộ, không ngoại lệ. Các phần còn lại của ADR-087 giữ nguyên.

## Alternatives considered

- **Nâng trần lên 7 %.** Bỏ: khảm ngọc ([ADR-093](ADR-093-gem-sockets.md)) còn cộng thêm tối đa 8 % trên cùng trang bị.

## Consequences

- Ước tính hai bộ còn tăng khoảng 4,6 %. Con số thật do bản mô phỏng xác nhận khi đổi cấu hình.
