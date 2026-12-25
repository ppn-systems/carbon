# ADR-135: Người khác thấy người chơi đang làm gì

- **Date**: 2026-12-25
- **Status**: Accepted (theo ủy quyền của owner, prompt 223)
- **Scope**: `contracts`, `server`, `desktop`

## Context

Client chỉ biết một người chơi khác vung tay khi có `CombatHit`, nên đòn vào không khí, nhát rìu vào cây, bữa ăn, việc xây, việc đồng áng đều vô hình. Client của chính người chơi thì tự đoán độ dài của từng động tác, và đoán khác với những gì người khác thấy.

## Decision

- **D1 — Một act là một hình ảnh, không phải luật chơi.** `PlayerAct` (`byte`): `Swing`, `Eat`, `Drink`, `Reach`, `Hammer`, `Fell`, `Till`, `Sow`, `Pour`, `Pluck`, `Dig`, `Kneel`. Không có act nào đổi trạng thái, và mất một act không hỏng gì.
- **D2 — Packet `PlayerActed` (S2C, `0x123F`)**: `NetworkId` (`ulong`), `Act`, `ItemId` (`ushort`, món đang cầm), `AimX`, `AimY` (`float`). Đi trên stream, như các sự kiện chiến đấu. Nó không mang nội dung rương, quyền, hay gì khác về nơi được tác động.
- **D3 — Người nhận** là những người đang biết người chơi đó (AOI), trừ chính người đó.
- **D4 — Một lớp duy nhất quyết định.** `PlayerActs` ghi vào outbound buffer của tick. Mỗi người chơi tối đa một act trong một tick, và không lặp lại cùng một act khi act trước còn đang diễn.
- **D5 — Lệnh nào là act gì** nằm trong một bảng, `PlayerActTable`, liệt kê mọi `WorldCommandKind`. Lệnh bị từ chối không có act. Feature service không biết gì về hình ảnh; rương và lò chỉ báo "lệnh đã thành công".
- **D6 — Độ dài của act** là một luật chung, `PlayerActDurations` trong `contracts`: server dùng để không lặp, client dùng để vẽ. Đòn đánh có bảng thời gian riêng của hero vẫn theo bảng đó.
- **D7 — Người chơi vung tay theo act, không theo `CombatHit`.** `CombatHit` chỉ còn làm pet vung. Quái theo các pha tấn công của nó.
- **D8 — Act của chính mình bắt đầu ngay lúc bấm**, không chờ server. Yêu cầu bị client chặn trước khi gửi thì không có act.
- **D9 — Hai đầu đổi cùng lúc.** Không có đường lùi cho client hay server cũ.
- **D10 — Uống và ăn.** Đồ có tag `potion` là `Drink`; thức ăn, và đồ hồi máu khác, là `Eat`. Cuộn giấy, bản đồ, tù và, thính thuần thú và pháo hoa không phải act; client vẫn diễn cho chính người dùng như trước. Một lần dùng hay đặt đồ được nhìn thấy thế nào là một luật ở `engine/` (`ItemActRules`), cả server và client cùng hỏi.
- **D11 — Những chỗ không đi qua lệnh.** Nhặt đồ dưới đất là `Pluck`, được báo từ tick khi nhặt xong. Phát bắn không phải `Swing`: nó đã được thấy qua cast. Nhổ cây trồng (`FarmClear`) và đặt ô ruộng là `Till`. Mở rương bang hội là `Reach`, như rương thường.
- **D12 — Âm thanh và đòn đánh.** Chỉ `Hammer` trên một ô mới có tiếng đặt công trình; sửa hay nâng cấp đồ đang cầm đã có tiếng riêng. Chỉ một cú vung mới được nhận là đã đánh trúng vật trên bản đồ; act không phải cú đánh.

## Alternatives considered

- **Suy act ở client từ các thay đổi của thế giới** (cây mất, công trình xuất hiện). Bỏ: không biết ai làm, và nhiều việc không đổi gì nhìn thấy được.
- **Phát lại lệnh cho người xung quanh.** Bỏ: lộ tham số của lệnh và buộc client hiểu mọi lệnh.
- **Một trường act trong entity delta.** Bỏ: một sự kiện ngắn trong trạng thái cần thêm bộ đếm để phân biệt hai lần giống nhau.
- **Kênh datagram.** Bỏ cho đến khi số đo cho thấy stream không chịu được.

## Consequences

- Client của mình có thể diễn một act mà server sau đó từ chối.
- Phát bắn vẫn được thấy qua `SkillCastBroadcast`; skill không đổi.
- Thêm một `WorldCommandKind` thì phải nói trong bảng nó là act nào, hoặc không là act nào.
- Hình và âm riêng cho từng act là việc của phần 2 prompt 223; trước đó các act mượn clip gần nhất.
- Chi phí đo bằng `Carbon.LoadBots`, 50 bot trong 300 s trên 4 CPU, mỗi bên một lượt, `master` `ffc0319e` so với nhánh này đã gộp nó: gửi mỗi client 36,10 → 37,55 KiB/s (+4 %), tick p99 8,37 → 8,87 ms, không tick nào quá hạn ở cả hai.
