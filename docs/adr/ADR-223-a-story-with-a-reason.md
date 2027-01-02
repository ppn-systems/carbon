# ADR-223: Cốt truyện có lý do để đi tiếp

- **Date**: 2027-01-01
- **Status**: Accepted (the owner, 2027-01-01)
- **Amends**: [ADR-107](ADR-107-quest-chain.md) D1, D3, D4, D7, D8; [ADR-121](ADR-121-quest-chapters-6-to-10.md) D1, D2
- **Scope**: `contracts/`, `engine/`, `server/`, `app/`, `resources/`, `tools/`

## Context

Chuỗi nhiệm vụ dạy cách chơi, nhưng không kể chuyện:

- Không có điều gì bị đe dọa, không có đối thủ, không có kết. Nhiệm vụ cuối là "vượt tầng 30" rồi hết.
- Mỗi nhiệm vụ có một hai câu, chủ yếu chỉ cách bấm. Trùm bị hạ vì tới lượt: Hộ Rễ, Pharaoh, Mẫu Hậu, Khổng Lồ không liên quan tới nhau.
- Sáu nhiệm vụ chỉ bảo "đạt cấp N". Chúng không yêu cầu làm gì.
- Người chơi không được quyết định điều gì, và không ai nhớ họ đã làm gì.

Thế giới đã có sẵn chất liệu chưa dùng: thành phố trên mây và đất bên dưới, khinh khí cầu, tháp ở Vân Thành, vết nứt, tiền đồn có thể giải phóng, chín trùm theo vùng, và các cảnh giới từ Phàm Nhân, Tro Tàn tới Cổ Thần.

## Decision

### Câu chuyện

- **D1 — Một câu hỏi xuyên suốt: Vân Thành bay bằng gì?** Thành nổi nhờ Lửa Gốc. Ngọn lửa đang tắt và thành chìm dần. Người chơi tỉnh dậy dưới chân tháp, tay dính tro, không nhớ mình là ai. Trưởng Lão nhờ họ xuống Hạ Giới tìm Tàn Lửa để giữ thành.
- **D2 — Sự thật lộ dần.** Lửa Gốc lấy từ lòng đất trong Đêm Cắt Dây, khi Vân Thành rời mặt đất và bỏ người ở lại. Đất mất lửa nên lạnh, người chết không yên, vết nứt mở ra. Trùm các vùng là những Người Hộ Địa: mỗi kẻ ôm một Tàn Lửa để giữ vùng mình sống, và hóa điên vì nó. Mỗi Tàn Lửa đem về giữ thành thêm một lúc và làm vùng đất ấy lạnh đi.
- **D3 — Đối thủ có lý.** Lãnh Chúa Huyết Hỏa từng là người giữ lửa. Hắn muốn đòi lại lửa bằng cách đốt Vân Thành. Trưởng Lão không ác: ông cắt dây để cứu những người ông cứu được, và giấu chuyện đó. Người chơi là người giữ lửa cuối cùng, đã tự bỏ ký ức trên đỉnh tháp.
- **D4 — Mười chương giữ nguyên chỗ và bậc cấp; lý do thì mới.**

  | Chương | Tên | Chuyện |
  | :--- | :--- | :--- |
  | 1 | Người dưới chân tháp | Tỉnh dậy, xuống đất, sống qua đêm đầu. |
  | 2 | Mái nhà dưới đất | Dựng nhà. Dân làng kể mùa đông mỗi năm một dài, từ ngày thành bay lên. |
  | 3 | Ngọn lửa sắp tắt | Gặp Trưởng Lão. Thợ rèn nhận ra dấu tro trên tay người chơi và lảng đi. |
  | 4 | Xương mang phù hiệu | Trong hang, những bộ xương đeo phù hiệu Vân Thành: đội lính bị bỏ lại. |
  | 5 | Tàn Lửa đầu tiên | Hạ một Người Hộ Địa. Nó ngã xuống bên một ngọn lửa nó đang che. **Lựa chọn 1.** |
  | 6 | Đất trả lời | Trồng trọt, thuần thú, giải phóng một tiền đồn: đất còn sống được. |
  | 7 | Tháp nhớ mọi chuyện | Mỗi năm tầng là một mảnh của Đêm Cắt Dây. Tầng 15 cho thấy lửa từ đâu ra. |
  | 8 | Những vết rách | Vết nứt là chỗ lửa bị giật đi. Trưởng Lão thú nhận. **Lựa chọn 2.** |
  | 9 | Những Người Hộ Địa | Hộ Rễ, Pharaoh, Mẫu Hậu, Khổng Lồ, mỗi kẻ một chuyện, được tiễn đi chứ không chỉ bị hạ. **Lựa chọn 3.** |
  | 10 | Người giữ lửa | Đại Bàng, rồi Lãnh Chúa Huyết Hỏa. Trên tầng 30 là ký ức của chính mình. **Lựa chọn 4** và kết. |

- **D5 — Bốn lựa chọn, không có câu đúng.**
  1. Tàn Lửa đầu tiên: đưa Trưởng Lão, hay để lại cho làng.
  2. Sau lời thú nhận: giữ kín, hay kể cho dân làng.
  3. Bốn Tàn Lửa của chương 9: đem về thành, hay trả lại từng vùng đất.
  4. Lửa Gốc: **giữ thành trên mây**, hay **trả lửa cho đất**.

  Lựa chọn 4 luôn mở cả hai đường, dù ba lựa chọn trước thế nào. Mỗi lựa chọn nói trước hậu quả bằng lời của người trong truyện và hỏi lại một lần.
- **D6 — Lựa chọn có dấu vết.** Lời của Trưởng Lão, thợ rèn, Người Gác Tháp, Người Gác Vết Nứt và dân làng đổi theo lựa chọn từ lúc đó. Thư của các nhiệm vụ sau nhắc lại điều đã chọn. Kết truyện là một bức thư kể lại con đường đã đi, kèm một trong hai danh hiệu: **Người Giữ Lửa** hoặc **Người Trả Lửa**. Hai đường thưởng vàng, TN và vật phẩm như nhau.
- **D7 — Thế giới chung không đổi theo một người.** Lựa chọn thuộc về nhân vật. Vân Thành không rơi, trùm vẫn sống lại và không vùng đất nào đổi, vì người khác đang chơi cùng. Truyện nói rõ: Tàn Lửa là phần của riêng mỗi người giữ lửa.

### Cách chơi

- **D8 — Nhiệm vụ nào cũng có lý do.** Mỗi nhiệm vụ có lời giao, lời lúc đang làm và lời khi trả; mỗi lời không quá ba câu. Chỉ dẫn phím tách khỏi lời thoại thành dòng riêng. Một nhân vật có giọng riêng, trong cả hai ngôn ngữ.
- **D9 — Cảnh truyện.** Mười bốn mốc (mở đầu, cuối mỗi chương, tầng 15, trước lựa chọn 2 và kết) có một cảnh vài trang trong cửa sổ nhiệm vụ, có người nói. Cảnh lật bằng một phím, bỏ qua được, đọc lại được trong sổ, và không khóa nhân vật giữa nguy hiểm.
- **D10 — Bỏ mười một nhiệm vụ không kể gì, thêm mười một việc game đã có mà chuỗi chưa dùng.** Mỗi chương giữ nguyên số nhiệm vụ.

  | Chương | Bỏ | Thêm |
  | :--- | :--- | :--- |
  | 4 | `bat_wings` | Đem phù hiệu tìm được trong hang tới hỏi thợ rèn. |
  | 5 | `stronger`, `supplies` | Làm một việc ở Bảng Truy Nã cho dân làng; hỏi Người Giữ Điện về những Người Hộ Địa. |
  | 6 | `mastery_level` | Giải phóng một tiền đồn. |
  | 7 | `tower_forge`, `tower_level` | Đào một kho báu chôn trong Đêm Cắt Dây; trở lại hỏi Người Gác Tháp. |
  | 8 | `together_hunt` | Giải phóng thêm một tiền đồn: việc làm một mình đứng trước trùm thế giới. |
  | 9 | `far_boots`, `far_level` | Đóng một chiếc thuyền; mở rương của một đền chìm hay xác tàu. |
  | 10 | `storm_ready`, `storm_level` | Ngủ đêm cuối ở quán trọ vùng tro; nói chuyện lần cuối với Trưởng Lão. |

  Bốn loại mục tiêu mới: `Outpost = 18`, `Treasure = 19`, `Bounty = 20`, `SeaChest = 21`. `Realm` bị xóa. Thư ghi cấp nên có, và không chặn ai.
- **D11 — Chuỗi vẫn thẳng.** Lựa chọn đổi lời và dấu vết, không đổi thứ tự hay số nhiệm vụ. Việc cần người khác vẫn bỏ qua được, và truyện vẫn hiểu được khi bỏ qua.
- **D12 — Chuyện bên lề, làm sau chuỗi chính.** Năm chuyện ngắn, mỗi chuyện ba nhiệm vụ: thợ rèn, Lão Ngư, chủ quán trọ, Người Giữ Điện, Người Gác Vết Nứt. Chúng chạy song song với chuỗi chính, và được thiết kế chi tiết trong một ADR riêng.

### Dữ liệu và gói tin

- **D13 — Dữ liệu.** `quests.json` thêm `speaker`, `scene`, `choice` và `recommendedLevel`. Lời thoại nằm trong file ngôn ngữ, với biến thể theo lựa chọn.
- **D14 — Gói tin.** `TurnInQuest` thêm một byte lựa chọn (0 là không có); server từ chối khi nhiệm vụ cần lựa chọn mà thiếu, hoặc có lựa chọn không tồn tại. `QuestChangedEvent` thêm các lựa chọn đã có. `WireProtocol.Version` không đổi.
- **D15 — Lưu trữ.** Dòng nhân vật thêm các lựa chọn, ghi cùng một giao dịch với phần thưởng. Không đọc dữ liệu cũ ([ADR-119](ADR-119-no-readers-for-old-data.md)).
- **D16 — Thưởng.** Tổng vàng và TN mỗi chương giữ như hiện nay, chia lại cho các nhiệm vụ của chương. `Carbon.BalanceSim` giữ các giới hạn đang có.

## Alternatives considered

- **Chỉ viết lại lời thoại.** Bỏ: lời hay hơn, nhưng người chơi vẫn không quyết định gì và vẫn hết ở tầng 30.
- **Chuỗi rẽ nhánh với nhiệm vụ riêng cho mỗi đường.** Bỏ: gấp đôi nội dung mà mỗi người chỉ thấy một nửa; hai đường phải cân bằng riêng.
- **Để lựa chọn đổi thế giới chung.** Bỏ: trong một thế giới nhiều người, một người sẽ quyết thay mọi người.
- **Kéo chuỗi chính dài hơn 55 nhiệm vụ.** Bỏ: chuỗi đã phủ tới cấp 80, và thêm nữa là thêm việc lặp lại. Chỗ mở rộng là chuyện bên lề (D12).
- **Một kẻ ác hoàn toàn.** Bỏ: khi đó lựa chọn cuối không còn là lựa chọn.

## Consequences

- Thế giới lưu trước thay đổi này không mở được.
- Làm theo ba phần: cơ chế (lựa chọn, cảnh, loại mục tiêu); nội dung chương 1 đến 5; nội dung chương 6 đến 10 và kết. Chuỗi chơi được sau mỗi phần.
- Người đã qua chuỗi cũ bắt đầu lại từ đầu câu chuyện.
- Mỗi câu thoại phải có ở cả hai ngôn ngữ, với mọi biến thể; test chặn chỗ thiếu.
- Đổi tên một trùm, người hay vùng đất trong truyện phải sửa cả lời thoại.
