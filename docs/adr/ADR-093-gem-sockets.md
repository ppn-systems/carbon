# ADR-093: Khảm ngọc vào trang bị

- **Date**: 2026-12-23
- **Status**: Accepted
- **Builds on**: [ADR-052](ADR-052-enchanting.md), [ADR-087](ADR-087-armour-set-bonuses.md)
- **Amended by**: [ADR-099](ADR-099-gem-cutting-packet.md) (D6, D7: cắt và ghép ngọc, định dạng lưu), [ADR-100](ADR-100-gem-values.md) (D2: trị số ngọc), [ADR-198](ADR-198-more-gems.md) (D2, D3: mười hai loại, hai viên một lần cắt), [ADR-197](ADR-197-strike-until-it-rises.md) (D1 và phương án "đục lỗ ngẫu nhiên" bị bỏ: lỗ nay phải đục)
- **Scope**: `contracts/Carbon.Contracts.Items/`, `engine/`, `server/`, `desktop/`, `resources/`
- **Amended by**: [ADR-226](ADR-226-gems-to-level-five.md) (2027-01-02: levels IV and V, limit 14 %)

## Context

`rough_gem` rơi ra nhưng ít chỗ dùng. Giữa và cuối game, người chơi chỉ còn cường hóa và phù phép để cải thiện món đồ. Chủ dự án chọn làm khảm ngọc và giao cho phiên điều phối quyết chi tiết.

## Decision

- **D1 — Số lỗ.** Vũ khí và giáp bậc 3–4 có **1** lỗ, bậc 5–6 có **2** lỗ. Phụ kiện, công cụ và đồ bậc 1–2 không có. Số lỗ suy từ bậc, không lưu.
- **D2 — Năm loại, ba cấp** (mã 388–402): hồng ngọc, lam ngọc, lục ngọc, hoàng ngọc, tử ngọc.

| Ngọc | Trong vũ khí | Trong giáp |
| :--- | :--- | :--- |
| Hồng ngọc | Sát thương +1 / 2 / 3 % | Máu +1 / 1,5 / 2 % |
| Lam ngọc | Mana +2 / 3 / 4 % | Mana +1 / 2 / 3 % |
| Lục ngọc | Tốc độ đánh +1 / 1,5 / 2 % | Hồi thể lực +1 / 2 / 3 % |
| Hoàng ngọc | Chí mạng +0,5 / 1 / 1,5 % | Giáp +1 / 1,5 / 2 % |
| Tử ngọc | Hút máu +0,3 / 0,6 / 1 % | Phản đòn +0,5 / 1 / 1,5 % |

- **D3 — Có ngọc bằng cách.** 1 `rough_gem` cắt thành một viên cấp 1 ngẫu nhiên; 3 viên cùng loại cùng cấp ghép thành 1 viên cấp trên. Cả hai làm ở lò rèn.
- **D4 — Khảm và tháo.** Làm ở lò rèn. Khảm không thất bại, phí 50 vàng × bậc món đồ. Tháo trả lại ngọc nguyên vẹn, phí gấp bốn. Ghi sổ bằng `CurrencyReason.Socketing = 24`.
- **D5 — Cộng, không nhân.** Phần trăm cộng cùng loại với phù phép và thưởng bộ rồi mới áp dụng. Giới hạn sẵn có của từng chỉ số vẫn giữ. Trong mô phỏng cân bằng, khảm đủ ngọc cấp 3 không làm tốc độ hạ quái hay sức chịu đòn tăng quá **8 %**.
- **D6 — Lưu trong món đồ.** `ItemSlot` thêm `Sockets` (2 byte, mỗi byte một viên). `InventoryBinaryCodec` lên phiên bản **2** và vẫn đọc được phiên bản 1. Mọi nơi chứa món đồ (rương, kho bang, sàn đấu giá, trao đổi, đồ rơi dưới đất) giữ nguyên ngọc. Món có ngọc không xếp chồng.
- **D7 — Gói tin.** C2S `SocketItemRequest` (`0x40A4`: khảm hoặc tháo, ô đồ, lỗ, ô ngọc), trả lời bằng `MutationResult`. Các gói chứa món đồ thêm 2 byte ở cuối mỗi món. Hai đầu phát hành cùng lúc, `WireProtocol.Version` giữ **1** theo [ADR-073](ADR-073-pre-release-protocol-version-baseline.md).

## Alternatives considered

- **Đục lỗ ngẫu nhiên.** Bỏ: thêm một lớp may rủi lên trên cường hóa và phù phép.
- **Tháo làm vỡ ngọc.** Bỏ: người chơi sẽ không dám dùng ngọc cho tới món cuối cùng.

## Consequences

- Đây là thay đổi định dạng lưu của túi đồ, nên cần test đọc dữ liệu cũ. Bản server cũ không đọc được túi đã lưu bằng bản mới.
- Làm sau kho bang hội và sàn đấu giá, để các bảng của chúng được đổi một lần.
