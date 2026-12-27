# ADR-174: Tay với tới cái gì

- **Date**: 2026-12-26
- **Status**: Accepted (by delegation of the owner)
- **Amends**: D2 của [ADR-144](ADR-144-what-stops-a-body-and-what-hides-a-target.md) (nhặt đồ), D3 và D4 của [ADR-139](ADR-139-home-is-where-you-slept.md)
- **Scope**: `engine/`, `server/`, `desktop/`, `resources/localization/`; không đổi gói tin, dạng lưu hay `GeneratorVersion`

## Context

"Đứng đây tôi có dùng được cái kia không" được hỏi ở nhiều nơi và câu trả lời tùy người được hỏi: rương, đe, lò dùng được xuyên đá trong hang và từ đỉnh hay chân vách; người, bảng, đá dẫn đường và ô ruộng dùng được xuyên tường bằng một cú click; còn sau một cái bàn thì phím mời nhặt đồ, mở cửa, cầu nguyện mà máy chủ từ chối, vì với một đòn đánh thì đồ đạc là vật cản.

## Decision

- **D1 — Một luật thứ ba, cạnh đường nhìn và đường đi: tay.** `HandRule` trong `Carbon.Maps` trả lời cho cả máy chủ lẫn máy khách, do thế giới đưa ra (`ChunkWorld2D.Hand`). Đòn đánh, đạn và kỹ năng vẫn theo đường nhìn của ADR-144.
- **D2 — Ở cùng phòng và cùng tầng.** Giữa người và vật chỉ có: đá và khoảng không, tường, cửa, và bậc cao thấp. Vật chỉ đứng quanh đó (đồ đạc, trạm, thân cây, tảng đá) và nước thì không: người ta đi vòng qua, và từ chối ở đó chỉ gây bực. Cửa mở vẫn tính là tường, trừ với người đứng trong một khung cửa mở. Sàn cầu và góc vách vát được tính như với đường nhìn, từ cùng một đoạn mã (`RayLevels`).
- **D3 — Ô của chính vật không bao giờ cản nó.** Đường đi từ người tới điểm gần nhất trên ô của vật và kết thúc khi bước vào ô đó. Bước vào ô đó được tính (bậc cao thấp), đá, tường hay cửa trên ô đó thì không. Vì vậy đứng ở một trong bốn cạnh của vật, cùng tầng, thì luôn với tới. Điểm gần nhất của một ô nằm chéo là góc của nó, nơi bốn ô gặp nhau: đi được nếu một trong hai ô cạnh góc còn thông, còn hai bức tường gặp nhau ở đó thì kín. Người hay đồ rơi được xét theo ô họ đang đứng, và đứng cùng ô thì luôn với tới.
- **D4 — Một chỗ, mọi người hỏi.** Một ô trong một `ThingReach`, một điểm trong một bán kính, và mảnh còn nguyên gần nhất thuộc vài loại trong một tầm. Dùng lối đi qua ô của tia, không xét thân cây, với một vật cản riêng là kiểu giá trị. Không tải chunk, không cấp phát. Không khoảng cách nào đổi; chúng đứng ở `InteractionReach`.

  | Vật | Tầm | Cái đứng giữa |
  |:---|:---|:---|
  | đe, bàn thợ, bếp, rương, lò, kho bang | 5 ô | D2 |
  | hòm thư | 3 ô | D2 |
  | bậc sửa đồ ở đe, bàn thợ | 5 ô | D2 |
  | người: buôn bán, nhiệm vụ, dạy, tháp, khe nứt, lễ hội, vòng quay, đấu giá, thợ rèn, người giữ đền | 175 đơn vị (thợ rèn khi sửa đồ: theo `repair.json`) | D2 |
  | bảng truy nã, đá dẫn đường, khinh khí cầu, miệng hang | 4,5 ô | D2 |
  | cửa, đền, đồ rơi (bằng tay, khi đi ngang, hay do thú) | như cũ (84 đơn vị khi nhặt bằng tay) | D2 |
  | ô ruộng | 3 ô | D2 |
  | giường hay đá mà người ta đến | 3 ô | D2, hỏi từ giường hay đá |

  Đổ đầy bình ở mặt nước chỉ xét khoảng cách: nước không phải vật ở một tầng. Rương mà việc chế tạo và xây lấy đồ (ADR-123) không cần đi tới. Lệnh xây và đòn vào mảnh xây vẫn theo đường nhìn (`TileReach`).
- **D5 — "Mảnh loại này ở ô được gọi tên hay ngay cạnh"** đứng một chỗ; ô tìm được là ô được xét. Cửa sổ đang mở giữ phần nới như trước và hỏi cùng luật.
- **D6 — Đến trong cùng phòng, cùng tầng.** `ArrivalSpot` hỏi luật từ giường hay đá, vẫn tải chunk trước, giữ thứ tự ô và lối thoát khi không còn ô nào.
- **D7 — Người chơi được nói thật.** Phím và click chỉ mời cái luật cho phép; click vào người buôn vẫn gửi yêu cầu từ mọi nơi để được nghe câu từ chối. Không có status hay gói tin mới; câu "quá xa" đổi thành "không với tới được từ đây".

- **D8 — Không gì trong thế giới sinh ra bị mất chỗ đứng để dùng.** Một test đi bộ qua các làng, hang, hầm và Skyhaven của bốn seed hỏi mọi vật. Một ngoại lệ: **rương hầm mộ được với qua một bậc** (lên hay xuống). Hang đặt nền quanh rương cao hơn hay thấp hơn một bậc mà không làm lối lên, ở khoảng một phần ba số hầm; theo D2 người ta phải nhảy mới mở được, có rương nằm trong hố không mở được từ đâu cả. Đá, tường và cửa vẫn cản.
  Hai đền cầu nguyện của Skyhaven vốn không đi bộ tới được. Đền trên đỉnh (0, -39) đứng trên nền cao một bậc: nhảy lên là đứng cạnh được, đó là một lối, nên nó ở nguyên. Đền trên đảo lẻ (49, 7) có trời vây bốn phía, không nhảy, cầu hay khinh khí cầu nào tới; nó được dời ra mép đồng cỏ nhìn sang đảo, ở (37, 7). Vì thế bản đồ sinh ra đã đổi và phiên bản bộ sinh lên 3.

## Alternatives considered

- **Dùng đường nhìn cho tay.** Bỏ: đồ đạc và thân cây che đòn đánh, nhưng người ta đi vòng quanh chúng.
- **Giữ tìm đường trên ô như `StationReach`.** Bỏ: tìm tới 625 ô rồi vẫn phải đi thẳng; đi thẳng từ chối đúng những gì tìm đường từ chối, trừ người đứng trong khung cửa mở nhìn qua khung cửa thứ hai, vốn D2 đã nói.
- **Một cờ trên `IRayBarrier` hay `IWorldPhysics2D`.** Bỏ: ai chỉ cầm vật lý thì không hỏi chuyện tay.

## Consequences

- Rương, đe, lò không còn dùng được xuyên đá hay qua vách; người, bảng, ruộng không còn dùng được xuyên tường.
- Đồ rơi, cửa, đền sau bàn ghế nay dùng được, đúng như phím đã mời.
- Đường nhìn, đường đi, mọi khoảng cách, gói tin và thế giới sinh ra không đổi.
