# 448 — The story, chapters 1 to 5

> **Type:** feat
> **Scope:** `resources/localization`, `resources/config`
> **Depends on:** 446, merged. Starts beside 447; the last merge of `master`, the gate and the pull request wait until 447 is merged.
> **Declared paths:**
> - `resources/localization/en.ini`, `resources/localization/vi.ini`
> - `resources/config/quests.json`
> - `tests/desktop/**`, `tests/server/Carbon.Host.Tests/**`, `tests/engine/Carbon.Progression.Tests/**`
> - `docs/gameplay/quests.md`

## Context

Third part of ADR-223: the words of the first half, the first five scenes after the opening, and the first choice. The owner's coordinator wrote the words; they are the content of this prompt and go in as they stand.

## Findings

- Verified: 447 gives a letter the parts `text`, `waiting`, `done` and `hint`, scenes `scene.<id>.<n>.text` and `.speaker`, variants by an answer, and the words of a choice. 446 gave the quests `speaker`, `scene` and `choice`.
- Verified: `WordingTests` holds the goals to the names of the game and forbids retired names; `QuestKeyHintTests` and others quote quest lines.

## Tasks

1. Put in the words below, in both languages. A line that is not listed (`goal` above all) stays as it is. The keys a `hint` names are placeholders, as the old `text` had them.
2. Set the scenes and the choice in `quests.json`: `warmth` at `first_bed`, `winters` at `sharpen`, `sinking` at `boar_trouble`, `badges` at `alchemist`, `first_ember` at `first_boss` with the choice `first_ember`. `awakening` is the opening scene. Set `first_hunt` to the speaker `village_guard` and `deep_forest` to `old_angler`; the others stay.
3. Tests: every quest of chapters 1 to 5 has `text` and `done` in both languages; every scene and choice named in `quests.json` has its words, every page a speaker that exists, and both options their lines; the same variants exist in both languages; no line has more than three sentences. Write them over the whole chain where the later chapters already pass, and over these five where they do not.
4. Play the five chapters in a test with real hand-ins, once for each answer, and check that the letter of `mastery_gem` is the one for the answer.
5. Bring `docs/gameplay/quests.md` up to date; the story itself is told only in the locale files and ADR-223.

## Constraints

- Change a line only when a test for names or length forbids it, by as little as possible, and list each change in the PR.
- No text hints at what chapter 7 reveals beyond what stands here.
- Rewards, goals and the order of the chain do not change.
- Old lines that are replaced are deleted; nothing reads them.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## The words

### Vietnamese

```ini
[quest]
chapter.1 = Chương 1 — Người dưới chân tháp
chapter.2 = Chương 2 — Mái nhà dưới đất
chapter.3 = Chương 3 — Ngọn lửa sắp tắt
chapter.4 = Chương 4 — Xương mang phù hiệu
chapter.5 = Chương 5 — Tàn Lửa đầu tiên

first_wood.text = Con tỉnh rồi. Lính gác thấy con nằm dưới chân tháp, tay đầy tro, hỏi gì cũng không nhớ. Trên này không có cây nào để sưởi ấm cho con: hãy xuống Hạ Giới kiếm ít củi trước khi trời tối.
first_wood.done = Ngần ấy củi đủ cho một đêm. Con làm việc này quen tay lắm, như đã giữ lửa từ lâu.
first_wood.hint = Khinh khí cầu ở phía nam quảng trường: nhấn {key} để xuống. Giữ {key_attack} vào cây để chặt.
first_blade.text = Khoan đã, định đi tay không à? Dưới này đêm nào cũng có người mất tích. Làm lấy một thanh kiếm gỗ rồi hãy bước tiếp.
first_blade.done = Cầm được đấy. Nhớ đưa mũi kiếm về phía con quái, đừng về phía tôi.
first_blade.hint = Xẻ gỗ thành ván, lấy sợi thực vật ở bụi cây khô trên đồng (slime cũng rơi), rồi đẽo kiếm trong bảng chế tạo.
first_hunt.text = Slime tràn ra đồng nhiều hơn mọi năm. Chúng tìm chỗ ấm, mà chỗ ấm thì càng ngày càng ít. Giúp tôi dọn bớt trước khi chúng bò vào làng.
first_hunt.done = Đồng yên rồi. Lạ thật, chúng cứ bò theo bạn như theo một bếp lửa.
first_fire.text = Trời tối rồi đấy. Ở đây ai cũng thuộc một câu: lửa còn thì người còn. Nhóm một đống lửa trại đi.
first_fire.done = Lửa bén nhanh thật. Tôi nhóm cả đời cũng chưa lần nào được thế.
first_fire.hint = Bện 3 sợi thực vật thành dây thừng, làm Búa Xây Dựng Gỗ bằng dây và 3 khúc gỗ, rồi cầm búa dựng lửa trại.
first_bed.text = Khách ngồi ngủ gật bên lửa thế kia thì sáng ra gãy cổ mất. Đóng lấy một chiếc giường gỗ đi. Có giường rồi thì chỗ này mới gọi là chỗ của mình.
first_bed.done = Đấy, trông đã giống một mái nhà. Ngồi xuống đây, tôi kể khách nghe chuyện này.

first_night.text = Ngủ đi, tôi trông lửa cho. Ở đây người ta không hỏi khách từ đâu tới, chỉ hỏi sáng mai khách có dậy không.
first_night.done = Khách nói mớ suốt đêm. Cứ nhắc mãi: "đừng để nó tắt".
first_night.hint = Đến cạnh giường rồi nhấn {rest} để nằm xuống.
workshop.text = Nghe nói có người mới định ở lại. Ở lại thì phải làm được đồ, mà làm đồ thì cần bàn. Dựng một Bàn Chế Tác đi, rồi ta nói chuyện.
workshop.done = Chân bàn hơi lệch. Nhưng đứng được, thế là hơn khối thứ trên kia.
stone_tools.text = Gỗ không cãi lại được đá. Làm một cái cuốc đá, rồi mạch nào trong núi cũng phải mở cửa.
stone_tools.done = Cuốc tốt. Ngày trước ta làm thứ này cho cả một đội lính.
storage.text = Ở Hạ Giới, mùa đông năm nào cũng dài thêm vài ngày. Nhà nào không có kho thì không qua nổi. Đóng một chiếc rương gỗ mà cất dần đi.
storage.done = Khách cất củi trước, đồ ăn sau. Dân ở đây cũng thế.
sharpen.text = Đưa đồ đây ta xem. Cùn. Ra đe mà mài một món cho ra hồn, hỏng thì làm lại, ta cũng hỏng cả nghìn lần rồi.
sharpen.done = Bén rồi. Bàn tay này từng cầm búa, hoặc cầm thứ gì nóng hơn.
sharpen.hint = Cường hóa ở chỗ thợ rèn hoặc ở đe rèn.

meet_elder.text = Con đã sống được dưới đất, vậy là đủ sức nghe chuyện này. Hãy lên quảng trường Vân Thành gặp ta. Có những điều ta không muốn viết trong thư.
meet_elder.done = Lại gần đây. Con nhìn mép thành đi: tuần trước, mây còn ở dưới chân lan can.
meet_smith.text = Trưởng Lão gửi người tới à? Vào đi, đứng xa cái lò ra. Khoan, đưa bàn tay ta xem.
meet_smith.done = Vết tro này rửa không ra đâu. Đừng hỏi ta. Hỏi người đã sai bạn xuống đây ấy.
first_catch.text = Lại đây ngồi, cá không cắn người vội. Lão câu ở bến này từ hồi nước còn ấm. Thả cần bắt vài con đi, rồi lão kể cho nghe.
first_catch.done = Ba con, nhỏ bằng nửa ngày trước. Nước lạnh thì cá không lớn, lão nói mãi mà trên thành có ai nghe.
first_catch.hint = Cầm cần câu, nhấp vào mặt nước và giật khi cá cắn.
deep_forest.text = Chỗ già nhất của đất này là Rừng Cổ Thụ. Người ta bảo dưới gốc cây lớn nhất có thứ giữ cho rừng khỏi đóng băng. Đi mà xem, đừng chạm vào.
deep_forest.done = Thấy chưa? Trong ấy không có tuyết. Cả vùng này chỉ còn nó là không có tuyết.
boar_trouble.text = Lợn Rừng Lưng Gai bỏ rừng xuống phá ruộng. Mọi khi chúng đâu có tới gần người. Chặn chúng lại giúp tôi, không thì mùa này cả làng nhịn đói.
boar_trouble.done = Ruộng giữ được rồi. Nhưng chúng không đi kiếm ăn đâu, chúng chạy trốn thứ gì đó.

into_dark.text = Muốn biết đất này bị gì thì phải xuống dưới mà nhìn. Tìm Cửa Hầm, mang theo đuốc. Ta từng có người quen dưới đó.
into_dark.done = Lạnh hơn trên mặt đất, phải không? Lẽ ra càng xuống sâu phải càng ấm.
iron_seam.text = Mạch sắt dưới ấy đóng sương rồi, đợi nữa là không đục nổi. Mang cho ta một mẻ. Ta sẽ trả công tử tế.
iron_seam.done = Sắt tốt. Cùng một mạch với sắt của đội lính năm xưa.
bone_hunt.text = Thợ mỏ bảo có bộ xương biết giương cung, đứng thành hàng như đang canh gác. Cho chúng nghỉ đi. Và xem chúng đeo gì trên ngực.
bone_hunt.done = Chúng giữ đúng đội hình đến lúc ngã xuống. Một bộ xương rơi lại tấm phù hiệu, mặt sau khắc hình đám mây.
bones_badge.text = Trong tay bạn là phù hiệu Vân Thành, cũ nhưng không lẫn được. Chỉ một người ở đây rèn ra loại này. Đem nó tới lò rèn.
bones_badge.done = ...Cái này ta làm. Ta làm bốn mươi cái, cho bốn mươi người. Họ được lệnh giữ bến cho tới khi thành quay lại đón.
alchemist.text = Thợ rèn nhờ ta chăm vết thương cho con, và nhờ ta nói điều ông ấy không nói nổi. Pha vài Bình Máu Nhỏ trước đã. Chuyện này cần ngồi yên mà nghe.
alchemist.done = Tay con pha thuốc không run. Vậy ta kể đây.
alchemist.hint = Pha ở Bàn Giả Kim hoặc ngay cạnh Người Giữ Điện.

forged_blade.text = Kiếm gỗ không đi được tới chỗ bạn sắp tới. Nung đồng, rèn một thanh cho hẳn hoi. Ta không muốn làm thêm tấm phù hiệu nào nữa.
forged_blade.done = Thanh này sẽ không gãy. Nếu nó gãy, quay lại mắng ta.
board_work.text = Trước khi đi lo chuyện lớn, lo giúp dân một chuyện nhỏ đã. Xem Bảng Truy Nã, nhận một việc và làm cho xong. Người ta cần biết bạn đứng về phía ai.
board_work.done = Cả làng nhắc tên bạn. Lâu rồi mới có người từ trên kia xuống mà làm được việc gì.
keeper_words.text = Con sắp đi tìm một con trùm. Dân gian gọi vậy, sách cũ gọi khác. Ghé điện gặp ta trước khi con rút kiếm.
keeper_words.done = Sách gọi chúng là Người Hộ Địa. Mỗi kẻ giữ một vùng đất. Con hãy tự hỏi: giữ khỏi cái gì?
report_elder.text = Tháp canh báo thành lại tụt thêm một sải. Về gặp ta ngay. Ta sẽ nói con cần mang thứ gì về.
report_elder.done = Trong mình kẻ giữ đất có một Tàn Lửa. Lửa Gốc cần nó, và thành cần Lửa Gốc. Đừng nghe những gì người dưới ấy kể, họ đã khổ quá lâu rồi.
first_boss.text = Người già trong làng bảo đừng đụng vào nó, người trên thành bảo phải đụng. Tôi chỉ là lính gác. Chuẩn bị cho kỹ, rồi tự bạn nhìn nó mà quyết.
first_boss.done = Nó ngã rồi. Dưới thân nó có một đốm lửa nhỏ, và nó nằm cuộn lại như đang che cho đốm lửa ấy.
first_boss.hint = Trùm ở những vùng riêng và hang sâu. Mang theo thuốc và đồ đã cường hóa.

mastery_gem.text.first_ember_1 = Trưởng Lão vui lắm hả. Dưới này sáng nay giếng đóng băng. Thôi, làm việc đi: đồ tốt không chỉ cần lưỡi sắc, khảm cho nó một viên ngọc.
mastery_gem.text.first_ember_2 = Sáng nay giếng làng không đóng băng. Ta không hỏi vì sao. Lại đây, ta chỉ cho cách khảm một viên ngọc, khỏi lấy tiền công.

choice.first_ember.ask = Tàn Lửa nằm trong tay bạn, ấm mà không bỏng. Bạn sẽ đem nó đi đâu?
choice.first_ember.1 = Đưa cho Trưởng Lão
choice.first_ember.1.leads = Vân Thành ngừng chìm một thời gian. Ngôi làng này sẽ lạnh hơn.
choice.first_ember.2 = Để lại cho làng
choice.first_ember.2.leads = Ngôi làng qua được mùa đông. Trưởng Lão sẽ biết.

[scene]
awakening.1.speaker = elder
awakening.1.text = Đừng ngồi dậy vội. Con nằm dưới chân tháp, áo cháy sém, mà không có vết bỏng nào.
awakening.2.speaker = elder
awakening.2.text = Con tên gì, từ đâu tới? Không nhớ cũng không sao. Ở Vân Thành, nhiều người cũng không muốn nhớ.
awakening.3.speaker = elder
awakening.3.text = Ta không có nhiều thời gian, mà thành này cũng vậy. Nghỉ đi, rồi giúp ta một việc.
warmth.1.speaker = innkeeper
warmth.1.text = Bà tôi kể, hồi xưa ở đây chân trần đi trên đất cũng thấy ấm. Ấm từ dưới lên, như đứng trên lưng con vật đang ngủ.
warmth.2.speaker = innkeeper
warmth.2.text = Rồi một đêm, cả một thành phố bứt khỏi mặt đất bay lên. Sáng hôm sau, đất nguội.
warmth.3.speaker = innkeeper
warmth.3.text = Chắc là trùng hợp thôi. Khách ngủ ngon nhé.
winters.1.speaker = master_blacksmith
winters.1.text = Ta ghi lại từng mùa đông trên cột lò. Năm đầu, một vạch ngắn. Năm nay, hết cột rồi.
winters.2.speaker = master_blacksmith
winters.2.text = Vạch đầu tiên là năm thành bay lên. Ta không nói gì hơn đâu. Ta chỉ đếm.
sinking.1.speaker = elder
sinking.1.text = Con đã thấy ruộng, rừng, sông. Giờ để ta nói thật một phần: Vân Thành đang chìm.
sinking.2.speaker = elder
sinking.2.text = Dưới nền tháp có Lửa Gốc. Nó nâng cả thành này lên. Mỗi mùa đông nó nhỏ đi một chút.
sinking.3.speaker = elder
sinking.3.text = Khi nó tắt, thành sẽ rơi xuống đầu những người con vừa giúp. Ta cần con, vì lửa không làm con bỏng.
badges.1.speaker = shrine_keeper
badges.1.text = Đêm thành bay lên, người ta gọi là Đêm Cắt Dây. Bến đông người quá, dây thì sắp đứt. Ai đó phải ra lệnh.
badges.2.speaker = shrine_keeper
badges.2.text = Bốn mươi người lính ở lại giữ bến, để dân kịp lên. Người ta hứa sẽ quay lại đón họ.
badges.3.speaker = shrine_keeper
badges.3.text = Họ vẫn đang đợi. Con trả phù hiệu cho thợ rèn là phải rồi: một trong bốn mươi người ấy là con trai ông.
first_ember.1.speaker = village_guard
first_ember.1.text = Tôi đứng xa mà thấy hết. Nó không hề đuổi theo bạn. Nó chỉ lùi lại, lùi mãi về phía đốm lửa.
first_ember.2.speaker = village_guard
first_ember.2.text = Giờ gió lạnh tràn vào đây rồi, bạn thấy không? Trước khi nó ngã, chỗ này không có gió.
```

### English

```ini
[quest]
chapter.1 = Chapter 1 — The one below the tower
chapter.2 = Chapter 2 — A roof on the ground
chapter.3 = Chapter 3 — A fire going out
chapter.4 = Chapter 4 — Bones with a badge
chapter.5 = Chapter 5 — The first Ember

first_wood.text = You are awake. The guards found you at the foot of the tower with ash on your hands and no answer to anything. We have no trees up here to warm you: go down to the Overworld and bring wood before dark.
first_wood.done = That will last a night. You do this with practised hands, as if you had long kept a fire.
first_wood.hint = The balloon is south of the plaza: press {key} to go down. Hold {key_attack} on a tree to fell it.
first_blade.text = Hold on, you mean to walk out there with bare hands? People go missing every night down here. Make yourself a Wood Sword first.
first_blade.done = That will do. Keep the point towards the monster, not towards me.
first_blade.hint = Saw logs into planks, pull plant fiber from dry shrubs on the plains (slimes drop it too), then carve the sword in the crafting window.
first_hunt.text = There are more slimes in the fields than any year before. They look for warm places, and there are fewer and fewer of those. Help me thin them out before they reach the village.
first_hunt.done = The fields are quiet. Strange, though: they crept after you as if you were a hearth.
first_fire.text = Here comes the dark. Everyone here knows one saying: while the fire lives, so do we. Light a campfire.
first_fire.done = It caught so fast. I have lit fires all my life and never had one do that.
first_fire.hint = Twist 3 plant fiber into rope, make a Wood Builder's Hammer from it and 3 logs, then raise a campfire with the hammer.
first_bed.text = Nod off by the fire like that and you will wake with a broken neck, traveller. Build a Wood Bed. Once there is a bed, a place is yours.
first_bed.done = There, it looks like a home already. Sit down, and I will tell you something.

first_night.text = Sleep. I will mind the fire. Nobody here asks where you came from, only whether you wake in the morning.
first_night.done = You talked in your sleep all night. The same words, over and over: "do not let it go out".
first_night.hint = Stand by your bed and press {rest} to lie down.
workshop.text = I hear someone new means to stay. Staying means making things, and making things takes a table. Raise a workbench, then we talk.
workshop.done = One leg is crooked. But it stands, which is more than I can say for some things up there.
stone_tools.text = Wood never won an argument with stone. Make a stone pickaxe and every seam in the hills has to open its door.
stone_tools.done = A good pick. I once made these for a whole company of soldiers.
storage.text = Every winter down here is a few days longer than the last. A house without a store does not see the end of it. Build a Wood Chest and start putting things by.
storage.done = Firewood first, food second. That is how we pack one, too.
sharpen.text = Let me see that: blunt. Take one piece to an anvil and make it worth carrying. If it fails, go again; I have failed a thousand times.
sharpen.done = Now it bites. That hand has held a hammer before, or something hotter.
sharpen.hint = Enhance at a blacksmith or an anvil.

meet_elder.text = You have lived through the land below, so you are strong enough to hear this. Come to the plaza of Skyhaven. Some things I will not put in a letter.
meet_elder.done = Come closer. Look at the edge of the city: last week the clouds were still below the railing.
meet_smith.text = The Elder sent you? Come in, and keep away from the furnace. Wait, show me that hand.
meet_smith.done = That ash does not wash off. Do not ask me. Ask the one who sent you down here.
first_catch.text = Sit with me, fish never hurry a soul. I have fished from this bank since the water was warm. Land a few, and I will tell you about it.
first_catch.done = Three, and half the size they used to be. Cold water grows no fish. I keep saying so, but who listens up there?
first_catch.hint = Hold a rod, click the water, and reel on the bite.
deep_forest.text = The oldest place in this land is an Ancient Forest. They say that something under the greatest tree keeps the wood from freezing. Go and look, but do not touch.
deep_forest.done = You saw? No snow in there. It is the last place hereabouts without any.
boar_trouble.text = Thornback boars have left the woods and are at our crops. They never used to come near people. Stop them for me, or the whole village goes hungry.
boar_trouble.done = We keep the harvest. But they were not looking for food. They were running from something.

into_dark.text = To learn what ails this land, go below and look. Find a cave entrance and carry a torch. I used to know people down there.
into_dark.done = Colder than up here, was it not? The deeper you go, the warmer it ought to be.
iron_seam.text = Frost is creeping into the iron down there, and soon no pick will bite. Bring me a load. I pay fairly.
iron_seam.done = Good iron. From the same seam as the soldiers' iron, all those years ago.
bone_hunt.text = The miners speak of bones that draw a bow and stand in line, as if on watch. Give them their rest. And look at what they wear on the chest.
bone_hunt.done = They kept their line until the last one fell. One of them dropped a badge with a cloud cut into the back.
bones_badge.text = The badge in your hand is Skyhaven's, old, but past mistaking. Only one person here ever made them. Take it to the forge.
bones_badge.done = ...I made this. I made forty, for forty people. They had orders to hold the dock until the city came back for them.
alchemist.text = The blacksmith asked me to see to your wounds, and to say what he cannot. Brew a few small health potions first. This is a story to sit still for.
alchemist.done = Your hands did not shake. Then I will tell you.
alchemist.hint = Brew at an Alchemy Bench or right beside the Shrine Keeper.

forged_blade.text = A wooden sword will not take you where you are going. Smelt copper and forge a proper one. I do not want to make another badge.
forged_blade.done = This one will not break. If it does, come back and curse me for it.
board_work.text = Before you see to great matters, see to a small one for us. Look at a Bounty Board, take a contract and finish it. People need to know whose side you are on.
board_work.done = The whole village speaks of you. It is long since anyone came down from there and did us any good.
keeper_words.text = You are about to hunt a boss. That is what people call it; the old books use another word. Come to the shrine before you draw your sword.
keeper_words.done = The books call them Land-Wardens. Each one guards a land. Ask yourself this: against what?
report_elder.text = The watch says that the city has dropped another fathom. Come to me at once. I will tell you what you must bring back.
report_elder.done = Inside each warden burns an Ember. The Heart Fire needs it, and the city needs the Heart Fire. Do not listen to what they say below; they have suffered for too long.
first_boss.text = Our old people say not to touch it, and the city says you must. I only keep watch. Prepare well, then look at it yourself and decide.
first_boss.done = It is down. There is a small flame beneath it, and it lies curled around that flame as if to shield it.
first_boss.hint = Bosses lair in their own lands and the deep caves. Bring potions and enhanced gear.

mastery_gem.text.first_ember_1 = I hear the Elder is pleased. Down here the well froze this morning. Well, to work: good gear holds more than an edge, so set a gem in it.
mastery_gem.text.first_ember_2 = The well did not freeze this morning. I will not ask why. Come here, I will show you how to set a gem, free of charge.

choice.first_ember.ask = The Ember lies in your hand, warm, and does not burn. Where will you take it?
choice.first_ember.1 = Give it to the Elder
choice.first_ember.1.leads = Skyhaven stops sinking for a while. This village will grow colder.
choice.first_ember.2 = Leave it with the village
choice.first_ember.2.leads = The village gets through the winter. The Elder will know.

[scene]
awakening.1.speaker = elder
awakening.1.text = Do not sit up yet. You lay at the foot of the tower with your clothes scorched, and not a burn on you.
awakening.2.speaker = elder
awakening.2.text = What is your name, and where are you from? No matter if you cannot say. Many in Skyhaven would rather not remember.
awakening.3.speaker = elder
awakening.3.text = I have little time, and so has this city. Rest, and then do something for me.
warmth.1.speaker = innkeeper
warmth.1.text = My grandmother said that the ground was once warm under bare feet. Warm from below, like standing on the back of a sleeping beast.
warmth.2.speaker = innkeeper
warmth.2.text = Then one night a whole city tore loose from the earth and flew. By morning the ground was cold.
warmth.3.speaker = innkeeper
warmth.3.text = Just chance, I am sure. Sleep well, traveller.
winters.1.speaker = master_blacksmith
winters.1.text = I cut every winter into the post of my furnace. The first year, one short notch. This year I ran out of post.
winters.2.speaker = master_blacksmith
winters.2.text = The first notch is the year the city rose. I say nothing more than that. I only count.
sinking.1.speaker = elder
sinking.1.text = You have seen the fields, the forest and the rivers. Now let me be honest about one thing: Skyhaven is sinking.
sinking.2.speaker = elder
sinking.2.text = Under the tower burns the Heart Fire. It holds the whole city up. Every winter it is a little smaller.
sinking.3.speaker = elder
sinking.3.text = When it dies, the city falls on the very people you have just helped. I need you, because fire does not burn you.
badges.1.speaker = shrine_keeper
badges.1.text = The night the city rose is called the Night of the Cut Ropes. The dock was full of people and the ropes were giving way. Someone had to give the order.
badges.2.speaker = shrine_keeper
badges.2.text = Forty soldiers stayed to hold the dock, so that others could board. They were promised that the city would return for them.
badges.3.speaker = shrine_keeper
badges.3.text = They are waiting still. You did right to bring that badge to the blacksmith: one of the forty was his son.
first_ember.1.speaker = village_guard
first_ember.1.text = I saw it all from over there. It never chased you. It only stepped back, and back again, towards that little flame.
first_ember.2.speaker = village_guard
first_ember.2.text = Now the cold wind is coming in, do you feel it? Before it fell, there was no wind here.
```

## Definition of done

- [ ] Every line above is in the two files, or its change is listed in the PR.
- [ ] The tests of tasks 3 and 4 pass, and fail when a line, a page or a variant is taken out.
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

- Chapters 6 to 10, except the two forms of `mastery_gem.text`.
- The looks of the window, and the lines people say outside it.
