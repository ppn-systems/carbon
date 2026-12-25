# ADR-134: Quái vật *đến*, và trùm có màn ra mắt

- **Date**: 2026-12-25
- **Status**: Accepted
- **Scope**: `contracts`, `engine`, `server`, `desktop`, `resources`
- **Amends**: [ADR-067](ADR-067-actor-visual-effects-and-structure-damage-replication.md)

## Context

Mọi quái vật ra đời theo một cách: client làm nó hiện dần trong 0,25 giây, và nó được đánh ngay ở tick kế tiếp. Trong thế giới mở không ai thấy điều đó. Nhưng đợt quái và trùm của tháp và vết nứt, tay sai trùm gọi, lính canh kho báu, trùm thế giới, trùm hang và `/summon` đều sinh ra trước mắt người chơi. Trùm vết nứt còn sinh ở góc phòng, ngoài cửa sổ nhìn.

## Decision

- **D1 — Đến là một trạng thái của mô phỏng.** `AiState.Arriving`: đứng yên, quay về mục tiêu, không bắt đầu đòn đánh nào cho tới khi hết số tick; sau đó nhận trạng thái nó được sinh ra để làm. Bị đánh hay được gọi giúp thì nhận mục tiêu nhưng không rút ngắn thời gian. Vẫn bị đánh và vẫn chết được. Choáng hoặc bị giữ thì đồng hồ đến cũng dừng, như mọi việc khác của bộ não.
- **D2 — Một quy tắc thời gian.** 0,6 giây cho quái thường, 2,0 giây cho trùm, khai báo bằng giây trong `Carbon.Creatures` và đổi ra tick theo đồng hồ của thế giới.
- **D3 — Một giá trị mô tả ca sinh.** `MonsterFactory.Spawn` nhận `MonsterBirth`; giá trị ấy nói ca sinh có được nhìn thấy hay không. Được thấy: đợt quái và trùm của phòng thử thách, tay sai, lính canh kho báu, trùm thế giới, trùm hang, `/summon`. Không: bộ sinh quái của thế giới mở và quân công thành.
- **D4 — Một bit, không packet mới.** `ActorVisualEffectMask.Arriving` là bit 11, bật đúng trong lúc trạng thái còn, có trong spawn và trong delta kết thúc nó.
- **D5 — Client chỉ diễn cho ca sinh nó thấy từ đầu.** Chỉ actor có bit ngay ở spawn đầu tiên mới được diễn; còn lại vẫn hiện dần như cũ. Bit tắt sớm thì hình kết thúc trong 0,1 giây. Spawn gửi lại không diễn lại.
- **D6 — Một kiểu chỗ đứng cho phòng 20 × 20.** Tháp và vết nứt dùng chung cửa vào, hàng quái và bốn chỗ của trùm: (10, 13), (10, 7), (5, 10), (15, 10). Trùm lấy chỗ đầu tiên cách mọi người ít nhất bốn ô; không còn chỗ như vậy thì lấy chỗ mà người gần nó nhất còn ở xa nhất.
- **D7 — Loài nói cách nó đến.** File art của mỗi loài quái bắt buộc có khoá `arrival` là `rise`, `leap`, `gather` hoặc `burn`; thiếu hoặc lạ thì bị từ chối kèm tên file, kể cả mod. Hình là hàm thuần của số giây, loài và nền đất; phần ngẫu nhiên trang trí lấy từ hash của actor, không bao giờ từ seed công khai.
- **D8 — Phần còn lại chỉ là trình bày.** Camera nghiêng về trùm, thẻ lượt tháp và vết nứt gập lại cho tới khi camera trở về, thanh trùm đợi tiếng gầm, điềm báo trùm thế giới (chỉ từ `WorldBossView`) và nhịp chuyển pha ở 70 % và 45 % máu đều nằm ở client. Reduce Motion bỏ nhảy, nghiêng và rung; Reduce Flashes bỏ nhấp nháy; Low bỏ ô bay. Tối đa 120 ô mỗi khung hình cho mọi ca đến và chuyển pha; điềm báo trùm thế giới có ngân sách riêng 200 ô, nên một đợt quái đến không làm mất vòng báo.

## Alternatives considered

- **Chỉ diễn ở client.** Bỏ: quái sẽ đánh khi hình còn đang chui lên khỏi đất, người chơi mất máu vì thứ chưa thấy.
- **Packet sự kiện "sinh ra".** Bỏ: thêm opcode và thêm một thứ tự phải giữ so với spawn; một bit trong mask đã có đủ nói điều đó và tự đúng với người đến muộn.
- **Bất tử khi đang đến.** Bỏ: biến màn ra mắt thành thời gian chờ; được đánh trước là phần thưởng cho người phản ứng nhanh.

## Consequences

- Đợt quái và trùm bắt đầu muộn hơn 0,6 và 2,0 giây; máu, sát thương, chiến lợi phẩm và đồng hồ của tháp và vết nứt không đổi.
- Mod có quái vật phải thêm `arrival` vào file art; không có đường lùi.
- Client bản cũ bỏ qua bit 11 và thấy quái đứng yên 0,6 giây.
- Chỗ đầu của trùm là (10, 13) chứ không phải (10, 12): ở zoom mặc định 1280×720 trùm cao nhất chỉ lọt trọn cửa sổ từ chỗ này khi camera đã nghiêng.
