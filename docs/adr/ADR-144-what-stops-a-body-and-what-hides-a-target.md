# ADR-144: Vật cản chân và vật che mắt là hai câu hỏi

- **Date**: 2026-12-26
- **Status**: Accepted (by delegation of the owner)
- **Amends**: D14 của [ADR-032](ADR-032-water-depth-tiers-swimming-diving-and-underwater-life.md) (đường nhìn của sinh vật nước), câu về nước sâu trong D4 của [ADR-139](ADR-139-home-is-where-you-slept.md)
- **Scope**: `engine/`, `server/`; không đổi gói tin, dạng lưu hay `GeneratorVersion`

## Context

Một `Raycast` trả lời cả "tôi đi thẳng tới đó được không" lẫn "tôi thấy, đánh, bắn tới đó được không", nên nước sâu che được mục tiêu như một bức tường. Mỗi chỗ cần khác đi thì tự làm lối vòng riêng (đọc lưới của sinh vật nước, đi từng ô tới mép nước), và các lối vòng ấy không đồng ý với nhau.

## Decision

- **D1 — Một lần đi qua các ô, hai luật.** `IWorldPhysics2D` có `RaycastSight` và `RaycastWay(terrainMask)`. Việc đi qua ô nằm ở một chỗ (`WorldRaycast`), mỗi luật là một kiểu giá trị, nên không cấp phát và không gọi ảo theo từng ô.
  - **Đường nhìn**: đá và khoảng không, bậc cao thấp, vật đặc (gốc cây), công trình đặc che. Nước không bao giờ che, ô có sàn cầu cũng không che vì nền bên dưới; cạnh sàn cầu, bậc cao thấp được tính ít như khi đi.
  - **Đường đi** của một thân, theo terrain mask của nó: cái gì chặn thân ấy khi nó di chuyển. Sàn cầu là đất với mọi thân trừ sinh vật nước, vốn theo đúng luật di chuyển của chúng.
- **D2 — Ai ra đòn cần thấy, ai bước đi cần đường.** Đường nhìn: đòn đánh, kỹ năng, điểm đặt kỹ năng trên đất, đạn, đấu tay đôi, thuần thú, thú đi nhặt, nhặt đồ (từ [ADR-174](ADR-174-what-the-hand-reaches.md), nhặt đồ theo luật của tay), quăng câu, đòn của quái và quyết định ra đòn. Đường đi theo mask: lướt (dash), việc lái và khoảng trống của quái trên cạn lẫn dưới nước. Đường đi thẳng của quái được tính như khi đứng trên đất, kể cả lúc nó đang giữa cú nhảy.
- **D3 — Luật ngắn đứng một chỗ.** "Trong vòng 6 thì luôn thấy, còn lại dừng trước đích 4" là `LineOfSight.IsClear` trong `Carbon.Physics`.
- **D4 — Bỏ các lối vòng.** `WaterSight`, `HasWaterClearance`, nhánh nước của `TileReach.HasClearLine`, hai lưới của `MonsterAttackEffects`, việc đi từng ô của `CastTarget`. Quăng câu chỉ xét đường nhìn, nên cây trên đảo nhỏ che mặt nước sau nó, và bậc cao thấp sau mép nước cũng che như trước mép.
- **D5 — Quái trên cạn không tự gây sự qua nước sâu.** Mục tiêu nó tự chọn phải có đường đi thẳng tới. Con đã bị đánh thì đáp trả: con bắn thì bắn từ bờ, con đánh gần thì bỏ cuộc theo các cách đã có.
- **D6 — Đạn bắt đầu ở người bắn.** Đoạn từ người bắn tới chỗ viên đạn sinh ra được xét đường nhìn như mọi đoạn bay sau; đạn bị chặn ở đó kết thúc ngay tick đầu. Nó trúng được gì và được vẽ ở đâu không đổi.
- **D7 — Ô bị chặn luôn kết thúc tia bằng một điểm chạm.** Khi phép thử chính xác trượt vì làm tròn, khoảng cách lúc tia vào ô là đáp án.
- **D8 — Quái được triệu hồi đứng ở chỗ kẻ gọi có đường tới**, theo mask của con được gọi; không thì đứng tại chỗ kẻ gọi hoặc không xuất hiện.

## Alternatives considered

- **Một ray với cờ "bỏ qua nước".** Bỏ: chân và mắt khác nhau ở nhiều hơn nước (sàn cầu, cú nhảy), và cờ sẽ lan khắp nơi gọi.
- **Luật qua interface hay delegate.** Bỏ: một lần gọi ảo cho mỗi ô trên đường nóng.
- **Giữ các lối vòng.** Bỏ: cùng một luật viết nhiều lần thì lệch nhau.

## Consequences

- Người chơi và quái đánh, bắn, nhặt, câu được qua nước sâu; bờ nước không còn là tường với đường nhìn.
- Sau mép nước, cây và bậc cao thấp nay cũng chặn quăng câu.
- Quái đuổi ra đòn khi thấy mục tiêu trong tầm, không còn đòi đường đi thẳng.
- Đường đi của sinh vật nước xét bằng tia thay vì lấy mẫu theo bán kính thân.
