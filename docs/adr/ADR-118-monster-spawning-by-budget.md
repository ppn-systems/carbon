# ADR-118: Quái sinh theo ngân sách quanh người chơi

- **Date**: 2026-12-24
- **Status**: Accepted
- **Builds on**: [ADR-026](ADR-026-server-secret-gameplay-entropy.md), [ADR-068](ADR-068-lunar-cycle-night-darkness-and-blood-moon.md), [ADR-076](ADR-076-procedural-cave-entrances-and-underground-caverns.md)
- **Scope**: `engine/Carbon.Creatures`, `engine/Carbon.Maps`, `server/Carbon.Application`, `resources/config/spawning.json`

## Context

`MonsterSpawnerSystem` chia thế giới thành ô 24 tile. Mỗi ô giữ tối đa 3 quái (đêm 5), mỗi 10 giây thêm một nhóm và nghỉ 60 giây sau khi có quái chết. Cách này có năm điểm yếu:

- Quái được hiện ra từ 12 tile. Màn hình 1920 điểm ở mức phóng mặc định thấy khoảng 15 tile mỗi bên, nên quái hiện ra trước mắt người chơi.
- Chỉ 64 người chơi đầu tiên của một thế giới được tính. Quanh những người còn lại không có quái, và quái ở đó biến mất vì "không có ai gần".
- Đuốc và đèn không có tác dụng, chỉ lửa trại ngăn quái.
- Đội đông người vẫn chia nhau 3 quái mỗi ô.
- Trạng thái của mỗi ô đã đi qua nằm lại trong bộ nhớ đến khi máy chủ tắt.

Minecraft dùng ngân sách quái theo người chơi, thử vị trí ngẫu nhiên ngoài tầm nhìn, chỗ sáng thì không sinh, ở xa thì biến mất. Nó cũng để mặt đất ban ngày gần như không có quái. Carbon lên cấp bằng đánh quái cả ngày, và cấp của quái đi theo khoảng cách tới gốc thế giới, nên điểm đó không dùng được.

## Decision

- **D1 — Ngân sách thay cho ô.** Mỗi người chơi có một ngân sách quái trong vòng sinh. Một vị trí được sinh khi có ít nhất một người chơi gần đó chưa đủ ngân sách. Quái tính cho mọi người chơi ở gần nó. Mỗi người đứng cùng khu vực cộng thêm nửa ngân sách, tối đa gấp ba. Đêm và Trăng Máu nhân ngân sách như đã nhân mật độ.
- **D2 — Sinh ngoài màn hình.** Quái sinh ngoài khung nhìn mà máy chủ gửi cho mọi người chơi. Ngoại lệ duy nhất là lần đầu vào một thế giới, để quanh người chơi không trống.
- **D3 — Nhịp theo chỗ trống.** Khu vực càng trống thì sinh càng nhanh, gần đủ thì chậm lại. Không còn thời gian nghỉ riêng sau khi quái chết. Tốc độ bù có trần, để đứng một chỗ đánh không lời hơn trước.
- **D4 — Ánh sáng ngăn quái.** Lửa trại, đuốc, đèn, lò sưởi và lò nung đang cháy tạo vùng sáng, quái thường không sinh trong đó. Bán kính nằm trong config. Quái ở ngoài vẫn đi vào được. Ánh sáng cầm tay không tính.
- **D5 — Ngày và đêm khác nhau.** Ban ngày vẫn có quái ở mọi cấp. Loài đêm (trọng số ban ngày bằng 0) chỉ sinh vào ban đêm và trong hang; khi trời sáng chúng rời đi lúc không ai nhìn thấy và không đang đánh. Loài mà nhiệm vụ cần luôn có ban ngày.
- **D6 — Biến mất ngẫu nhiên.** Quái không đánh ai và ngoài tầm nhìn của mọi người biến mất ngay khi ở quá xa, và biến mất ngẫu nhiên khi ở xa vừa. Nhờ vậy ngân sách đi theo người chơi. Boss, quái sự kiện, lính canh kho báu và quái của trận đấu không theo luật này.
- **D7 — Không giới hạn số người chơi**, cả cho quái thường và hang boss.
- **D8 — Bỏ hẳn cách cũ.** Các trường theo ô trong `spawning.json` bị xóa. File có trường cũ bị từ chối như mọi trường lạ.

Giữ nguyên: bảng loài theo quần xã và độ sâu nước, cấp theo khoảng cách, hạng, tinh anh, bầy, vùng an toàn, hang boss, và khóa ngẫu nhiên bí mật (ADR-026).

## Alternatives considered

- **Chép nguyên Minecraft.** Bỏ: ban ngày không có quái thì không lên cấp được, và trần chung cả máy chủ làm nơi đông người lấy hết quái của nơi khác.
- **Giữ ô, chỉ sửa khoảng cách và số người.** Bỏ: đội đông, ánh sáng và bộ nhớ vẫn không được giải quyết.
- **Khối sinh quái (spawner) đặt trong hang.** Để sau: cần nội dung và cách phá riêng.

## Consequences

- Người chơi dọn sạch chỗ mình đứng phải đi tiếp hoặc đợi quái từ ngoài đi vào.
- Căn cứ có đủ đèn thì yên, căn cứ tối thì không.
- `spawning.json` của máy chủ tự sửa phải viết lại phần mật độ.
