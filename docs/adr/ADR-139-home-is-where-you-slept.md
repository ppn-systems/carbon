# ADR-139: Nhà là nơi bạn ngủ

- **Date**: 2026-12-25
- **Status**: Accepted
- **Builds on**: [ADR-046](ADR-046-construction-upgrades.md), [ADR-119](ADR-119-no-readers-for-old-data.md), [ADR-126](ADR-126-waystone-choice-crypt-refill-and-shrines.md)
- **Scope**: `contracts/`, `server/`, `engine/`, `desktop/`, `resources/`; schema version 9

## Context

Nhà của cuộn giấy hồi hương và của đá dẫn đường là chiếc giường đầu tiên trong một tập hợp không thứ tự: ngủ ở giường khác không đổi gì, và sau khi khởi động lại có thể thành giường khác. Người về nhà được đặt giữa ô giường hay ô đá, cả hai đều đặc, nên bị đẩy ra một phía bất kỳ, kể cả xuyên qua tường. Nhặt đồ chỉ hỏi khoảng cách, không hỏi tường.

## Decision

- **D1 — Nhà là chiếc giường ngủ lần cuối.** Nằm xuống giường của mình, hay giường của người đã cho mình quyền trên nhà (`build_permissions`, ADR-046), thì giường đó thành nhà. Giường không ai xây không bao giờ là nhà. Khi nhà đổi, người chơi được báo một dòng hệ thống (`SystemNoticeKind.HomeSet = 110`). Nhà được lưu cùng nhân vật: thế giới và ô neo của giường (`characters.home_world`, `home_x`, `home_y`).
- **D2 — Giường ấy mất thì đi theo thứ tự cố định.** Giường bị phá, hay quyền bị lấy lại, thì nhà là giường của chính người chơi có thế giới, hàng, cột nhỏ nhất; không còn giường nào thì như cũ (đá dẫn đường, rồi Skyhaven). Thứ tự của tập hợp hay của kho dữ liệu không quyết định gì nữa.
- **D3 — Đến bên cạnh, không đến bên trong.** Thế giới đến tìm ô trống gần giường hay đá nhất (tối đa 3 ô mỗi chiều) mà không tường, cửa nào che, trước khi đặt người đến. Không có ô nào thì người đó đến quảng trường Skyhaven. (Từ [ADR-174](ADR-174-what-the-hand-reaches.md), ô đó còn phải cùng phòng, cùng tầng với giường hay đá.)
- **D4 — Tường che thì đồ nằm yên.** Nhặt theo lệnh, tự nhặt và thú đi nhặt đều hỏi cùng đường nhìn như rương và cửa. Đường nhìn tới đúng chỗ món đồ nằm; món nằm chung ô với vật đặc (đá, khoảng không, tường, trạm chế tạo, gốc cây) thì thấy được khi thấy ô đó. Nước sâu không che gì: khi một đầu ở trên nước sâu, đường nhìn đọc theo lưới như sinh vật dưới nước (`WaterSight`), nên chỉ đá, công trình và vật đặc che. (Câu về nước sâu được sửa bởi [ADR-144](ADR-144-what-stops-a-body-and-what-hides-a-target.md). Từ [ADR-174](ADR-174-what-the-hand-reaches.md), nhặt đồ theo luật của tay chứ không theo đường nhìn.)
- **D5 — Chuột giữa chọn đúng vật phẩm** đã được giải quyết bởi #622: bảng thu hoạch chỉ ở máy chủ (ADR-040), máy khách giữ `PropYields` và một test đối chiếu nó với bảng. ADR này không đổi gì thêm.

## Alternatives considered

- **Nút "đặt làm nhà" trên giường.** Bỏ: thêm một gói tin và một cửa sổ cho điều hành động ngủ đã nói.
- **Lưu nhà theo từng thế giới.** Bỏ: cuộn giấy chỉ đưa về một nơi.
- **Đẩy người ra sau khi đặt, như va chạm làm.** Bỏ: va chạm không biết bức tường ở phía nào.

## Consequences

- Cơ sở dữ liệu phiên bản 8 không được đọc (ADR-119).
- Người chưa từng ngủ từ phiên bản này về giường có hàng nhỏ nhất, không phải giường cũ nhất.
