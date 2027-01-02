# 449 — The story, chapters 6 to 10, and its end

> **Type:** feat
> **Scope:** `resources/localization`, `resources/config`, `engine/progression`
> **Depends on:** 446, merged. Starts beside 447 and 448; the last merge of `master`, the gate and the pull request wait until 448 is merged.
> **Declared paths:**
> - `resources/localization/en.ini`, `resources/localization/vi.ini`
> - `resources/config/quests.json`, `resources/config/achievements.json`
> - `engine/Carbon.Progression/**`
> - `server/Carbon.Application/World/Quests/**`, `server/Carbon.Application/World/Deeds/**`, `server/Carbon.Application/World/Core/Combat/AchievementDeed.cs`
> - `app/Carbon.App.Hud/Activities/**`
> - `tests/**`
> - `docs/gameplay/quests.md`, `docs/gameplay/achievements.md`

## Context

Last part of ADR-223: the second half of the story, three choices, the ending letter and its two titles. The owner's coordinator wrote the words; they are the content of this prompt and go in as they stand.

## Findings

- Verified: 448 put in chapters 1 to 5 with tests over the whole chain that still let the later chapters pass.
- Verified: a title belongs to an achievement (`achievements.json`, `AchievementCatalog`, `AchievementProgress.TrySelectTitle`), and an achievement to a counter that a deed raises.
- Verified: `QuestWords` shows `text_horn` and `goal_horn` of `together_boss` in a world whose horn calls a boss (ADR-201).

## Tasks

1. Put in the words below, in both languages. A line that is not listed (`goal` above all) stays as it is. `text_horn` goes: the horn is now named by `hint_horn`, chosen as `text_horn` was.
2. Set the scenes in `quests.json`: `land_answers` at `land_breathes`, `fifteenth` at `tower_fifteen`, `who_climbed` at `tower_asks`, `confession` at `together_outpost`, `standing_together` at `together_boss`, `four_wardens` at `far_titan`, `memory` at `storm_summit`. Set the choices: `confession` at `together_outpost`, `embers` at `far_titan`, `root_fire` at `storm_elder`. `together_rift_one` gets the speaker `rift_keeper`.
3. **The ending** is the scene `ending`, shown as one letter that tells the road taken. Its pages 2 to 5 exist only in the two forms of an answer, since every answer is given by then. It opens right after the last hand-in, and can be read again in the book.
4. **Titles.** `fire_keeper` comes with the answer `root_fire` 1, `fire_returner` with 2, each through an achievement of its own that the accepted answer completes in the same step. The list of achievements does not show the one that was not earned, and neither before the end. They give no gold, Power or item.
5. Tests: the whole chain now passes the tests of 448 without exceptions; the playthrough runs once for each answer of each choice and ends with the right letter and title; the other title stays refused; both are there after the store is opened again.
6. Bring the two documents up to date, without telling the end.

## Constraints

- Change a line only when a test for names or length forbids it, by as little as possible, and list each change in the PR.
- A skipped quest gives no scene and no answer; the chain must still read well, so no later line may depend on `together_rift_one`, `together_rift_five` or `together_boss`.
- Nothing in the shared world changes by an answer.
- Old lines that are replaced are deleted, and nothing reads what was saved before.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## The words

### Vietnamese

```ini
[quest]
chapter.6 = Chương 6 — Đất trả lời
chapter.7 = Chương 7 — Tháp nhớ mọi chuyện
chapter.8 = Chương 8 — Những vết rách
chapter.9 = Chương 9 — Những Người Hộ Địa
chapter.10 = Chương 10 — Người giữ lửa

mastery_gem.done = Ngọc nằm yên rồi. Đá dưới đất cũng biết sáng, chỉ là lâu nay không ai hỏi tới.
mastery_gem.hint = Đứng cạnh lò rèn, bấm {key_forge}, mở thẻ Ngọc: dùng Mũi Khoan đục một lỗ trên đồ bậc 3, mài một viên Đá Quý Thô rồi khảm vào.
mastery_scroll.text = Ngày xưa người giữ lửa viết tên vùng đất lên lưỡi kiếm, để nhớ mình cầm kiếm vì ai. Con thử viết một cuộn xem. Chữ xấu cũng được, đất không chấm điểm.
mastery_scroll.done = Chữ này kiểu cổ lắm. Con học ở đâu, hay là con nhớ ra?
mastery_scroll.hint = Gom Bụi Bí Thuật, Sợi Tơ và Phấn Bướm Đêm, viết cuộn phù phép nhỏ ở Bàn Giả Kim.
mastery_plot.text = Mua hạt giống hả? Người ta bảo tôi dại mới còn bán, đất nguội thế này ai mà trồng. Bạn vỡ một ô ruộng cho họ xem đi!
mastery_plot.done = Ô, đất chỗ bạn đào bốc hơi kìa! Tôi bán hạt hai chục năm chưa thấy thế bao giờ.
mastery_plot.hint = Cầm búa, dựng ô ruộng bằng 2 khúc gỗ trên đồng cỏ hay đất trồng được.
mastery_harvest.text = Gieo xuống rồi thì phải chờ, khoản này tiền không mua được. Giữ cho đất ẩm, chín thì hái. Ba lần, rồi tôi treo bảng "đất còn tốt" trước quầy!
mastery_harvest.done = Ba vụ! Sáng nay hàng hạt giống của tôi hết sạch, cả làng đổ ra đồng.
mastery_harvest.hint = Bấm {key} trên ô ruộng của bạn để thu hoạch khi cây chín.
mastery_pet.text = Thú dữ lên là vì lạnh, không phải vì ác. Con hãy thử đem một con về mà không giết nó. Khó hơn nhiều đấy.
mastery_pet.done = Nó nằm sát chân con mà ngủ. Ở cạnh con, nó thấy ấm.
mastery_pet.hint = Đánh thú còn dưới một phần tư máu rồi dùng mồi thuần ngay bên cạnh. Slime, lợn rừng hay sói đều được.
land_breathes.text = Có một tiền đồn của người mình bị quái chiếm từ trước khi tôi sinh ra. Nay dân có hạt giống, có thú, chỉ thiếu một chỗ đứng. Giúp chúng tôi lấy lại nó.
land_breathes.done = Cờ của ta lại treo lên rồi! Mấy người già khóc, họ bảo không ngờ còn sống tới ngày này.

tower_keeper.text = Ngươi đã khiến đất thở lại, nên tháp cũng nghe thấy. Ta gác cửa tháp ở Vân Thành. Đến đây, nếu ngươi muốn biết vì sao tay ngươi có tro.
tower_keeper.done = Ta chờ đã lâu. Mỗi tầng tháp giữ một mảnh của Đêm Cắt Dây. Ta không kể, ta chỉ mở cửa.
tower_five.text = Năm tầng đầu là bến tàu đêm ấy: tiếng chân chạy, tiếng gọi tên nhau. Cứ leo. Những bóng ngươi đánh là nỗi sợ của họ.
tower_five.done = Ngươi đã nghe tiếng dây đứt. Người cầm rìu đêm ấy khóc suốt, mà tay không dừng.
buried_night.text = Đêm ấy thuyền chỉ chở người, không chở đồ. Ai cũng chôn vội thứ quý nhất và tin rằng mai sẽ quay về. Hãy đào lên một chiếc rương ấy.
buried_night.done = Trong rương có một đôi giày trẻ con, gói cẩn thận. Họ thật sự đã tin là mai sẽ về.
buried_night.hint = Tìm một bản đồ kho báu, tới chỗ nó chỉ rồi đào.
tower_ten.text = Năm tầng tiếp theo là sáng hôm sau, nhìn từ dưới đất. Cỏ trắng dần, và chưa ai hiểu vì sao. Leo đi.
tower_ten.done = Ngươi thấy họ nhìn lên chứ? Họ vẫy tay suốt ba ngày.
tower_fifteen.text = Tầng mười lăm ít ai tới, và ai tới rồi cũng không kể. Nó cho thấy thứ được đem lên tàu trước cả người. Ngươi chắc chưa?
tower_fifteen.done = Giờ ngươi biết Vân Thành bay bằng gì. Ngồi xuống một lát, chân ngươi đang run.
tower_asks.text = Ngươi có một câu chưa hỏi, ta nhìn thấy nó từ dưới chân cầu thang. Quay lại đây mà hỏi. Ta sẽ trả lời phần ta được phép.
tower_asks.done = Phần còn lại ở tầng ba mươi. Nó không thuộc về ta, nên ta không thể trao cho ngươi.

together_post.text = Từ hôm lấy lại tiền đồn, quái kéo về đông hơn. Nhà nào cũng cần một chỗ đứng gác. Dựng một cột canh ở căn cứ của bạn đi.
together_post.done = Cột vững đấy. Đêm nay cả xóm ngủ được, kể cả tôi.
together_rift_one.text = Suỵt, nghe không? Tiếng xé. Nơi lửa bị giật ra, đất rách, và chỗ rách ấy chưa bao giờ lành.
together_rift_one.done = Bạn khâu được một mũi. Nhỏ thôi. Nhưng nó bớt kêu rồi.
together_rift_one.hint = Từ 1 đến 4 người vào được: gặp Người Gác Vết Nứt ở Vân Thành. Có thể bỏ qua trong sổ, không có thưởng.
together_horn.text = Giữ nhà mà chỉ ngồi chờ thì có ngày gục. Rèn một chiếc tù và chiến, gọi chúng tới lúc mình đã sẵn sàng. Tiếng tù và cũng để người lạc đường biết ở đây còn lửa.
together_horn.done = Tôi nghe từ tận cổng làng. Có hai nhà ở xa cũng nghe, và họ đang dọn tới.
together_horn.hint = Thổi tù và cạnh cột canh để gọi quái đánh căn cứ. Bang hội được bạn cho quyền xây có thể giữ cùng.
together_rift_five.text = Sâu hơn, vết rách hẹp lại. Ở đáy có một bóng người đứng quay lưng. Tôi chưa bao giờ dám gọi.
together_rift_five.done = Bóng ấy quay lại nhìn bạn? Nó chưa từng quay lại với ai.
together_rift_five.hint = Qua tầng nào mở tầng kế, một mình hay cùng tối đa ba người. Có thể bỏ qua trong sổ, không có thưởng.
together_outpost.text = Còn một tiền đồn nữa, nằm ngay dưới bóng Vân Thành. Trưởng Lão nhắn sẽ đích thân xuống đó gặp bạn. Tôi sống từng này tuổi chưa thấy ông ấy đặt chân xuống đất.
together_outpost.done = Lấy lại được rồi. Ông ấy đang đứng chờ ngoài kia, một mình, không mang ai theo.
together_boss.text = Có những con quái lớn tới mức không làng nào đánh nổi một mình. Lần này người trên thành cũng cầm giáo xuống đứng cạnh chúng tôi. Đi cùng chứ?
together_boss.done = Người trên kia, người dưới này, đứng chung một hàng. Tôi muốn nhớ mãi ngày hôm nay.
together_boss.hint = Cứ hai giờ một trùm lớn trỗi dậy; xem bản đồ và góp sức. Có thể bỏ qua trong sổ, không có thưởng.
together_boss.hint_horn = Cứ hai giờ một trùm lớn trỗi dậy, hoặc khi bạn thổi Tù Và Gọi Trùm giữa đất trống. Có thể bỏ qua trong sổ, không có thưởng.

far_rootwarden.text = Còn bốn Người Hộ Địa lớn, và lửa đã thiêu hết trí khôn của họ. Kẻ đầu tiên là Cổ Thụ Hộ Rễ. Nó từng cho chim làm tổ trên vai, con hãy tiễn nó cho nhẹ nhàng.
far_rootwarden.text.confession_1 = Con không kể cho ai, ta hiểu; có điều im lặng cũng nặng như đá. Còn bốn Người Hộ Địa lớn bị lửa thiêu hết trí khôn. Hãy tiễn Cổ Thụ Hộ Rễ trước, nó từng cho chim làm tổ trên vai.
far_rootwarden.text.confession_2 = Từ hôm con nói ra sự thật, người ta tới điện khóc, rồi ở lại quét sân. Còn bốn Người Hộ Địa lớn bị lửa thiêu hết trí khôn. Hãy tiễn Cổ Thụ Hộ Rễ trước, nó từng cho chim làm tổ trên vai.
far_rootwarden.done = Trước khi ngã, nó xòe tán che cho con khỏi mưa tro. Hãy giữ Tàn Lửa của nó cho cẩn thận.
far_rootwarden.hint = Nó ở Rừng Cổ Thụ và Rừng Hoa.
far_pharaoh.text = Pharaoh Bọ Hung Mặt Trời là vua của một xứ không còn người. Ông ta ôm lửa để giữ cho lăng mộ dân mình khỏi lạnh. Hãy nói với ông ấy rằng họ đã ngủ yên.
far_pharaoh.done = Ông ấy hỏi con còn ai không. Con đã trả lời đúng.
far_pharaoh.hint = Ông ta đi giữa Sa Mạc Cồn Cát và Thảo Nguyên.
far_matriarch.text = Mẫu Hậu Đầm Lầy không có con. Những thứ ả nuôi là trẻ lạc, lửa đã đổi chúng thành bầy quái. Ta không nỡ nhờ con việc này, nhưng không còn ai khác.
far_matriarch.done = Ả hát ru tới hơi thở cuối. Đêm nay ta sẽ thắp đèn cho cả bầy.
far_matriarch.hint = Ả ở Đầm Lầy Sương Mù và Rừng Rậm Nhiệt Đới.
far_boat.text = Người giữ đất cuối cùng ở tít phương bắc, mà muốn hiểu nó thì phải ra biển trước đã. Lão có chuyện này giấu lâu rồi. Cháu đóng lấy một chiếc thuyền đi.
far_boat.done = Thuyền nổi, thế là thuyền tốt. Nghe này, đêm ấy không phải tàu nào cũng bay lên được.
far_chest.text = Có những chuyến tàu quá nặng, rơi xuống biển lúc trời chưa sáng. Lão thả cần ở đây bốn chục năm cũng là để ngồi gần họ. Cháu xuống mở hộ lão một chiếc rương.
far_chest.done = Sổ tên người trên tàu... có tên bà nhà lão. Cảm ơn cháu, giờ lão câu cá được rồi.
far_chest.hint = Hạ lũ canh giữ một xác tàu hay đền chìm thì rương của nó mở.
far_titan.text = Khổng Lồ Băng Giá đứng chắn gió bắc cho cả lục địa, và đã đứng quá lâu. Lửa trong ngực nó chỉ còn bằng hạt đậu. Con tới sớm một chút, nó sẽ đỡ đau một chút.
far_titan.done = Nó quỳ xuống trước khi con ra tay. Ta nghĩ nó đã nhận ra con.
far_titan.hint = Nó ở Lãnh Nguyên Băng Giá và Đỉnh Núi Cao.

storm_roc.text = Người Hộ Địa đã yên, nhưng kẻ đốt lửa thì chưa. Đại Bàng Bão Tố là mắt của hắn trên trời. Chừng nào nó còn bay, con đi đâu hắn cũng biết.
storm_roc.text.embers_1 = Bốn Tàn Lửa đã lên thành, và bốn vùng đất đang đắp chăn cho nhau. Giờ còn kẻ đốt lửa, mà Đại Bàng Bão Tố là mắt của hắn trên trời. Hạ nó đi, đừng để hắn thấy con đến.
storm_roc.text.embers_2 = Bốn vùng đất có lửa lại rồi, sáng nay ta thấy hoa nở trong tuyết. Giờ còn kẻ đốt lửa, mà Đại Bàng Bão Tố là mắt của hắn trên trời. Hạ nó đi, đừng để hắn thấy con đến.
storm_roc.done = Trời im rồi. Hắn vừa mất đôi mắt, và lần đầu tiên hắn phải chờ.
storm_roc.hint = Nó làm tổ trên Đỉnh Núi Cao.
storm_boots.text = Đất quanh chỗ hắn là than hồng, giày thường đi ba bước là cháy. Làm một đôi bằng vảy bão. Ta từng làm một đôi như thế cho một người giữ lửa, chân cỡ bằng bạn.
storm_boots.done = Vừa như in. Ta cũng đoán vậy.
storm_boots.hint = Vảy, lông vũ và thép sao rơi: chế giày vảy bão ở Bàn Giả Kim.
storm_inn.text = Quán tôi gần vùng tro, khách tới đây thường chỉ ngủ một đêm rồi không quay lại. Tôi không hỏi khách đi đâu. Tôi chỉ giữ giường cho ấm, và chờ trả chìa khóa.
storm_inn.done = Khách ngủ yên, không nói mớ câu nào. Chìa khóa cứ cầm lấy, về rồi trả.
storm_inn.hint = Quán trọ có ở vùng tro, vùng đá đỏ và núi cao. Đến cạnh giường để nằm xuống.
storm_overlord.text = Hắn từng là người giữ lửa giỏi nhất, và là bạn ta. Hắn muốn đốt thành để lửa chảy về đất, và sẽ không hỏi ai còn ở trên đó. Ta không dám xin con tha cho hắn.
storm_overlord.done = Hắn nói gì với con trước khi tắt? "Ngươi quên rồi sao, chính ngươi dạy ta giữ lửa". Con... hãy lên tháp đi.
storm_overlord.hint = Hắn ở Vùng Tro Núi Lửa và Cao Nguyên Đỏ.
storm_summit.text = Ngươi đã gặp đủ người, giờ chỉ còn thiếu chính mình. Tầng ba mươi giữ thứ ngươi gửi ta. Ta gác cửa này chỉ để chờ hôm nay.
storm_summit.done = Ta trả đủ rồi. Từ giờ ta chỉ còn là một người gác cửa bình thường.
storm_elder.text = Con đã nhớ ra hết, phải không? Về đây, ngồi cạnh ta. Lần này ta không nhờ con việc gì, ta hỏi con.
storm_elder.done = Ta cắt dây vì sợ, rồi sống cả đời trong nỗi sợ ấy. Con chọn mà không sợ. Cảm ơn con.

choice.confession.ask = Trưởng Lão đã nói hết. Bạn sẽ làm gì với sự thật này?
choice.confession.1 = Giữ kín cho ông
choice.confession.1.leads = Hai bên vẫn đứng chung một hàng như hôm nay. Chỉ có bạn phải mang nó đi tiếp.
choice.confession.2 = Kể cho dân làng
choice.confession.2.leads = Họ sẽ giận, sẽ khóc, rồi sẽ biết mình đã mất gì. Trưởng Lão sẽ phải nhìn vào mắt họ.
choice.embers.ask = Bốn Tàn Lửa nằm cạnh nhau, sáng như bốn vì sao. Chúng sẽ về đâu?
choice.embers.1 = Đem về Vân Thành
choice.embers.1.leads = Lửa Gốc sáng lại và thành thôi chìm. Bốn vùng đất phải tự sưởi cho nhau.
choice.embers.2 = Trả lại cho bốn vùng đất
choice.embers.2.leads = Băng ngừng lan ở nơi các Người Hộ Địa từng đứng. Vân Thành tiếp tục thấp dần.
choice.root_fire.ask = Lửa Gốc nhận ra bàn tay bạn. Phần lửa của bạn sẽ cháy cho ai?
choice.root_fire.1 = Giữ thành trên mây
choice.root_fire.1.leads = Bạn ở lại chăm lửa, và mỗi mùa đông đem hơi ấm xuống cho đất. Việc này không có ngày xong.
choice.root_fire.2 = Trả lửa cho đất
choice.root_fire.2.leads = Thành sẽ hạ xuống từng chút một, chậm tới mức không ai ngã. Một ngày nào đó sẽ không còn người trên và người dưới.

[scene]
land_answers.1.speaker = village_guard
land_answers.1.text = Bạn đặt tay xuống đây mà xem. Ấm, phải không? Chỗ nào bạn ở lâu, chỗ đó đều ấm lên.
land_answers.2.speaker = provisioner
land_answers.2.text = Tôi đếm rồi: ruộng của bạn, thú của bạn, giờ tới tiền đồn. Trùng hợp ba lần thì không gọi là trùng hợp nữa.
land_answers.3.speaker = village_guard
land_answers.3.text = Trên Vân Thành có một người gác tháp. Người ta đồn rằng ông ấy biết mọi chuyện đã xảy ra. Bạn nên hỏi ông ấy, bạn là ai.
fifteenth.1.speaker = tower_keeper
fifteenth.1.text = Ngươi thấy một cái hố giữa đất, sâu tới mức nhìn xuống như nhìn mặt trời. Bảy người giữ lửa đứng quanh, tay không.
fifteenth.2.speaker = tower_keeper
fifteenth.2.text = Họ nâng ngọn lửa ra khỏi lòng đất và đặt nó dưới nền tháp. Lúc ấy, cả thành phố nhẹ đi như một hơi thở.
fifteenth.3.speaker = tower_keeper
fifteenth.3.text = Vân Thành bay bằng hơi ấm của mặt đất. Đó là điều Trưởng Lão chưa nói với ngươi.
who_climbed.1.speaker = tower_keeper
who_climbed.1.text = Bảy người nâng lửa. Bốn người hóa tro trong năm đầu, hai người bỏ xuống đất. Một trong hai kẻ bỏ đi, giờ tự xưng là Lãnh Chúa.
who_climbed.2.speaker = tower_keeper
who_climbed.2.text = Người thứ bảy ở lại lâu nhất. Một đêm, người ấy leo lên đỉnh tháp, để lại một thứ, rồi đi xuống bằng đôi mắt trống rỗng.
who_climbed.3.speaker = tower_keeper
who_climbed.3.text = Ta không nhìn rõ mặt. Ta chỉ nhớ bàn tay, dính tro, rửa không ra.
confession.1.speaker = elder
confession.1.text = Đất lạnh thật. Ta nghe người ta kể, mà chưa bao giờ tự mình đặt chân xuống.
confession.2.speaker = elder
confession.2.text = Ta là người cầm rìu đêm ấy. Nước đang dâng, tàu quá nặng, và ta chọn cứu một nửa còn hơn mất tất cả. Ta vẫn nghĩ mình đúng, và chưa đêm nào ngủ được.
confession.3.speaker = elder
confession.3.text = Nhưng ta đã giấu: lửa nâng thành là lửa của đất, và vì thế đất nguội. Mỗi Tàn Lửa con mang về là một chiếc chăn ta kéo khỏi người họ.
confession.4.speaker = elder
confession.4.text = Con muốn làm gì với ta cũng được. Chỉ xin con nghĩ tới những đứa trẻ trên kia, chúng chưa từng cắt sợi dây nào.
standing_together.1.speaker = village_guard
standing_together.1.text = Lúc con quái ngã, có người lính trên thành đỡ tôi dậy. Tay anh ta run y như tay tôi.
standing_together.2.speaker = village_guard
standing_together.2.text = Cả đời tôi nghe rằng người trên đó không có tim. Giờ tôi phải nghĩ lại từ đầu.
four_wardens.1.speaker = shrine_keeper
four_wardens.1.text = Cây, vua, mẹ và kẻ đứng gác. Bốn người cuối cùng còn nhớ cách ôm lửa mà không hỏi được gì cho mình.
four_wardens.2.speaker = shrine_keeper
four_wardens.2.text = Họ không canh giữ lửa khỏi con. Họ giữ lửa chờ một người giữ lửa quay lại.
four_wardens.3.speaker = shrine_keeper
four_wardens.3.text = Ta không hỏi con là ai nữa. Ta chỉ hỏi con sẽ đem chúng đi đâu.
memory.1.speaker = tower_keeper
memory.1.text = Ngươi là người thứ bảy. Chính tay ngươi đặt Lửa Gốc dưới nền tháp, và chính ngươi chăm nó cho tới đêm cuối.
memory.2.speaker = tower_keeper
memory.2.text = Ngươi biết cách trả lửa cho đất. Một bên là thành phố trên đầu, một bên là mặt đất dưới chân, và ngươi không chọn nổi.
memory.3.speaker = tower_keeper
memory.3.text = Nên ngươi gửi ký ức lại đây, để không ai ép được ngươi, kể cả chính ngươi. Ngươi dặn ta: "Trả lại khi ta đã sống ở cả hai nơi".
memory.4.speaker = tower_keeper
memory.4.text = Ngươi đã ngủ trên giường của họ, ăn bánh của họ và chôn người của họ. Giờ thì ngươi chọn được rồi.
ending.1.speaker = tower_keeper
ending.1.text = Gửi người giữ lửa. Ta viết lại con đường ngươi đã đi, phòng khi có ngày ngươi lại muốn quên.
ending.2.speaker = tower_keeper
ending.2.text.first_ember_1 = Tàn Lửa đầu tiên, ngươi đem lên thành. Ngươi chưa biết sự thật, nhưng đã thấy một người già sợ hãi và không quay lưng.
ending.2.text.first_ember_2 = Tàn Lửa đầu tiên, ngươi để lại cho một ngôi làng. Ngươi chưa biết sự thật, nhưng đã thấy một cái giếng đóng băng và không quay lưng.
ending.3.speaker = tower_keeper
ending.3.text.confession_1 = Khi Trưởng Lão thú nhận, ngươi giữ kín cho ông. Không ai dưới đất biết ngươi đã mang gì thay họ, trừ ta.
ending.3.text.confession_2 = Khi Trưởng Lão thú nhận, ngươi nói ra cho mọi người. Bốn mươi cái tên giờ được khắc ở bến cũ, và ông tự tay khắc từng chữ.
ending.4.speaker = tower_keeper
ending.4.text.embers_1 = Bốn Tàn Lửa ngươi trao cho Vân Thành. Dưới kia, bốn vùng đất học cách nhóm bếp chung, và họ sống.
ending.4.text.embers_2 = Bốn Tàn Lửa ngươi trả về chỗ cũ. Nơi Khổng Lồ từng quỳ, nay có một cây non mọc lên.
ending.5.speaker = tower_keeper
ending.5.text.root_fire_1 = Và Lửa Gốc, ngươi giữ lại trên mây. Đêm đêm ta thấy ngươi ngồi bên nó, rồi sáng ra đem than hồng xuống núi. Ngươi không để ai phải chọn thay mình nữa.
ending.5.text.root_fire_2 = Và Lửa Gốc, ngươi trả phần mình cho đất. Sáng nay ta đo mây ở lan can, thành đã thấp đi một gang tay. Không ai ngã, và lũ trẻ đang đoán xem bao giờ thì chạm được ngọn cây.
ending.6.speaker = tower_keeper
ending.6.text = Mỗi người giữ lửa chỉ quyết được phần lửa của mình, và phần của ngươi đã xong. Lửa còn thì người còn. Khi nào mỏi chân, cửa tháp vẫn mở.

[title]
fire_keeper = Người Giữ Lửa
fire_returner = Người Trả Lửa
```

### English

```ini
[quest]
chapter.6 = Chapter 6 — The land answers
chapter.7 = Chapter 7 — The tower remembers
chapter.8 = Chapter 8 — Torn places
chapter.9 = Chapter 9 — The Land-Wardens
chapter.10 = Chapter 10 — The keeper of the fire

mastery_gem.done = There, it sits. Stones from below can shine too; it is only that nobody had asked them lately.
mastery_gem.hint = At a forge press {key_forge} and open Gems: drill a gem slot in tier 3 gear with a Drill Bit, cut a Rough Gem and set it in.
mastery_scroll.text = Fire keepers of old wrote the name of a land on their blade, to remember whom they carried it for. Try your hand at a scroll. Poor letters will do; the land gives no marks.
mastery_scroll.done = That is a very old script. Did you learn it somewhere, or did you remember it?
mastery_scroll.hint = Gather arcane dust, silk thread and moth dust, and scribe a minor scroll at an Alchemy Bench.
mastery_plot.text = Seeds, is it? They call me a fool for stocking them, with the ground as cold as this. You go and break a plot and show them!
mastery_plot.done = Oh, look, there is steam where you dug! Twenty years of selling seeds and I never saw that.
mastery_plot.hint = Take your hammer and lay a farm plot with 2 logs on lush plains or other farm soil.
mastery_harvest.text = Once it is sown you wait, and no coin buys you out of that. Keep it watered and pick it ripe. Three times, and I hang up a sign that says "the soil is good"!
mastery_harvest.done = Three harvests! My seeds sold out this morning, and the whole village is in the fields.
mastery_harvest.hint = Press {key} on your own plot to take a ripe crop.
mastery_pet.text = Beasts turn savage from cold, not from malice. Try to bring one home without killing it. You will find that harder.
mastery_pet.done = It sleeps right against your feet. Near you, it is warm.
mastery_pet.hint = Hurt a beast below a quarter of its health, then use taming bait beside it. Slimes, boars and wolves will do.
land_breathes.text = One of our outposts has been in monster hands since before I was born. Now people have seeds and beasts, and lack only a place to stand. Help us take it back.
land_breathes.done = Our flag is up again! The old ones wept; they never thought they would live to see it.

tower_keeper.text = You made the land breathe, and the tower heard it. I keep its door, in Skyhaven. Come, if you would know why there is ash on your hands.
tower_keeper.done = I have waited long. Each floor holds a piece of the Night of the Cut Ropes. I tell nothing; I only open the door.
tower_five.text = The first five floors are the dock that night: running feet, and names called in the dark. Climb. The shades you fight are what those people feared.
tower_five.done = You heard the ropes part. Whoever held the axe that night wept all the while, and did not stop.
buried_night.text = The boats took people that night, and no belongings. Everyone buried what they loved best and trusted to be back in the morning. Dig up one of those chests.
buried_night.done = A pair of child's shoes, wrapped with care. They truly believed in that morning.
buried_night.hint = Find a treasure map, go where it points, and dig.
tower_ten.text = The next five are the morning after, seen from the ground. The grass turns white, and nobody yet knows why. Climb.
tower_ten.done = Did you see them looking up? They waved for three days.
tower_fifteen.text = Few reach the fifteenth floor, and those who do keep silent. It shows what was taken aboard before any person was. Are you certain?
tower_fifteen.done = Now you know what Skyhaven flies on. Sit a while, your legs are shaking.
tower_asks.text = There is a question you did not ask; I saw it on you from the foot of the stairs. Come back and ask it. I will answer the part that I may.
tower_asks.done = The rest is on the thirtieth floor. It is not mine, so I cannot give it to you.

together_post.text = Since we took the outpost back, more monsters come. Every home needs a place to keep watch. Build a guard post at your base.
together_post.done = That will stand. The whole lane sleeps tonight, and so do I.
together_rift_one.text = Hush, do you hear it? Tearing. Where the fire was pulled out, the land ripped, and it never healed.
together_rift_one.done = You closed one stitch. A small one. But it cries less now.
together_rift_one.hint = One to four can enter: see the Rift Keeper in Skyhaven. You may skip this in the book for no reward.
together_horn.text = Only sitting and waiting wears a guard down. Forge a war horn and call them when you are ready for them. And those who are lost will hear that there is still a fire here.
together_horn.done = I heard it from the village gate. Two far households heard it too, and they are moving in.
together_horn.hint = Blow it beside your guard post to call an attack on your base. Guildmates you let build there can help you hold.
together_rift_five.text = Deeper down, the tear narrows. At the bottom someone stands with their back to us. I never dared to call.
together_rift_five.done = It turned and looked at you? It has never turned for anyone.
together_rift_five.hint = Each cleared tier opens the next, alone or with up to three others. You may skip this in the book for no reward.
together_outpost.text = One more outpost is left, right in the shadow of Skyhaven. The Elder sends word of coming down to meet you there. In all my years I never saw the Elder set foot on the ground.
together_outpost.done = It is ours again. The Elder is waiting out there, alone, with nobody at hand.
together_boss.text = Some monsters are too great for any one village. This time people from the city are coming down with spears to stand beside us. Will you come along?
together_boss.done = Those from above and those from below, all in one line. I want to remember this day.
together_boss.hint = Every two hours a great beast rises; watch the map and do your part. You may skip this in the book for no reward.
together_boss.hint_horn = A great beast rises every two hours, or when you blow a Titan Horn in the open. You may skip this in the book for no reward.

far_rootwarden.text = Four great Land-Wardens remain, and the fire has burned away their wits. The first is the Elder Rootwarden. Birds once nested on its shoulders, so see it off gently.
far_rootwarden.text.confession_1 = You told no one, and I understand; but silence weighs like stone. Four great Land-Wardens remain, and the fire has burned away their wits. See off the Elder Rootwarden first, and gently, for birds once nested on its shoulders.
far_rootwarden.text.confession_2 = Since you told them the truth, people come to the shrine to weep, and then stay to sweep the yard. Four great Land-Wardens remain, and the fire has burned away their wits. See off the Elder Rootwarden first, and gently, for birds once nested on its shoulders.
far_rootwarden.done = Before it fell it spread its crown to keep the ash off you. Carry its Ember with care.
far_rootwarden.hint = It lairs in ancient forests and blossom woods.
far_pharaoh.text = The Sun Scarab Pharaoh rules a land without people. He holds the fire so that the tombs of his folk stay warm. Tell him that they sleep in peace.
far_pharaoh.done = He asked you if anyone was left. You gave him the right answer.
far_pharaoh.hint = He walks the dunes and the savanna.
far_matriarch.text = The Mire Matriarch never had children. Those she fed were lost ones, and the fire turned them into a brood of monsters. I would rather not ask this of you, but there is nobody else.
far_matriarch.done = She sang to them until her last breath. Tonight I will light a lamp for every one.
far_matriarch.hint = She dwells in the swamps and jungles.
far_boat.text = The last of the wardens is far to the north, and to understand it you must first go out to sea. There is something I have kept to myself too long. Build yourself a boat, child.
far_boat.done = It floats, so it is a good boat. Listen now: not every ship rose that night.
far_chest.text = Some were too heavy, and came down in the sea before dawn. Forty years I have fished here to sit close to them. Go down and open a chest for me.
far_chest.done = The list of those aboard... my wife's name is on it. Thank you, child. Now I can just fish.
far_chest.hint = Beat the guards of a wreck or a sunken temple, and its chest opens.
far_titan.text = The Glacial Titan keeps the north wind off the whole land, and has stood there too long. The fire in its chest is no bigger than a pea. Go soon, and it will hurt a little less.
far_titan.done = It knelt before you raised a hand. I think that it knew you.
far_titan.hint = It walks where the tundra meets the peaks.

storm_roc.text = The wardens are at rest, but the one who burns is not. The Tempest Roc is his eye in the sky. While it flies, he knows wherever you go.
storm_roc.text.embers_1 = The four Embers are in the city, and four lands share their blankets. Now there is the one who burns, and the Tempest Roc is his eye in the sky. Bring it down, so that he does not see you come.
storm_roc.text.embers_2 = The four lands have their fire again, and this morning I saw flowers in the snow. Now there is the one who burns, and the Tempest Roc is his eye in the sky. Bring it down, so that he does not see you come.
storm_roc.done = The sky is quiet. He has lost his eyes, and for the first time it is he who must wait.
storm_roc.hint = It nests high in the alpine peaks.
storm_boots.text = The ground around him is live coal, and common boots burn in three steps. Make a pair out of storm scales. I once made such a pair for a fire keeper, just your size.
storm_boots.done = A perfect fit. I thought so.
storm_boots.hint = Scales, feathers and starfall steel: craft the striders at an Alchemy Bench.
storm_inn.text = My house is near the ashland, and travellers mostly sleep here once and do not return. I do not ask where you go. I keep the bed warm and wait for the key.
storm_inn.done = You slept soundly, without a word. Keep the key, and bring it back when you return.
storm_inn.hint = Wayfarer inns stand in the ashland, the red mesa and the high peaks. Go to a bed to lie down.
storm_overlord.text = He was the best of the fire keepers, and my friend. He means to burn the city so that the fire flows back into the land, and he will not ask who is still up here. I dare not beg you to spare him.
storm_overlord.done = What did he say before he went out? "Have you forgotten that it was you who taught me to keep a fire?" You... go up the tower.
storm_overlord.hint = He rules the volcanic ashland and the red mesa.
storm_summit.text = You have met everyone, and only you are missing. The thirtieth floor holds what you left with me. I have kept this door for today alone.
storm_summit.done = I have given all of it back. From now on I am only someone who keeps a door.
storm_elder.text = You remember everything now, do you not? Come home and sit beside me. This time I have no errand for you, only a question.
storm_elder.done = I cut the ropes in fear, and lived in that fear ever after. You chose without it. Thank you.

choice.confession.ask = The Elder has told you everything. What will you do with the truth?
choice.confession.1 = Keep the secret
choice.confession.1.leads = Both sides go on standing in one line, as today. You alone will have to carry it.
choice.confession.2 = Tell the villagers
choice.confession.2.leads = They will rage and weep, and then know what they lost. The Elder will have to look them in the eye.
choice.embers.ask = The four Embers lie side by side, bright as stars. Where shall they go?
choice.embers.1 = Bring them to Skyhaven
choice.embers.1.leads = The Heart Fire brightens, and the city stops sinking. The four lands must warm one another.
choice.embers.2 = Return them to the four lands
choice.embers.2.leads = The ice halts where the wardens stood. Skyhaven goes on sinking, little by little.
choice.root_fire.ask = The Heart Fire knows your hand. For whom shall your share of it burn?
choice.root_fire.1 = Keep the city in the clouds
choice.root_fire.1.leads = You stay to tend the fire, and every winter you carry warmth down to the land. That work is never done.
choice.root_fire.2 = Give the fire back to the land
choice.root_fire.2.leads = The city comes down bit by bit, so slowly that nobody falls. One day there will be no above and no below.

[scene]
land_answers.1.speaker = village_guard
land_answers.1.text = Put your hand down here. Warm, is it not? Wherever you stay for long, the ground grows warm.
land_answers.2.speaker = provisioner
land_answers.2.text = I have been counting: your field, your beast, and now the outpost. Chance that comes three times is not called chance any more.
land_answers.3.speaker = village_guard
land_answers.3.text = There is a keeper at the tower in Skyhaven, who is said to know all that ever happened. You should go and ask who you are.
fifteenth.1.speaker = tower_keeper
fifteenth.1.text = You see a pit in the earth, so deep that looking down is like looking at the sun. Seven fire keepers stand around it with bare hands.
fifteenth.2.speaker = tower_keeper
fifteenth.2.text = They lift the fire out of the land and lay it under the tower. In that moment a whole city grows as light as a breath.
fifteenth.3.speaker = tower_keeper
fifteenth.3.text = Skyhaven flies on the warmth of the ground. That is what the Elder has not told you.
who_climbed.1.speaker = tower_keeper
who_climbed.1.text = Seven lifted the fire. Four were ash within a year, and two went down to the land. One of those two now calls himself Overlord.
who_climbed.2.speaker = tower_keeper
who_climbed.2.text = The seventh stayed the longest. One night that one climbed to the top, left something there, and came down with empty eyes.
who_climbed.3.speaker = tower_keeper
who_climbed.3.text = I did not see the face. I remember only the hands, with ash on them that would not wash off.
confession.1.speaker = elder
confession.1.text = The ground really is cold. I was told of it, and never once set my own foot on it.
confession.2.speaker = elder
confession.2.text = Mine was the hand on the axe that night. The water was rising, the ships were too heavy, and I chose to save half rather than lose all. I still think that I was right, and I have not slept a night since.
confession.3.speaker = elder
confession.3.text = But this I hid: the fire that lifts the city is the land's own, and that is why the land went cold. Every Ember you bring me is a blanket I pull off those people.
confession.4.speaker = elder
confession.4.text = Do with me what you will. Only think of the children up there, who never cut a rope.
standing_together.1.speaker = village_guard
standing_together.1.text = When the beast fell, a soldier from the city helped me up. That hand shook just as mine did.
standing_together.2.speaker = village_guard
standing_together.2.text = All my life I heard that people up there have no heart. Now I must think it all through again.
four_wardens.1.speaker = shrine_keeper
four_wardens.1.text = A tree, a king, a mother and a sentinel. The last four who knew how to hold a fire and ask nothing for themselves.
four_wardens.2.speaker = shrine_keeper
four_wardens.2.text = They did not guard the fire against you. They kept it for the day a fire keeper would return.
four_wardens.3.speaker = shrine_keeper
four_wardens.3.text = I no longer ask who you are. I only ask where you will take them.
memory.1.speaker = tower_keeper
memory.1.text = You are the seventh. Your own hands laid the Heart Fire under the tower, and you tended it until the last night.
memory.2.speaker = tower_keeper
memory.2.text = You knew how to give the fire back. There was a city over your head and a land under your feet, and you could not choose.
memory.3.speaker = tower_keeper
memory.3.text = So you left your memory here, where nobody could force you, not even yourself. You told me: "Give it back when I have lived in both places".
memory.4.speaker = tower_keeper
memory.4.text = You have slept in their beds, eaten their bread and buried their dead. Now you can choose.
ending.1.speaker = tower_keeper
ending.1.text = To the keeper of the fire. I have written down the road you took, in case you ever wish to forget again.
ending.2.speaker = tower_keeper
ending.2.text.first_ember_1 = The first Ember you brought up to the city. You did not know the truth yet, but you saw an old soul afraid and did not turn away.
ending.2.text.first_ember_2 = The first Ember you left with a village. You did not know the truth yet, but you saw a frozen well and did not turn away.
ending.3.speaker = tower_keeper
ending.3.text.confession_1 = When the Elder confessed, you kept the secret. Nobody below knows what you carried for them, except me.
ending.3.text.confession_2 = When the Elder confessed, you told everyone. Forty names now stand carved at the old dock, and the Elder carved every letter.
ending.4.speaker = tower_keeper
ending.4.text.embers_1 = The four Embers you gave to Skyhaven. Down below, four lands learned to share one hearth, and they live.
ending.4.text.embers_2 = The four Embers you returned to where they were. Where the Titan knelt, a young tree is growing.
ending.5.speaker = tower_keeper
ending.5.text.root_fire_1 = And the Heart Fire you kept in the clouds. At night I see you sit beside it, and in the morning you carry live coals down the mountain. You let nobody choose in your place any more.
ending.5.text.root_fire_2 = And your share of the Heart Fire you gave back to the land. This morning I measured the clouds at the railing, and the city is a hand lower. Nobody fell, and the children are guessing when they will touch the treetops.
ending.6.speaker = tower_keeper
ending.6.text = Each fire keeper can only decide over their own share, and yours is done. While the fire lives, so do we. When your feet are tired, the tower door is open.

[title]
fire_keeper = Keeper of the Fire
fire_returner = Returner of the Fire
```

The name and description of the two achievements are yours to write, in the same voice and without telling the end.

## Definition of done

- [ ] Every line above is in the two files, or its change is listed in the PR.
- [ ] The tests of task 5 pass, and fail when a line, a page, a variant or a title is taken out.
- [ ] `git grep -n "text_horn"` finds nothing.
- [ ] `WordingTests` and the localization suites pass without a new exception.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

Run one `dotnet` command at a time.

```bash
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- The side stories of ADR-223 D12.
- Any change of the world that other players could see.
