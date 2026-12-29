# ADR-153: Người khác thấy một lượt câu

- **Date**: 2026-12-26
- **Status**: Accepted (theo ủy quyền của owner, prompt 313)
- **Scope**: `contracts`, `server`, `desktop`
- **Amends**: [ADR-083](ADR-083-fishing.md) D2 và D8 (bổ sung); đứng cạnh [ADR-135](ADR-135-others-see-what-a-player-does.md)
- **Amended by**: [ADR-208](ADR-208-a-fish-that-fights.md) (người khác thấy cuộc giằng co; D1–D3, D8)

## Context

`FishingStatus` chỉ đến người câu, và quăng hay giật không phải một act của ADR-135, nên người khác thấy một nhân vật đứng yên với cần trên vai. Snapshot thực thể đi bằng datagram khi có thể, và mỗi cột của nó do mọi thực thể trong batch trả. Một lượt câu dài tới 6 ô, xa hơn khoảng lề mà client giữ quanh màn hình.

## Decision

- **D1 — Một gói tin tin cậy.** `AnglerSeen` (S2C, `0x40FD`, trên stream): `NetworkId` (`ulong`), `Cast` (`SeenCast`), `TileX`, `TileY` (`int`), `ItemId` (`ushort`), 19 byte. `SeenCast` (`byte`): `None` 0, `Thrown` 1, `Lying` 2, `Landed` 3, `Empty` 4, `GotAway` 5, `CalledOff` 6. Không thêm cột vào snapshot, không thêm bit vào mask, `EntitySpawn` không đổi. Phiên bản giao thức giữ nguyên ([ADR-073](ADR-073-pre-release-protocol-version-baseline.md)).
- **D2 — Cá cắn không bao giờ được báo cho người khác.** Không message, field hay thay đổi nào của message khác nói rằng cá đã cắn khi người câu còn giật được: ai thấy điều đó có thể ra tay đúng khoảnh khắc ấy và lấy con cá. Người khác biết khi lượt câu kết thúc, qua `Landed` hoặc `GotAway`, và client của họ diễn cú cắn lúc đó. `CalledOff` như nhau dù có cá trên lưỡi hay không. `ItemId` là 0 trừ khi `Landed`.
- **D3 — Ai được nghe gì về một lượt câu nằm trong một lớp.** Nó được báo: đã quăng, cá đã cắn, và lượt kết thúc thế nào kèm pha trước đó; nó ghi trạng thái cho chính người câu (như trước, cùng thứ tự) và điều người khác thấy. Điều người khác được báo ở cuối lượt là một hàm thuần của (pha trước, kết quả).
- **D4 — Người khác của một người chơi** là những người đang biết họ (AOI), trừ chính họ; một lớp của `World/Replication` tìm họ cho cả act (ADR-135) và lượt câu. Không ai ở gần thì không ghi gì.
- **D5 — Người đến muộn.** Khi một người chơi đang có dây vào tầm nhìn của ai đó, riêng người đó nhận `Lying` kèm ô nước, cùng tick với spawn. Người rời tầm nhìn không cần message: dây đi theo thực thể.
- **D6 — Phải có người ở đó thì mới giữ được dây.** Nhân vật đang lingering ([ADR-124](ADR-124-a-fight-does-not-end-with-the-connection.md)) không giữ được dây, như người đã chết: tick kế tiếp kết thúc nó là `Cancelled` theo đúng một lối như mọi lượt khác.
- **D7 — Client giữ lượt câu cùng thực thể**: điều được báo lần cuối, ô nước, con cá và tuổi của nó. Spawn gửi lại giữ nguyên nó; `Lying` cho ô đã có dây không quăng lại; số lạ hay thực thể lạ bị bỏ qua.
- **D8 — Một hàm thuần đổi nó thành câu chuyện của lượt câu.** `Thrown` quăng rồi chờ; `Lying` chờ ngay từ khung đầu; `Landed` và `GotAway` mở đầu bằng một cú cắn 0,5 s rồi tiếp như của người câu; `Empty` và `CalledOff` bắt đầu ngay. Người vừa lên cá mà bước đi thì client quên lượt câu đó, như của chính mình: đứng lại cũng không thấy con cá nữa. Người đang đi không bị giữ tư thế câu; dây và phao vẫn diễn nốt.
- **D9 — Một bộ vẽ cho cả hai.** Không lớp vẽ nào hỏi dây của ai.
- **D10 — Những thứ chỉ của người câu**: dấu báo trên phao, bảng tên con cá, mọi âm thanh và thông báo. Con cá giơ lên thì ai cũng thấy, và tên trên đầu người câu dời lên để không che nó.
- **D11 — Người chơi khác được vẽ khi họ hoặc phao của họ nằm trong khung nhìn.**
- **D12 — Nhẹ.** `ReduceMotion`, `ReduceFlashes` và `Low` áp dụng cho dây của người khác như của mình. Một lượt câu tốn mỗi người xem hai message.

## Alternatives considered

- **Một bit và vài cột trong entity delta.** Bỏ: mọi thực thể trả cho mọi cột, một bit không nói phao nằm đâu, và hai kết quả giống nhau liên tiếp không phân biệt được.
- **Ô nước trong `EntitySpawn`.** Bỏ: mọi spawn của mọi loài phải mang nó cho một trạng thái hiếm, và spawn không nói được lượt câu kết thúc thế nào.
- **Báo cú cắn trễ một lúc.** Bỏ: trễ bao lâu vẫn là tín hiệu nếu còn trong cửa sổ giật, và hết cửa sổ thì kết quả đã nói thay.
- **Gửi `FishingStatus` cho tất cả.** Bỏ: nó mang `Bite`, không nói của ai, và client của người khác sẽ coi đó là dây của mình.

## Consequences

- Người khác thấy cú cắn chậm hơn người câu, đúng lúc nó không còn lợi dụng được.
- Người đến đúng lúc đang chờ không biết dây đã nằm bao lâu; phao của nó bắt đầu từ lúc họ thấy.
- Thêm một kết quả cho lượt câu thì phải nói trong bảng D3 người khác được báo gì.
- Client cũ bỏ qua opcode lạ; không có đường lùi nào cho client hay server cũ.
