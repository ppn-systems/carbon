# ADR-138: Một anh hùng, một kết nối

- **Date**: 2026-12-25
- **Status**: Accepted
- **Builds on**: [ADR-058](ADR-058-chat.md), [ADR-102](ADR-102-scheduled-world-boss.md), [ADR-103](ADR-103-farming.md), [ADR-124](ADR-124-fair-fights.md)
- **Scope**: `contracts/`, `server/`, `desktop/`, `resources/`

## Context

Vào cùng một nhân vật từ kết nối thứ hai làm kết nối cũ mất nhân vật mà không ai nói gì; client cũ tự nối lại và đá client mới, hai bên đá nhau mãi. Bạn bè, tổ đội và `/list` nghe "vào" rồi mới nghe "rời". Lần lưu sau chuyến đi bị lỗi thì client không được báo là mình đã đi. Chủ dự án giao phiên điều phối quyết.

## Decision

- **D1 — Kết nối mới nhất thắng.** Lần vào thế giới trả về các kết nối nó đã kết thúc. Kết nối cũ nhận `SystemNotice` loại `EnteredElsewhere = 108`, rồi server đóng nó (`SupersededSessionCloser`, không chặn tick hay cổng phiên). Client cũ ngừng nối lại, giữ đăng nhập đã nhớ và nói rằng nhân vật đang được chơi ở nơi khác; lối đi tiếp là về màn hình chính.
- **D2 — Người quan sát nghe đúng thứ tự.** Sự kiện vào và rời được ghi khi giữ cổng phiên, báo sau khi nhả cổng, theo đúng thứ tự, bởi một lớp (`PresenceAnnouncer`). Chỉ báo "vào" khi kết nối còn đang ở trong một thế giới.
- **D3 — Chuyến đi đã xảy ra thì luôn được báo.** Lưu lỗi hoặc hết giờ sau khi đã chuyển: nhân vật được đánh dấu chưa lưu, ghi log một lần, chuyến đi trả `Ok`, gói chuyển vùng không phụ thuộc hạn của yêu cầu. Thứ tự lưu của [ADR-103](ADR-103-farming.md) D9 giữ nguyên.
- **D4 — Săn kho báu và lễ hội đến sau chuyến đi.** Chúng được xếp hàng khi client đã biết mình ở thế giới nào (`RefreshPlayerVisibility`), không sớm hơn.

## Why the newest connection wins

Người chơi đang ngồi trước máy mới. Từ chối kết nối mới thì một kết nối treo (mất mạng, máy ngủ) khóa nhân vật cho đến khi hết giờ giữ. Kết nối cũ được báo lý do nên không tưởng là lỗi, và vì nó không tự nối lại nên hai bên không đá nhau.

## Why a journey is never taken back by a failed save

Trên server, nhân vật đã ở thế giới mới. Đưa về lại cũng phải lưu, lần lưu đó cũng có thể lỗi, và có thể phá thứ tự ô đất trước nhân vật. Bản ghi chưa lưu nằm chờ và được lưu ở lần flush sau; khóa túi giữ cho đến khi đó.

## Alternatives considered

- **Hỏi trước khi giành nhân vật.** Bỏ: thêm một vòng hỏi đáp và một trạng thái chờ cho việc hiếm gặp.
- **Báo người quan sát ngay dưới cổng phiên.** Bỏ: chat và bạn bè chạm kho dữ liệu, mọi lần vào ra sẽ xếp hàng sau chúng.

## Consequences

- Client cũ hơn không hiểu loại 108: nó hiện mã số rồi tự nối lại. Không giữ tương thích.
- Một lần vào ra có thể chờ người quan sát của lần trước báo xong, nhưng không chờ cổng phiên.
