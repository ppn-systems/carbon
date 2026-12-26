# ADR-127: Đổi mật khẩu và đăng xuất các thiết bị khác

- **Date**: 2026-12-24
- **Status**: Accepted (chủ dự án giao quyền quyết định, prompt 137)
- **Amends**: [ADR-037](ADR-037-login-flow-and-remember-me-tokens.md)
- **Scope**: `contracts/Carbon.Contracts.Identity`, `server/`, `desktop/`, `resources/localization/`, `tests/`

## Context

Người chơi bị lộ mật khẩu không có cách nào lấy lại tài khoản: không đổi được mật khẩu, không đóng được phiên của người khác. Token ghi nhớ đăng nhập (ADR-037) sống 30 ngày, và Nalix giữ danh tính của một kết nối bị rớt để nối lại (session resume).

## Decision

- **D1 — Gói tin.** C2S `PasswordChangeRequest` (`0x010B`, quyền `USER`, bắt buộc mã hóa): `CurrentPassword`, `NewPassword`. S2C `PasswordChangeResult` (`0x0114`): một mã `PasswordChangeCode` là `Ok`, `WrongPassword`, `InvalidNewPassword`, `SamePassword`, `TooManyTries` hoặc `Unavailable`. `WireProtocol.Version` không đổi.
- **D2 — Đăng xuất thiết bị khác** dùng cùng gói tin với `NewPassword` rỗng: mật khẩu giữ nguyên, phần còn lại giống hệt.
- **D3 — Luật.** Mật khẩu mới dài 6 đến 128 ký tự và khác mật khẩu cũ. Mật khẩu hiện tại đi qua cùng bộ chặn đăng nhập sai với đăng nhập (theo cặp tài khoản và địa chỉ, theo tài khoản và theo địa chỉ; nhập đúng chỉ xóa bộ đếm của cặp đó). Lần kiểm cũng phải được cùng cổng `LoginAttemptGate` với đăng nhập nhận, nên các yêu cầu gửi cùng lúc không được thử nhiều hơn khi gửi lần lượt. Ngoài ra mỗi tài khoản được thử tối đa 5 lần trong 15 phút, tính cả lần đúng. Thế giới chơi đơn trả `Unavailable`.
- **D4 — Một thao tác lưu trữ** `IAccountStore.TryChangePasswordAsync` ghi hash và salt mới và xóa mọi token ghi nhớ của tài khoản trong một giao dịch. Nó chỉ ghi khi salt cũ vẫn còn, nên hai lần đổi đồng thời không đè nhau.
- **D5 — Đóng phiên.** Máy chủ đóng mọi kết nối khác của tài khoản, rồi xóa token ghi nhớ lần nữa để token mà một phiên đang đóng vừa xin không sống sót. Một lần đăng nhập đang chạy khi mật khẩu đổi bị từ chối: đăng nhập bằng mật khẩu kiểm lại salt, đăng nhập bằng token hỏi lại cơ sở dữ liệu, không qua bộ nhớ đệm, xem token còn không. Sau khi chỉ đăng xuất (D2), tài khoản bị giữ ngoài trong thời gian của `/kick`, vì client kia còn giữ mật khẩu đúng và sẽ tự đăng nhập lại.
- **D6 — Nối lại phiên không mang theo danh tính.** Phiên được lưu để nối lại chỉ giữ khóa truyền tải; `UserId` bị bỏ và quyền không vượt quá mức của một kết nối vừa bắt tay (`ESTABLISHED`). Một kiểm thử máy chủ thật cho thấy trước đó kết nối được nối lại vẫn đang đăng nhập. Client luôn đăng nhập lại sau khi nối lại, nên không đổi gì cho người chơi. Nối lại khi kết nối cũ còn mở thì Nalix chuyển cả danh tính sang kết nối mới; vì vậy việc đóng kết nối của một tài khoản (đổi mật khẩu, đăng xuất thiết bị khác, `/ban`) duyệt mọi kết nối đang mở theo `UserId`, không theo danh sách đã đăng nhập.
  Cập nhật 2026-12-26 (prompt 320): máy chủ không còn nối lại phiên nào (bỏ `UseSessions` và `AnonymousSessionFactory`), nên không còn phiên lưu nào để giữ danh tính; client không nối lại được một phiên rồi đăng nhập trên đó. Phần còn lại của D6 giữ nguyên: đóng kết nối của một tài khoản vẫn duyệt mọi kết nối đang mở theo `UserId`.
- **D7 — Thiết bị thực hiện** vẫn đăng nhập. Client thay mật khẩu đang giữ trong bộ nhớ để tự nối lại, và xin token mới bằng `RememberTokenRequest` nếu nó đang ghi nhớ tài khoản này.
- **D8 — Nhật ký** ghi sự kiện kèm mã tài khoản, không bao giờ ghi mật khẩu hay token.

## Alternatives considered

- **Hai gói tin riêng cho đổi mật khẩu và đăng xuất.** Bỏ: cùng kiểm tra, cùng kết quả.
- **Trả token mới trong `PasswordChangeResult`.** Bỏ: `RememberTokenRequest` đã làm việc đó.
- **Đặt lại mật khẩu qua thư, xác thực hai lớp.** Ngoài phạm vi: chưa có dịch vụ gửi thư.

## Consequences

- Thiết bị khác phải đăng nhập lại.
- Trong thời gian của `/kick` sau khi chỉ đăng xuất, thiết bị thực hiện nếu rớt mạng cũng không tự đăng nhập lại được và phải đăng nhập bằng tay.
