# ADR-169: Người khác thấy gì ở bạn

- **Date**: 2026-12-26
- **Status**: Accepted (theo ủy quyền của owner, prompt 330)
- **Scope**: `contracts/Carbon.Contracts.Entities` (`EntitySpawn`, `ActorVisualEffectMask`), `server/Carbon.Application/World/{Replication,Projectiles,Combat}`, `server/Carbon.Host` (sink gửi thực thể), `engine/Carbon.Combat`, `desktop/`
- **Amends**: [ADR-067](ADR-067-actor-visual-effects-and-structure-damage-replication.md) (D1: thêm hai bit; D2: một dòng được gửi lại)

## Context

Lô delta của thực thể đi qua UDP khi có, nên có thể mất hoặc đến muộn. Một thực thể vừa đổi rồi đứng yên không được nói lại: con quái dừng trong một lô bị mất thì trên máy khách vẫn đi tiếp, dấu trạng thái đã hết trong lô bị mất thì vẫn còn. Một lô đến muộn ghi đè trạng thái mới hơn. Suy yếu và mù không hiện trên người khác. Máy khách đoán phe của một phát bắn từ số hình của nó, nên phát bắn của đối thủ trong đấu tay đôi và chiến tranh bang hội trông như của bạn. Một đòn vào người không nhìn thấy lại hiện số trên chính nhân vật của mình.

## Decision

- **D6 — Lời cuối được nói ba lần.** Một thực thể đã đổi rồi đứng yên được gửi lại, đúng như lúc gửi, ở tick thứ 3 và thứ 15 sau lần đổi cuối (`TickChanges`, lịch nằm ở `RepeatTimetable`). Một thay đổi mới bắt đầu đếm lại. Dòng và vị trí của chính người quan sát theo cùng luật. Gửi lại không phải là thay đổi: không lần lưu nào nợ thêm. Thực thể đứng yên từ trước không tốn gì. Mọi thứ đổi một thực thể trong tick (hồi máu, nhặt đồ, luyện kỹ năng, chỉ số theo trang bị, đền, hành trình, người ở lại) chạy **trước** lượt kể (`player-observation`), để người được phục vụ trước không bỏ lỡ thay đổi của người sau.
- **D7 — Lời cũ hơn không được nghe.** Máy khách nhớ tick của dòng cuối cùng đã nhận cho từng thực thể, và từ chối nguyên cả một dòng cũ hơn (không phải cả lô). Cùng tick thì nhận, vì một tick có thể đến trong nhiều lát. Máu của chính mình và phép sửa vị trí từ chối theo cùng cách. Một chuyến đi hay một liên kết mới quên tick đó. `EntitySpawn` không mang tick, nên một dòng chỉ được so với các dòng.
- **D8 — Suy yếu và mù hiện trên người khác.** `ActorVisualEffectMask.Weakened` (bit 12) và `Blinded` (bit 13), theo khóa `weakness` và `blindness`. Suy yếu là một lưỡi kiếm gãy nhỏ treo bên vai; mù là một dải tối trước mắt với vài ô khói. Mỗi dấu phân biệt được khi in một màu mực, đứng yên khi bật giảm chuyển động, và một thực thể vẫn không quá 30 quad. Không có âm thanh.
- **D9 — Phe của một phát bắn do máy chủ nói.** `EntitySpawn` thêm một byte cuối `IsHostile`: đúng với phát bắn của quái và của đối thủ trong trận của chính người quan sát; sai với phát của mình, của đồng đội, với người đứng xem và với thực thể không phải phát bắn. Máy chủ trả lời riêng cho từng người quan sát (`ShotSides`); người bắn không được gửi đi. Máy khách vẽ viền đỏ (prompt 325) theo byte này, không theo số hình.

Không có opcode mới. Phiên bản giao thức theo [ADR-073](ADR-073-pre-release-protocol-version-baseline.md).

## Alternatives considered

- **Gửi delta qua kênh tin cậy.** Bỏ: một gói mất làm các gói sau đứng chờ, và vị trí cũ không còn giá trị.
- **Gửi mọi thực thể mỗi tick.** Bỏ: băng thông tăng theo số thực thể đứng yên, phần lớn thời gian là vô ích.
- **Xác nhận từ máy khách cho từng lô.** Bỏ: thêm một gói chiều ngược và trạng thái theo từng người cho một lỗi mà hai lần gửi lại đã che được.
- **Gửi người bắn trong `EntitySpawn` để máy khách tự suy.** Bỏ: máy khách phải biết luật trận đấu, và biết nhiều hơn mức cần.

## Consequences

- Mất cả ba lần gửi của cùng một trạng thái thì máy khách vẫn sai cho đến thay đổi kế tiếp.
- Băng thông, đo với 50 người đứng gần nhau: lần gửi lại thêm 420 đến 652 byte mỗi giây mỗi người, không thêm khung nào; là 0,9 % đến 2,0 % khi người chơi có đi, và 3,1 % khi cả 50 người đứng yên ([performance.md](../technical/performance.md)). `EntitySpawn` thêm 1 byte.
- Hai bit còn lại của mặt nạ (15) trống; bit 14 thuộc [ADR-187](ADR-187-a-journey-takes-time.md).
