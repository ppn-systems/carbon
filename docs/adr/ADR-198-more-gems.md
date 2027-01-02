# ADR-198: Thêm bảy loại ngọc, và ngọc tăng thưởng hạ quái

- **Date**: 2026-12-27
- **Status**: Accepted (by delegation of the owner, prompt 366)
- **Scope**: `engine/`, `server/`, `desktop/`, `resources/`, `tools/`, `tests/`, `docs/`
- **Amends**: [ADR-093](ADR-093-gem-sockets.md) (D2, D3), [ADR-100](ADR-100-gem-values.md) (bảng trị số)
- **Amended by**: [ADR-226](ADR-226-gems-to-level-five.md) (2027-01-02: levels IV and V, limit 14 %)

## Context

Năm loại ngọc đều là chỉ số chiến đấu, nên lò rèn không có gì cho người muốn đi nhanh hơn trên đường luyện hoặc kiếm
vàng. Mã vật phẩm của ngọc lại được tính từ một mã đầu (`388`), nên không thể thêm loại mà không chèn vào giữa dải mã.

## Decision

- **D1 — Mười hai loại.** Năm loại của ADR-093 giữ nguyên trị số của ADR-100. Bảy loại mới, theo cấp 1 / 2 / 3:

| Ngọc | Trong vũ khí | Trong giáp |
| :--- | :--- | :--- |
| Thạch anh cam (`citrine`) | SM từ hạ quái +3 / 4,5 / 6 % | SM từ hạ quái +1 / 1,5 / 2,5 % |
| Hải ngọc (`aquamarine`) | TN từ hạ quái +4 / 6 / 8 % | TN từ hạ quái +1,5 / 2,5 / 3,5 % |
| Trân châu (`pearl`) | Vàng từ hạ quái +3 / 4,5 / 6 % | Vàng từ hạ quái +1 / 1,5 / 2,5 % |
| Thạch lựu (`garnet`) | Sát thương chí mạng +4 / 6 / 8 % | Bỏng ngắn hơn 2 / 3 / 4 % |
| Tùng thạch (`turquoise`) | Thể lực mỗi đòn −1 / 1,5 / 2 % | Tốc độ chạy +0,3 / 0,5 / 0,7 % |
| Cẩm thạch (`jade`) | Hồi máu +2 / 3 / 4 % | Độc ngắn hơn 2 / 3 / 4 % |
| Mã não đen (`onyx`) | Hao mòn vũ khí −3 / 4,5 / 6 % | Băng giá và làm chậm ngắn hơn 2 / 3 / 4 % |

- **D2 — Ngọc là dữ liệu.** `gems.json:gems.items` nêu vật phẩm của từng loại và cấp; `GemCatalog` trả lời hai chiều.
  Byte trong lỗ vẫn là số ổn định của loại và cấp. Mã `0` và `255` không bao giờ là ngọc. Thiếu loại, trùng loại, loại
  không có vật phẩm hoặc vật phẩm dùng cho hai viên thì từ chối nạp, thông báo nêu tên. Vật phẩm mới: 510–530.
- **D3 — Một viên thô cho hai viên.** `gems.json:cutCount` là số viên một lần cắt. Mỗi viên đổ riêng trong mọi loại,
  trên luồng bí mật của server. Túi phải đủ chỗ cho trường hợp xấu nhất **trước khi** đổ, nên kết quả đổ không bao giờ
  làm một lần cắt bị từ chối.
- **D4 — Thưởng hạ quái.** Ngọc SM, TN, vàng chỉ tăng phần của chính người đeo, sau khi nhóm đã chia, mỗi loại theo tỉ
  lệ riêng. SM và TN tính khi trả thưởng hạ quái (kể cả phần của trùm thế giới, vì đó cũng là hạ quái). Vàng tính khi
  **nhặt** đống vàng của quái, theo ngọc của từng người được chia. Nhiệm vụ, chế tạo, thu hoạch và quyền quản trị không
  đổi. Phần lẻ được **cộng dồn sang lần sau** (đơn vị một phần vạn), nên không mất và không làm tròn lên. Phần dồn
  chỉ giữ trong lúc người chơi trực tuyến (thoát ra mất chưa tới một đơn vị). Gần trần vàng, khi ví chứa được phần gốc
  nhưng không chứa được phần thêm, người chơi nhận phần gốc: ngọc không bao giờ làm một đống vàng bị từ chối.
- **D5 — Không trần.** Cả ba không có giới hạn. Một bộ cắm toàn một loại (2 lỗ vũ khí, 8 lỗ giáp cấp 3) được: thạch anh
  cam **+32 % SM**, hải ngọc **+44 % TN**, trân châu **+32 % vàng**.
- **D6 — Trần 8 % giữ nguyên.** Trị số chiến đấu nhường cho trần của ADR-093 D5. Mô phỏng cân bằng **chỉ đo** sát
  thương, tốc độ đánh, tỉ lệ và sát thương chí mạng, sát thương kết liễu, phản đòn, máu tối đa và giáp. Các chỉ số còn
  lại (mana, hồi thể lực, hồi máu, thể lực mỗi đòn, tốc độ chạy, ba loại giảm hiệu ứng, hao mòn) không nằm trong phép đo;
  mỗi chỉ số có một **giới hạn riêng** cho một bộ cắm đầy trong `GemBalanceTests`. Thạch lựu trong vũ khí cho sát
  thương chí mạng thay cho chảy máu: chảy máu lấy một phần máu tối đa mỗi giây, nên trị số đủ thấy thì phá trần, còn trị
  số giữ được trần thì không ai cảm nhận được.

## Measured

`GemBalanceTests`, tốc độ hạ quái và sức chịu đòn (+0 / +10):

| Bậc | Số lỗ | Trước: hạ quái | Trước: chịu đòn | Sau: hạ quái | Sau: chịu đòn |
| :--- | :--- | :--- | :--- | :--- | :--- |
| 3 | 5 | +4,2 / +3,7 % | +3,6 / +3,6 % | +4,2 / +3,7 % | +3,6 / +3,6 % |
| 4 | 5 | +4,1 / +3,6 % | +3,6 / +3,6 % | +4,1 / +3,7 % | +3,6 / +3,6 % |
| 5 | 10 | +7,6 / +6,8 % | +7,2 / +7,2 % | +7,7 / +6,9 % | +7,2 / +7,2 % |
| 6 | 10 | +7,3 / +6,6 % | +7,2 / +7,2 % | +7,3 / +6,6 % | +7,2 / +7,2 % |

**Giờ lên cảnh giới** đã chấm (ADR-186) là của người không đeo ngọc này và không đổi. Để tham khảo, với thạch anh cam đầy
đủ, giờ từ `realms.csv` chia cho 1,32 (cận dưới, vì các chặng đầu chưa đủ lỗ): cảnh giới 9 từ 819 còn khoảng 620 giờ,
cảnh giới 10 từ 1 540 còn 1 167, cảnh giới 11 từ 2 419 còn 1 832, cảnh giới 12 từ 3 451 còn 2 615.

**Chỗ tiêu vàng** vẫn lớn hơn vàng thêm của trân châu đầy đủ (32 % vàng quái) ở mọi dải của `gold-bands.csv`, ví dụ dải
8–19: thêm 295 so với tiêu 939; dải 75–155: thêm khoảng 306 nghìn so với tiêu khoảng 1,72 triệu. Trân châu giữ nguyên.

## Alternatives considered

- **Trần cho SM, TN, vàng.** Bỏ: chủ dự án muốn người cắm đủ được hưởng đủ.
- **Áp vàng lúc quái chết.** Bỏ: đống vàng chưa có chủ cuối cùng, và nhóm chia lúc nhặt.
- **Làm tròn mỗi lần.** Bỏ: thưởng nhỏ sẽ mất hẳn hoặc bị thổi phồng.
- **Chảy máu trong vũ khí.** Bỏ: 1–2 % cho tốc độ hạ quái tới +87,7 %, còn 0,04–0,1 % thì hiển thị thành +0,0 %.

## Consequences

- Cắt ngọc cho gấp đôi số viên, nên ghép lên cấp cao nhanh hơn.
- Ngọc đã khảm không đổi: byte trong lỗ giữ nghĩa cũ. Túi đã lưu đọc như trước.
