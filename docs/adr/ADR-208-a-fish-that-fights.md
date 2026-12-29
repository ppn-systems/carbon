# ADR-208: Con cá biết kéo lại

- **Date**: 2026-12-28
- **Status**: Accepted (owner duyệt ngày 2026-12-28, prompt 387)
- **Scope**: `contracts`, `engine`, `server`, `desktop`, `resources`, `tools/balance-sim`
- **Amends**: [ADR-083](ADR-083-fishing.md) (phương án bị bỏ đầu tiên, D1, D2, D8) và [ADR-153](ADR-153-others-see-a-cast.md) (D1–D3, D8)
- **Amended by**: [ADR-209](ADR-209-waters-with-a-character.md) (cân nặng và mồi trong cuộc giằng co, giá và trọng số; D4, D6, D8, D11)

## Context

Một cú giật đúng lúc là cá vào túi ngay. Owner muốn một cuộc giằng co: dấu cá chạy lên xuống trên một đường, người chơi giữ một vùng đè lên nó, thanh tiến độ đầy thì được cá, cạn thì mất. ADR-083 đã bỏ ý này vì hoặc phải tin client, hoặc giật khi mạng trễ.

## Decision

- **D1 — Vòng chơi.** Quăng, chờ, cắn, giật trong cửa sổ như cũ. Giật đúng lúc thì bắt đầu cuộc giằng co chứ chưa được cá. Loại cá được quay lúc giật và ở lại server.
- **D2 — Luật.** Đường dọc dài `FishFightRule.Track`. Giữ `GameAction.Attack` thì vùng đi lên nhanh dần, thả thì rơi, chạm đáy nảy nhẹ. Thanh bắt đầu ở `fishing.json:fight.gaugeStart`, đầy dần khi vùng đè dấu cá và cạn dần khi không; `fight.graceSeconds` đầu không cạn. Đầy là được, cạn là mất.
- **D3 — Một luật cho cả hai bên.** `FishFightRule` trong `engine/` chỉ dùng số nguyên, không cấp phát, chạy `FishFightRule.StepsPerSecond` bước mỗi giây từ giá trị đầu và một bit mỗi bước. Client chạy ngay bằng input của mình nên không thấy độ trễ, gửi các bit theo lô vài lần mỗi giây; server chạy lại đúng luật đó và một mình quyết định. Client không bao giờ nói kết quả.
- **D4 — Gửi đường đi, không gửi seed.** Đầu cuộc, server gửi mọi bước di chuyển của cá cho cuộc dài nhất (tối đa `FishFightPath.MaxMoves` hàng), cỡ vùng và các tốc độ. Trước khi lên cá, không gói tin nào nêu loại cá, độ hiếm hay seed. Nhưng các bước di chuyển đi theo `difficulty` và `temperament` (D6): cá khó phải trông khó, nên client bị sửa đoán được độ khó và tính khí, rồi thu hẹp được loại cá. Chấp nhận, vì cú cắn đã dùng rồi và buông ra chỉ mất lượt câu đó. Đường đi mà thả yên hoặc giữ mãi cũng thắng được thì quay lại; vẫn vậy sau vài lần thì dấu cá được giữ ngoài tầm vùng nằm yên ở hai đầu.
- **D5 — Nhịp.** Bước chạy trước thời gian thật quá nửa giây (`FishFightReferee.AheadSteps`) bị từ chối. Tụt sau quá ba giây (`FishFightReferee.BehindSteps`) thì mất cá. Cuộc dài quá `fight.longestSeconds` thì mất.
- **D6 — Độ khó.** Mỗi loại cá có `difficulty` (1–100) và `temperament` (calm, darting, diving, rising, wild); khó hơn thì di chuyển xa hơn, nhanh hơn, ít nghỉ hơn. Cần tốt hơn cho vùng lớn hơn (`fishing.json:rods[].zone`).
- **D7 — Cái gì làm hỏng.** Như dây bây giờ, kể cả trúng đòn. World không dừng.
- **D8 — Hoàn hảo.** Vùng không rời dấu cá lần nào là hoàn hảo. Gói báo cá mang theo, bảng tên con cá nói "Hoàn hảo". Chưa thưởng gì.
- **D9 — Hình.** Một dụng cụ bằng gỗ và đồng đứng cạnh nhân vật, phía không có nước, trên các thanh ở đáy, trong màn hình ở mọi UI scale: cột nước, vùng là một tấm lưới sáng khi đè được cá, ống tiến độ đổi màu. Dấu cá là một con cá dựng đứng, đầu quay theo hướng bơi, giống nhau cho mọi loài; điểm luật tính là giữa thân, có hai mũi đồng trên khung chỉ đúng điểm đó. Cần cong, dây rung, có tiếng kéo, tuột, lên cá và mất cá. Reduce Motion bỏ trượt, rung, lật và giọt nước; Reduce Flashes làm dịu chớp; Low chỉ vẽ tĩnh. Lần bấm trong cuộc không quăng, đánh hay bước đi.
- **D10 — Người khác.** `SeenCast` thêm `Fighting` (7): họ thấy cần cong và nước vỡ, không thấy thanh. Chỉ báo sau khi giật, nên luật về cú cắn của ADR-153 giữ nguyên; lượt kết thúc sau đó không diễn lại cú cắn. Người đến muộn thấy đúng trạng thái.
- **D11 — Vàng.** Mô hình tính thời gian giằng co: trần 50 % với cuộc ngắn nhất có thể, sàn 18 % với cuộc điển hình (`fight.typicalSeconds`). Giá cá và món ăn được chỉnh cho cả hai đứng vững; nấu ăn không lời hơn bán sống.
- **D12 — Gói tin.** C2S `PlayFishFight` (`0x6084`): bước đầu (`ushort`), số bước (`byte`, tối đa 64), bit (`ulong`); trả `MutationResult`: `Conflict` khi chạy trước, `Invalid` khi không nối tiếp, `NotFound` khi không có cuộc nào. S2C `FishFightStartedEvent` (`0x6882`): giá trị đầu và các `FishMoveWire`. `FishingPhase` thêm `Fighting` và `Lost`; `FishingChangedEvent` thêm `IsPerfect`.
- **D13 — Không tương thích ngược.** Owner quyết định không giữ tương thích với bản dựng, save, database hay config cũ: không tăng số phiên bản nào, không viết reader, migration hay fallback.

## Alternatives considered

- **Client báo "được cá".** Bỏ: client bị sửa thì được mọi con.
- **Server mô phỏng theo input đến thời gian thực rồi sửa client.** Bỏ: giật khi trễ 150 ms.
- **Gửi seed cho client tự sinh đường đi.** Bỏ: seed gameplay không được vào gói tin.
- **Số thực.** Bỏ: hai máy có thể ra khác nhau.

## Consequences

- Một lượt câu dài thêm vài giây, nên vài loại cá và món cá bán đắt hơn, và `river_perch` cắn thường hơn (trọng số 18 lên 32; [ADR-209](ADR-209-waters-with-a-character.md) hạ lại còn 13 khi rác và cân nặng vào mô hình). Lúc quyết định, ở trọng số 18, `FishingRewardModel_MatchesEachBandToItsRod_AndScalesAcrossBands` (`Carbon.BalanceSim.Tests`) cho cần gỗ ở bậc 1–7 chỉ 11,8 % vàng săn quái (41 trên 348 vàng mỗi giờ), dưới sàn 18 %; 32 là trọng số nhỏ nhất qua được (31 cho 17,8 %). Không mức giá nguyên nào của `river_perch` qua được cả hai giới hạn ở trọng số 18: giá đang dùng bán không đủ để qua sàn, còn mức đầu tiên bán được nhiều hơn (`basePrice` 6) làm cần gỗ lúc mưa đạt 122,6 vàng mỗi giờ, quá trần 50 % là 107,1.
- Client bị sửa có thể tự chơi hoàn hảo, vì nó biết đường đi; nó vẫn không nhanh hơn luật.
- Client bị sửa đoán được độ khó và tính khí từ đường đi, nên đoán hẹp được loại cá trước khi lên; không gói tin nào nêu tên nó.
- Mô hình cân bằng tính mọi cuộc đều thắng, nên vàng câu cá thật thấp hơn số trong báo cáo khi người chơi thua.
- Client chưa có tay cầm, nên D9 chỉ phủ chuột và bàn phím.
