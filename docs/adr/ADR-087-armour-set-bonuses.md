# ADR-087: Thưởng khi mặc đủ bộ giáp

- **Date**: 2026-12-23
- **Status**: Accepted
- **Amended by**: [ADR-098](ADR-098-armour-set-values.md) (D2: chỉ số bộ Sắt và Vảy bão)
- **Scope**: `engine/Carbon.Items/`, `engine/Carbon.Progression/`, `server/`, `desktop/Carbon.Desktop.Hud/`, `resources/config/`, `resources/localization/`

## Context

Mỗi bậc giáp từ 1 đến 6 đã có đủ bốn món đầu, thân, chân, giày cùng chủ đề (da, sắt, pha lê, da thú, kitin, vảy bão), nhưng mặc cùng bộ không được gì thêm. Người chơi chỉ so từng món. Chủ dự án muốn có lý do để săn đủ bộ.

## Decision

- **D1 — Bộ lấy từ giáp đang có.** Sáu bộ, mỗi bộ bốn món, không thêm vật phẩm. Mũ lẻ (`orc_war_helm`, `abyssal_crown`), phụ kiện và vũ khí không thuộc bộ nào.
- **D2 — Hai mốc.** Mặc 2 món được mốc một, đủ 4 món được cả hai mốc:

| Bộ | 2 món | 4 món |
| :--- | :--- | :--- |
| Da (bậc 1) | Hồi thể lực +5 % | Tốc độ chạy +3 % |
| Sắt (bậc 2) | Giáp +4 % | Máu tối đa +5 % |
| Pha lê (bậc 3) | Mana tối đa +6 % | Tỉ lệ chí mạng +2 % |
| Da thú (bậc 4) | Tỉ lệ chí mạng +1,5 % | Tốc độ chạy +5 % |
| Kitin (bậc 5) | Giáp +3 % | Phản đòn 4 % |
| Vảy bão (bậc 6) | Sát thương +3 % | Tốc độ đánh +4 % |

- **D3 — Cộng, không nhân.** Phần trăm của bộ cộng với phần trăm cùng loại từ phù phép ([ADR-052](ADR-052-enchanting.md)) rồi mới áp dụng. Cấp cường hóa của món đồ không làm tăng thưởng bộ. Giới hạn sẵn có của từng chỉ số vẫn giữ.
- **D4 — Trần sức mạnh.** Tổng giáp của đủ bộ bậc N kèm thưởng luôn thấp hơn đủ bộ bậc N+1 không thưởng, khi cùng cấp cường hóa và không phù phép (sát nhất: kitin 116,4 so với vảy bão 118). Trong bản mô phỏng cân bằng, thưởng bộ không làm tốc độ hạ quái hay sức chịu đòn của một bậc tăng quá **5 %**. Có test kiểm vế đầu cho mọi bộ.
- **D5 — Dữ liệu.** `resources/config/item_sets.json` chứa thành viên và mốc, được đồng bộ cho client như các tài liệu vật phẩm khác. Nạp lỗi khi món không tồn tại, không phải giáp, trùng ô hoặc thuộc hai bộ.
- **D6 — Tính ở một chỗ.** `CharacterStatCalculator` tính thưởng cho cả server và client. Đồ hỏng (độ bền 0) không còn trong ô trang bị nên không được tính.
- **D7 — Giao diện.** Tooltip của món thuộc bộ hiện tên bộ, số món đang mặc và hai mốc; mốc đang có tác dụng được làm nổi.
- **D8 — Không gói tin, không migration.** Chỉ số đã đi theo các gói sẵn có. `WireProtocol.Version` giữ **1**.

## Alternatives considered

- **Thêm bộ mới chỉ rơi từ boss.** Hoãn: cần thêm vật phẩm, hình và nguồn rơi; làm được sau bằng dữ liệu.
- **Thưởng lớn, ví dụ +20 % sát thương.** Bỏ: mọi cách phối đồ khác thành vô nghĩa và phá mốc cân bằng quái.
- **Mốc 3 món.** Bỏ: với bốn ô giáp, ba mốc làm mỗi mốc quá nhỏ.

## Consequences

- Đang mặc bộ cũ có thể tốt hơn thay lẻ một món mới; tooltip so sánh phải tính cả thưởng bộ bị mất.
- Bản mô phỏng cân bằng phải chạy lại vì nhân vật mô phỏng mặc đủ bộ.
