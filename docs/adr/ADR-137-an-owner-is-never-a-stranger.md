# ADR-137: Chủ máy chủ không bao giờ là người lạ, và lệnh của người vận hành chạy đến cùng

- **Date**: 2026-12-25
- **Status**: Accepted
- **Scope**: `contracts`, `server`, `desktop`
- **Amends**: [ADR-065](ADR-065-slash-commands-and-rbac.md)

## Context

`CARBON_OWNER_ACCOUNTS` liệt kê tên. Tên chưa có tài khoản thì client nào cũng đăng ký được, và mỗi database mới (ADR-119) mở lại khoảnh khắc đó mà không cảnh báo gì. Lệnh của người vận hành cũng hỏng đúng lúc máy chủ gặp sự cố: `/stop` lưu trước rồi mới xin tắt, một lỗi lưu được báo là gõ sai cú pháp, giới hạn 5 giây của packet cắt ngang `/save` và `/backup`, `/ban` dừng nửa chừng khi kho token lỗi, và quy tắc cấp bậc có lỗ hổng.

## Decision

- **D1 — `/stop` chỉ dừng.** Nó xin tắt máy ngay sau khi câu trả lời đã gửi; chính việc tắt máy lưu thế giới.
- **D2 — Lỗi có lời riêng.** `Failed` nói rằng lệnh không thực hiện được và lý do nằm trong log. `InvalidSyntax` chỉ dành cho điều binder từ chối.
- **D3 — Lệnh đã bắt đầu thì chạy đến cùng.** Handler nhận packet, khởi động lệnh rồi trả về; câu trả lời đi qua `ICommandAnswerPort`, mang sequence id của yêu cầu. Chỉ việc máy chủ tắt mới kết thúc lệnh. Mỗi kết nối một lệnh tại một thời điểm; lệnh thứ hai nhận `RateLimited`. `/save` và `/backup` gửi `CommandStarted` khi quá hai giây.
- **D4 — Cấm trước, dọn sau.** Ghi cờ, đưa người chơi ra khỏi thế giới và ngắt kết nối, rồi xoá các lần đăng nhập đã ghi nhớ. Bước nào cũng chạy dù bước khác lỗi; bước lỗi được nêu bằng `BanStepFailed`. Đổi mật khẩu (ADR-127) giữ thứ tự của nó.
- **D5 — Một quy tắc cấp bậc.** Ai đổi vị thế của người khác (mute, unmute, kick, ban, unban, role, op, deop) phải cao hơn hẳn cả mục tiêu lẫn role được trao. Console cao hơn tất cả. Vì vậy không ai tự đổi vị thế của mình. God mode, creative và bay mất cùng lúc với role cho phép chúng.
- **D6 — Tài khoản là tài khoản.** Tên đưa cho `op`, `deop`, `role`, `ban` là tài khoản cùng tên trước; nhân vật đang online chỉ được tính khi không tài khoản nào mang tên đó. Nếu cả hai tồn tại và khác nhau thì trả `AccountAmbiguous` và không đổi gì. Selector `@` vẫn chỉ nhân vật.
- **D7 — Chủ máy chủ không bao giờ là người lạ.** Khi khởi động, máy chủ tạo mọi tài khoản chủ còn thiếu với mật khẩu ngẫu nhiên từ nguồn an toàn, ghi mật khẩu vào `owner-<tên>.txt` cạnh `server.ini`, chỉ người dùng của máy chủ đọc được. Log nêu tên file, không bao giờ nêu mật khẩu, và liệt kê các chủ ở mỗi lần khởi động. Tài khoản đã có thì giữ nguyên. Chơi đơn không tạo gì.
- **D8 — `/tp` nói lý do.** Hành trình bị thế giới từ chối (tháp, vết nứt, chiến trường) trả `JourneyRefused` kèm lý do.

Các giá trị mới của `CommandFeedbackCode` là `Failed`, `BanStepFailed`, `AccountAmbiguous`, `JourneyRefused` và `CommandStarted`. Không có packet hay opcode mới.

## Alternatives considered

- **Ai đăng ký trước người đó là chủ (như cũ).** Bỏ: người lạ chiếm được máy chủ ngay khi database mới.
- **Chỉ cảnh báo trong log.** Bỏ: cảnh báo không ngăn được việc đăng ký, và người vận hành hay đọc log sau khi đã muộn.
- **Mã nhận quyền (claim code).** Bỏ: cần luồng đăng ký riêng ở client và một packet mới; một mật khẩu trong file đạt cùng mục đích bằng đường đăng nhập đang có.

## Consequences

- Người vận hành phải đọc file `owner-<tên>.txt`, đăng nhập rồi đổi mật khẩu ở Settings, Account, và nên xoá file.
- Client bản cũ không hiển thị được các mã mới; không có đường lùi.
- Owner không còn tự `/deop` hay trao role owner được; chỉ console làm được.
