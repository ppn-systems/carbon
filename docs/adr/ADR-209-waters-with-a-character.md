# ADR-209: Vùng nước có cá tính

- **Date**: 2026-12-28
- **Status**: Accepted (owner duyệt ngày 2026-12-28, prompt 388)
- **Scope**: `contracts`, `engine`, `server`, `desktop`, `resources`, `tools/balance-sim`, `tools/screenshots`
- **Amends**: [ADR-083](ADR-083-fishing.md) (D4–D7), [ADR-196](ADR-196-mid-and-late-game-fishing.md) (D2–D5) và [ADR-208](ADR-208-a-fish-that-fights.md) (D4, D6, D8, D11)

## Context

Mọi lượt câu cho đúng một con, con nào cũng như con nào, và vùng đất chỉ đổi được hai loài. Owner muốn con nặng thì đáng giá hơn và khó kéo hơn, mỗi vùng đất có cá riêng, lưỡi câu thỉnh thoảng mắc rác, và có mồi.

## Decision

- **D1 — Cân nặng.** Mỗi loài có `minGrams` và `maxGrams` trong `fishing.json`. Server quay cân lúc giật: cỡ (nhỏ, vừa, lớn, khổng lồ) theo tỉ lệ của cần (`rods[].sizes`) và mồi, rồi đều trong khoảng của cỡ (`size`). Cân đi theo gói tin bằng gam, hiện bằng kg một chữ số thập phân, dưới 1 kg thì bằng gam. Trước khi lên cá không gói tin nào nêu cân.
- **D2 — Cân không nằm trên vật phẩm.** Cỡ quyết định số con vào túi: nhỏ và vừa 1, lớn 2, khổng lồ 3. Cá vẫn xếp chồng, save của túi không đổi. Túi không đủ chỗ cho cả mẻ thì cả mẻ rơi xuống chân.
- **D3 — Nặng thì khó hơn.** Cân cộng vào `difficulty` của ADR-208 tối đa `size.difficultyAtGreatest`, cỡ khổng lồ cộng thêm `size.giantDifficulty`. Đường đi của cá vì thế nói được ít nhiều về cỡ của nó; chấp nhận như ADR-208 D4.
- **D4 — Bảng tên.** Sau khi lên cá: tên, cân, cỡ, "hoàn hảo", "kỷ lục mới". Một cuộc hoàn hảo nâng cỡ một bậc, cao nhất là khổng lồ. Người đứng xem thấy cá lớn được giơ lên to hơn. Khi bảng tên đang hiện, tin nổi (toast) dời xuống nửa dưới màn hình và tin "nhận được vật phẩm" không hiện, để không gì đè lên bảng.
- **D5 — Kỷ lục.** Con nặng nhất của mỗi loài được giữ theo nhân vật cùng codex (cột `fish_records_blob`), hiện ở mục codex của loài đó. Không tăng số phiên bản schema (xem D11).
- **D6 — Cá của từng vùng.** Mười hai loài mới (mã 533–544), mỗi vùng đất một loài, chỉ cắn ở vùng đó, ở tầng nước đứng bờ câu tới được, rải theo cần và giờ. `frost_salmon` thuộc đài nguyên và đỉnh núi, `magma_bream` thuộc đất tro. Mỗi loài mới ít nhất hai công thức (283–290), theo ADR-083 D5.
- **D7 — Rác.** Năm món (545–549): giày cũ, cành cây ngâm nước, chai vỡ, lon gỉ, lưới rách. Tỉ lệ theo độ sâu (bờ 18 % đến vực 3 %) nhân với hệ số của cần (`rods[].rubbish`; cần gỗ 0,8 nên ở bờ còn khoảng 14,4 %). Rác không giằng co, không tính cho nhiệm vụ, thành tích, bản đồ kho báu hay kỷ lục, và vẫn làm mòn cần; nó vẫn vào danh mục vật phẩm đã thấy như mọi món đã vào túi. Bàn chế tạo đổi rác ra một ít vật liệu thường (278–282). Người mua cá (`provisioner`) cũng mua rác, mỗi món 1 vàng.
- **D8 — Mồi.** Bốn loại (550–553), chế theo mẻ tám (274–277): giun (chờ ngắn hơn khoảng một phần ba), tôm (cá hiếm cắn nhiều hơn, chờ ngắn hơn chút), mồi nặng (cá to hơn), mồi êm (vùng lưới rộng hơn). Lần quăng lấy loại mồi đầu tiên trong túi, hotbar trước. Mồi mất khi cá cắn, không mất khi lượt bị hủy. Mồi của thú cưng không móc được. Client hiện cạnh phao mồi đang dùng và số còn lại.
- **D9 — Vàng.** `FishingRewardModel` tính cả cỡ, rác, mồi và giá nguyên liệu làm mồi. Giới hạn của ADR-083 D6 giữ nguyên (sàn 18 %, trần 50 %), tính cả khi dùng mồi tốt nhất và khi mưa.
- **D10 — Giá theo độ khó.** Trong các cá riêng của một cần, con khó hơn không niêm yết rẻ hơn (bằng thì được); cá mái chèo đắt nhất. Riêng cần gỗ còn lệch: cá rô sông giá 3 đứng giữa các cá khó hơn giá 2. Người bán không trả gì cho cá giá 2, nên hạ cá rô xuống 2 thì nấu lời hơn bán thẳng, còn nâng các cá khó hơn lên 3 thì cần gỗ vượt xa trần 50 %. Để giữ giá mà món ăn không mất giá trị gốc, hầm cá đầm cỏ ra hai bát và phi lê sông rừng ra ba miếng.
- **D10 — Số chỉ ở server.** Trọng số, tỉ lệ cỡ, tỉ lệ rác và số của mồi nằm trong `fishing.json`; không gói tin nào gửi chúng.
- **D11 — Không tương thích ngược.** Theo lời owner ngày 2026-12-28: không tăng số phiên bản nào, không viết reader, migration hay fallback cho dữ liệu cũ.

## Vì sao bán được rác buộc phải đổi số

Người bán chỉ trả 35 % giá gốc và làm tròn xuống, nên rác bán được 1 vàng phải có giá gốc 3. Công thức tháo rác cho nhiều vật liệu hơn theo đúng tỉ lệ đó, để giá gốc vào bằng giá gốc ra: tháo rồi bán hay chế tiếp không lời hơn bán thẳng.

Một vàng mỗi món rác, mà rác lên nhanh vì không phải giằng co, đẩy thu nhập của cần thấp vượt trần. Bốn số được chỉnh để giữ giới hạn:

- `river_perch` trọng số 32 xuống 13;
- hệ số rác của cần gỗ 1,0 xuống 0,8 (thấp hơn nữa thì cần gỗ không qua được sàn 18 % của `Carbon.BalanceSim.Tests`);
- tỉ lệ cỡ của cần tinh thể `[74, 12, 10, 4]` thành `[84, 8, 5, 3]`;
- một món ăn dùng thêm một con cá, để nấu không lời hơn bán sống.

Những loài cá sống rẻ nhất (`minnow`, `mud_carp`, `silver_herring` và các loài giá 2) vẫn bán được 0 vàng ở người mua, trong khi rác bán được 1. Đây là chủ ý: các loài đó để nấu. Cho mỗi con 1 vàng sẽ đưa cần gỗ lên khoảng 345 vàng mỗi giờ, so với trần 107.

## Alternatives considered

- **Cân nằm trên vật phẩm.** Bỏ: mất xếp chồng và đụng mọi túi, rương, giao dịch, thư.
- **Mất mồi lúc quăng.** Bỏ: bị đánh là mất mồi oan.
- **Rác không bán được.** Bỏ: owner muốn dân làng mua.
- **Cá sống rẻ nhất cũng bán 1 vàng.** Bỏ: vượt trần (xem trên).
- **Nới trần hay sàn.** Bỏ: giới hạn là của owner.

## Consequences

- Câu cá có lúc được ba con một lần, có lúc được cái giày.
- Cá rô sông cắn ít hơn hẳn so với sau ADR-208.
- Client bị sửa đoán được cỡ cá phần nào qua đường đi (D3).
- Database tạo từ bản trước không đọc được codex (D11).
- Chưa ai bán mồi; mồi chỉ chế được.
