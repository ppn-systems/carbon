# ADR-132: Một lệnh chỉ được mô tả một lần

- **Date**: 2026-12-25
- **Status**: Accepted
- **Scope**: `contracts`, `server`, `desktop`

## Context

Tham số của một lệnh chat đang được viết ở ba nơi. Máy chủ có một chuỗi usage, mỗi thân lệnh lại chép chuỗi đó và tự đọc `Args`. Client giữ một bảng riêng theo tên lệnh và bảng này đã tụt lại: `/gamemode`, `/moon`, `/season`, `/event`, `/stop`, `/report` không gợi ý gì, `/role` gợi ý sáu tên cố định bất kể `roles.json`.

## Decision

- **D1 — `CommandShape` là mô tả duy nhất.** Nằm trong `Carbon.Contracts.Social/Commands`: một hoặc nhiều dạng, mỗi dạng là danh sách tham số. Tham số có tên, bắt buộc hoặc tùy chọn, nhận các từ cố định, một loại giá trị, hoặc cả hai.
- **D2 — Một dạng viết duy nhất**, đi trong phần thứ ba của mỗi mục `CommandTreeSync` (`name|alias|phần ba`). Opcode và packet giữ nguyên.

  ```text
  phần ba = "=" dạng *( ";" dạng )  |  "#" mô tả
  dạng    = [ tham_số *( " " tham_số ) ]
  tham_số = "<" thân ">" | "[" thân "]"          ; <> bắt buộc, [] tùy chọn
  thân    = tên ":" lựa_chọn *( "|" lựa_chọn )
  lựa_chọn = từ | "$" loại
  ```

  Trong `tên` và `từ`, các ký tự `\ | $ < > [ ] ; :` và khoảng trắng được thoát bằng `\`, nên một từ không bao giờ đọc nhầm thành loại. `"#"` đứng trước mô tả của lệnh mod: phần sau nó không bao giờ được phân tích. Chuỗi hỏng cho ra không có shape, không ném ngoại lệ.
- **D3 — Loại giá trị:** `player`, `players` (selector), `name` (tên nhân vật, không selector), `account`, `item`, `monster`, `effect`, `enchantment`, `world`, `destination` (người chơi hoặc thế giới), `targets` (người chơi hoặc sinh vật, gồm `@e`), `place`, `coordinate`, `number`, `text`.
- **D4 — Máy chủ đọc tham số ở một nơi.** `CommandBinder` đặt các từ đã gõ lên các dạng và đưa cho thân lệnh một `CommandArguments` hỏi theo tên. Usage, thừa từ, số ngoài khoảng và "console phải nêu người chơi" được trả lời tại đó bằng các mã feedback hiện có. Quy tắc giá trị (khoảng số, từ được chấp nhận) chỉ ở máy chủ. Cách viết một tham số cho người đọc (`<tên>`, `[tên]`, khi nào liệt kê các từ) chỉ có ở `CommandUsageText`; client chỉ cho biết tên gọi theo ngôn ngữ của người chơi.
- **D5 — Mỗi bảng từ thuộc về kiểu đọc nó**, nên shape không thể mời một từ máy chủ từ chối. Tên role lấy từ role catalog lúc dựng cây lệnh; tên địa điểm lấy từ một danh sách trong `Carbon.Maps`.
- **D6 — Client không biết động từ nào của máy chủ.** Gợi ý suy ra từ các dạng còn khớp; mỗi loại có một nguồn giá trị. Lệnh riêng của client cũng có shape. Lệnh mod hiện mô tả và không gợi ý. Phía trên ô chat, mỗi dạng còn khớp chiếm một dòng riêng; popup không cao thêm, danh sách gợi ý bên dưới ngắn lại.
- **D7 — Hai đầu đổi cùng lúc.** Không có đường lùi cho client hay server cũ.

## Alternatives considered

- **Gửi chuỗi usage và để client phân tích.** Bỏ: `<a|b>` không phân biệt được từ với loại.
- **Thêm trường vào packet.** Bỏ: phần ba đã đủ, packet và opcode không cần đổi.

## Consequences

- Client bản cũ hiện chuỗi shape thô; theo D7 điều này được chấp nhận.
- Từ thừa trước đây bị bỏ qua nay bị từ chối bằng `InvalidSyntax`.
- Thêm một lệnh máy chủ chỉ cần khai báo dạng của nó; client tự gợi ý.
