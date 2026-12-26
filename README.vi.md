# Carbon

> **Game nhập vai trực tuyến nhiều người chơi (MMORPG) 2.5D thế giới mở** — bản đồ sinh ngẫu nhiên theo seed, chiến đấu thời gian thực, cơ chế sinh tồn, kinh tế làng mạc và phát triển nhân vật chuyên sâu.

<p align="center">
  <a href="README.md">English</a> · <b>Tiếng Việt</b> · <a href="CONTRIBUTING.md">Đóng góp (Contributing)</a> · <a href="LICENSE">Giấy phép (Apache-2.0)</a>
</p>

<div align="center">

![Monsters Showcase](docs/screenshots/monsters_showcase.png)

</div>

---

## Giới thiệu

Carbon là tựa game nhập vai thế giới mở nhiều người chơi, nơi mọi thế giới đều được sinh ngẫu nhiên từ một mã seed. Các quần xã sinh vật trải dài từ đồng bằng xanh tươi, rừng cổ thụ đến lãnh nguyên băng giá và vùng tro tàn núi lửa. Bạn bắt đầu với hai bàn tay trắng — không class cố định, không trang bị — và tự tạo con đường riêng thông qua khám phá, chiến đấu, chế tạo và giao thương. Thế giới vẫn tiếp tục vận hành ngay cả khi bạn ngoại tuyến.

**Khám phá:** [Thế giới](#-thế-giới-sống-động-sinh-ngẫu-nhiên) · [Chiến đấu](#%EF%B8%8F-chiến-đấu) · [Quái vật](#-quái-vật) · [Nhân vật](#-nhân-vật--tiến-trình) · [Vật phẩm](#-vật-phẩm--trang-bị) · [Sinh tồn](#-nhu-cầu-sinh-tồn) · [Làng mạc](#-làng-mạc--thương-nhân) · [Xây dựng](#-xây-dựng-tự-do) · [Kinh tế](#-kinh-tế) · [Ngày/Đêm](#-chu-kỳ-ngày--đêm) · [Bơi lội](#-nước--bơi-lội) · [Chơi mạng](#-chơi-mạng-multiplayer) · [Chơi thử](#-chơi-thử-trên-máy)

---

## 🌍 Thế giới sống động, sinh ngẫu nhiên

Mỗi thế giới Carbon đều dùng seed cố định. Núi non, sông ngòi, quần xã, làng mạc, tàn tích và hầm mỏ được đặt bởi cùng một bộ sinh địa hình trên mọi máy, nên cùng một seed sẽ luôn cho ra cùng một bản đồ.

**Quần xã sinh vật (Biomes):** Đồng Bằng Xanh · Rừng Cổ Thụ · Rừng Hoa Anh Đào · Rừng Nhiệt Đới · Đầm Lầy Sương Mù · Thảo Nguyên · Sa Mạc Cồn Cát · Cao Nguyên Đỏ · Bãi Cát Biển · Bờ Đá Ven Biển · Lãnh Nguyên Băng Giá · Đỉnh Núi Anpơ · Tro Tàn Núi Lửa · Vùng Nước Nông · Đại Dương Sâu · Hang Động Ngầm

**Đặc điểm thế giới:**
- Địa hình gồ ghề với núi, sống núi, thung lũng xói mòn và vùng đồng bằng ven biển
- Sông ngòi chảy tự nhiên từ vùng cao xuống biển
- Đường bộ bắc cầu qua sông và uốn lượn qua các đèo núi
- Làng mạc, thánh địa Skyhaven, tàn tích cổ, trại cướp, tháp canh và đấu trường boss
- Cửa hang tự nhiên dẫn xuống hệ thống hang động ngầm nhiều tầng buồng tối tăm với hầm mộ Boss, rương cổ vật và bẫy ngầm
- Trụ dịch chuyển (Waystone), cuộn hồi thành, đuốc cầm tay/treo tường chiếu sáng động và Sách Đồ Giám `[J]` (Codex)
- Các mạch quặng tự hồi phục theo thời gian
- Vách đá, dốc thoải và các tầng độ cao chuyển tiếp mượt mà

---

## ⚔️ Chiến đấu

Mọi đòn đánh, cú chém và phép thuật đều được server xử lý công bằng — cả hai người chơi đều thấy cùng một kết quả.

<div align="center">

![Hero Attack Filmstrips](docs/screenshots/hero_attacks.png)

![Hero Impact and Hit-Stop](docs/screenshots/hero_impact.png)

</div>

**Vũ khí:** tay không, rìu, kiếm (cường hóa từ +0 đến +10), cuốc chim, cung, trượng phép  
**Cơ chế:**
- Vòng lặp tấn công 3 pha: **Vung đòn (Windup) → Ra đòn (Active) → Hồi chiêu (Recovery)**
- Cận chiến theo vùng hình nón, đạn tầm xa, phép thuật diện rộng (AoE)
- Hiệu ứng khựng đòn (hit-stop), vệt chém VFX, hạt va chạm
- Chuỗi combo — kiếm chuyển đổi nhịp nhàng giữa chém thuận tay, trái tay và đâm thẳng
- **Thể lực (Stamina)** tiêu hao khi tấn công và chạy nhanh; cạn kiệt thể lực sẽ bị choáng (stagger)
- Chí mạng (Crit) tăng theo Tinh Thông Chí Mạng; tốc độ đánh, di chuyển và né tránh tăng theo Nhanh Nhẹn (Agility)
- Hiệu ứng trạng thái: Trúng độc, Làm chậm, Choáng, Bỏng, Bỏng lạnh, Chảy máu, Mù, Suy yếu, Đuối nước, cùng thuốc giả kim & món ăn cường hóa (Nhìn Đêm, Hộ Thể Hầm Ngục, Bữa Ăn Thịnh Soạn)

---

## 👾 Quái vật

<div align="center">

![Monsters Day/Night/Elite](docs/screenshots/monsters_day_night_elite.png)

![Region and Biome Monsters](docs/screenshots/monsters_showcase_round4.png)

</div>

Quái vật có hoạt ảnh đầy đủ, mỗi loài có kiểu tấn công, môi trường sống riêng và **biến thể tinh anh (Elite)** đóng vai trò mini-boss. Vào ban đêm, tất cả quái vật đều phát sáng mắt, có hào quang, tầm phát hiện rộng hơn và hung hăng hơn.

| Quái vật | Kiểu tấn công | Tinh anh / Bầy đàn |
| :--- | :--- | :--- |
| Wild Slime | Cận chiến, Nhảy vồ, Phép độc | Slime King (Tinh anh) |
| Frost Wolf | Nhảy vồ | Orc Warlord (Tinh anh) |
| Skeleton Archer | Bắn cung tầm xa | — |
| Rock Golem | Đập mạnh hình nón | — |
| Ash Wraith | Phép phun trào | — |
| Orc Shaman | Phép nguyền hình nón, đạn phép | — |
| Crimson Demon | Nhảy đập | — |
| Death Knight | Vòng băng hồi máu, chém lan | Đồng minh bầy Slime |
| **Đặc trưng quần xã** | **Thornback Boar, Moss Warden, Bog Lurker, Dune Scorpion, Shade Panther, Bloom Moth, Cinder Salamander, Storm Harpy** | Kỹ năng & nguyên liệu riêng từng vùng |
| **Quái vùng & bầy đàn** | **Tide Reaver, Sand Crawler, Stalker Hound, Gnoll Raider & Trapper, Dust Djinn, Sand Wyrm, Tundra Yeti, Reef Siren** | Săn theo bầy, thả diều & phục kích |

<div align="center">

![Monster Attack Phase Timelines](docs/screenshots/monsters_attack_phases.png)

</div>

Quái vật săn mồi theo bầy, gọi đồng minh gần đó, quay về lãnh thổ nếu bạn bỏ chạy và bỏ chạy khi gần chết. Cấp độ và sức mạnh của quái tăng dần khi bạn đi càng xa khu vực xuất phát.

### Thế giới dưới nước

<div align="center">

![Water Creatures](docs/screenshots/water_creatures.png)

</div>

Lội xuống đại dương sẽ mở ra một hệ sinh thái nhiều tầng: Cua Bờ Biển (Shore Crab) ở bãi cát, Slime Cá Piranha ở vùng nước nông, Sứa Trôi (Drift Jelly) ở tầng nước trung, Lươn Vực Thẳm (Abyss Eel) ở vùng nước sâu, và **Abyss Leviathan** — boss có 3 đòn tấn công cảnh báo trước canh giữ hang ổ dưới đáy vực sâu.

Trên đất liền, tám boss thế giới trấn giữ hang ổ khắp các vùng đất: **Crimson Overlord** (Tro tàn núi lửa & Cao nguyên đỏ), **Glacial Titan** (Lãnh nguyên băng & Đỉnh Anpơ), **Elder Rootwarden** (Rừng cổ thụ), **Mire Matriarch** (Đầm lầy & Rừng nhiệt đới), **Tempest Roc** (Đỉnh Anpơ), cùng bộ ba boss nhiều pha **Sun Scarab Pharaoh** (Sa mạc), **Tidecaller Hydra** (Bờ biển & Đồng bằng), và **Gnoll Warchief** (Thảo nguyên). Mỗi boss đều có bộ chiêu thức báo trước, hào quang cuồng nộ khi dưới 45% HP và phần thưởng rèn độc quyền ([docs/monsters.md](docs/monsters.md) §2.1).

<div align="center">

![World Bosses](docs/screenshots/bosses_showcase.png)

![Phased Bosses](docs/screenshots/bosses_showcase_2.png)

![Land Lair Bosses](docs/screenshots/bosses_showcase_3.png)

![Boss Attack Patterns](docs/screenshots/boss_attack_phases.png)

</div>

---

## 🧙 Nhân vật & Tiến trình

Bạn khởi đầu không có class, không bị giới hạn cấp độ cố định và không bị khóa cấp mặc trang bị. Mỗi đòn đánh gây sát thương và mỗi lần hạ gục quái đều tích lũy trực tiếp **Sức Mạnh (`SM`)** và **Tiềm Năng (`TN`)** không giới hạn:

- **12 Cảnh Giới Sức Mạnh (Dark Fantasy Power Realms):** Đột phá từ *Kẻ Lưu Đày* (`0 SM`) qua *Hành Giả Vực Thẳm*, *Ma Quân Hoàng Hôn* cho tới *Cổ Thần Vực Thẳm* (`200 tỷ+ SM`), mở khóa giới hạn bậc thuộc tính và danh hiệu cảnh giới trên đỉnh đầu.
- **9 Thuộc tính trực tiếp:** Dùng Tiềm Năng (`TN`) nâng thẳng vào chỉ số bạn muốn — gồm 6 thuộc tính cốt lõi không giới hạn và 3 thuộc tính đặc biệt (tối đa `20` bậc):

| Thuộc tính | Nhóm | Hiệu quả mỗi bậc |
| :--- | :--- | :--- |
| **Sinh Lực / Nội Lực Tối Đa** | Cốt lõi | `+24` HP tối đa / `+20` MP tối đa |
| **Tấn Công / Sức Mạnh Phép** | Cốt lõi | `+3%` sát thương vật lý / `+3%` sức mạnh phép |
| **Phòng Thủ / Kháng Phép** | Cốt lõi | `+2.0` giáp vật lý / `+2.0` kháng phép |
| **Thể Lực Tối Đa** | Đặc biệt (tối đa 20) | `+10` thể lực tối đa |
| **Chí Mạng** | Đặc biệt (tối đa 20) | `+1%` tỉ lệ chí mạng, `+3%` sát thương chí mạng |
| **Nhanh Nhẹn** | Đặc biệt (tối đa 20) | `+1%` tốc đánh, `+0.75%` tốc chạy, `+2.0` né tránh |

- **Tẩy Tủy Đan hoàn trả 100% Tiềm Năng (`TN`):** Luyện chế tại Bàn Giả Kim, săn từ Hầm Ngục Boss & Trùm Thế Giới hoặc đổi tại Tiệm Bí Kíp Kim Cương để tẩy sạch 9 thuộc tính và nhận lại `100%` `TN` ngay trên thanh nhanh hoặc qua hộp thoại xác nhận trong bảng Nhân vật `[C]` (giữ nguyên `SM` và kỹ năng đã học).
- **Luyện Kỹ Năng 7 Cấp theo thời gian & Tiệm Bí Kíp Kim Cương:** Luyện toàn bộ 15 kỹ năng chủ động và bị động từ `Cấp 1` đến `Cấp 7` theo thời gian thực (kể cả khi ngoại tuyến) tại **NPC Đại Sư Kỹ Năng**, hoặc lĩnh ngộ tức thì bằng cách dùng Bí Kíp xếp chồng từ Tiệm Sách Kim Cương.
- **Bảng Truy Nã 8 Bậc & Sách Đồ Giám `[J]`:** Nhận nhiệm vụ săn thưởng lặp lại hàng ngày tại làng/Skyhaven và tra cứu tiến độ 45 loài quái (3 bậc tri thức mở khóa bảng rơi đồ), 16 quần xã cùng kho bách khoa vật phẩm qua phím `[J]`.

### Hồ sơ & Ngoại hình nhân vật

<div align="center">

![Hero Body Types](docs/screenshots/hero_bodies.png)

</div>

Tùy chỉnh tên anh hùng, chủng tộc, dáng người, kiểu tóc, màu tóc, màu mắt và màu da ngay tại màn hình chính — sau đó vào thẳng thế giới Chơi Đơn (Sinh Tồn hoặc Sáng Tạo) hay máy chủ Chơi Mạng mà không cần qua màn hình chọn nhân vật rườm rà. Giáp mặc trên người hiển thị trực tiếp lên nhân vật trong thế giới.

---

## 🎒 Vật phẩm & Trang bị

<div align="center">

![Item Catalog](docs/screenshots/items_showcase.png)
![Item Catalog, page 2](docs/screenshots/items_showcase_2.png)
![Item Catalog, page 3](docs/screenshots/items_showcase_3.png)
![Item Catalog, page 4](docs/screenshots/items_showcase_4.png)
![Item Catalog, page 5](docs/screenshots/items_showcase_5.png)
![Item Catalog, page 6](docs/screenshots/items_showcase_6.png)
![Item Catalog, page 7](docs/screenshots/items_showcase_7.png)

</div>

Túi đồ 42 ô (thanh phím tắt + balo + 4 ô giáp + 2 ô phụ kiện) kết hợp cùng rương gỗ đơn 27 ô / rương đôi 54 ô chứa mọi thứ từ tài nguyên thô đến trang bị huyền thoại mà không khóa cấp người chơi. Vật phẩm rơi từ quái ra mặt đất và tự động nhặt khi bạn đi lại gần.

**Bậc trang bị:** Gỗ → Đá → Đồng → Sắt → Pha lê → Huyền thoại  
**Cường hóa & Khảm Rune:** Mọi vũ khí và giáp đều có thể nâng cấp lên **+10** tại lò rèn (chi phí và rủi ro tăng dần — thất bại ở cấp cao có thể làm giảm cấp hoặc phá hủy vật phẩm) và khảm thêm **rune** để mở khóa hiệu ứng chiến đấu đặc biệt. Vũ khí cường hóa cao sẽ phát sáng hào quang nguyên tố trực tiếp trên tay nhân vật.  
**Độ bền:** Trang bị hao mòn khi chiến đấu. Vật phẩm sẽ hỏng vĩnh viễn khi độ bền về 0; thợ rèn hoặc trạm sửa chữa có thể phục hồi bằng nguyên liệu.

<div align="center">

![Blacksmith Forge Enchanting](docs/screenshots/enchanting_panel.png)

![Enhanced Weapon Glows and Armor Sets](docs/screenshots/forge_enchant_held.png)

![Hotbar and Gear Durability](docs/screenshots/hotbar_durability.png)

</div>

---

## 🌾 Nhu cầu sinh tồn

Carbon không chỉ là game chặt chém thuần túy. Nhân vật có 3 chỉ số sinh tồn vận hành theo thời gian thực:

| Nhu cầu | Tiêu hao | Hiệu ứng khi cạn kiệt |
| :--- | :--- | :--- |
| **Đói (Hunger)** | 1 đơn vị/phút khi nghỉ, lên tới ×2.5 khi bơi | Đói lả: mất máu theo thời gian, chết sau 10 phút |
| **Nghỉ ngơi (Rest)** | Giảm khi hoạt động, hồi lại khi ngồi hoặc ngủ | Mệt mỏi: giảm giới hạn và tốc độ hồi thể lực |
| **Tâm trạng (Mood)** | Ảnh hưởng bởi cơn đói, giấc ngủ và hiệu ứng | Tâm trạng thấp làm giảm mọi tốc độ hồi phục |

Ăn thức ăn (thịt nướng, bánh mì, bánh phép, thịt quay...) giúp hồi độ đói và nhận hiệu ứng **No Đủ (Well Fed)** tăng tạm thời chỉ số.

---

## 🏘️ Làng mạc & Thương nhân

Các ngôi làng được sinh ngẫu nhiên rải rác khắp thế giới, xây dựng từ công trình thật — tường, cửa, sàn, mái và nội thất đầy đủ. Mỗi vùng (Ôn đới, Sa mạc, Tuyết, Đầm lầy) dùng bảng vật liệu riêng. Bên trong làng có:

- **Quầy tạp hóa (Market Stall)** — bán hàng hóa tổng hợp với danh sách xoay vòng
- **Lò rèn (Smithy)** — mua bán vũ khí, giáp, công cụ; hỗ trợ sửa chữa trang bị
- **Cửa hàng (Store)** — nguyên liệu chế tạo và vật phẩm tiêu hao
- **Nhà dân (Houses)** — có nội thất, giường ngủ và bàn chế tạo

Hàng hóa của thương nhân được bổ sung theo lịch riêng. Giá cả tuân theo **kinh tế chống đầu cơ (no-arbitrage)**: mua ở thương nhân này rồi bán lại cho thương nhân khác luôn bị lỗ vàng. Công trình trong làng thuộc quyền sở hữu của phe phái và người chơi không thể phá hủy.

---

## 🔨 Xây dựng tự do

Đặt, xây dựng và tháo dỡ công trình của riêng bạn ở bất cứ đâu ngoài thế giới mở (bên ngoài lãnh thổ làng).

```
Bản vẽ (Blueprint) → Nộp nguyên liệu → Khung sườn (Frame) → Thi công → Hoàn thành
```

**Công trình có sẵn:** Tường gỗ/sa thạch/đá, cửa, sàn, cột, lò rèn, lò nung, bàn chế tạo, bếp nấu, bàn giả kim, giường và nhiều hơn nữa.

<div align="center">

![Giao diện Lò Nung](docs/screenshots/furnace_window_vi.png)

</div>

Công trình tồn tại bền vững trong thế giới và mọi người chơi ở gần đều nhìn thấy. Chỉ chủ sở hữu (hoặc người được cấp quyền) mới có thể tháo dỡ. Tháo dỡ hoàn trả 75% nguyên liệu; công trình bị phá hủy trong chiến đấu rơi ra 25%.

**Tái sinh cây cối:** Cây bị chặt để lại gốc cây và phát triển lại theo chu kỳ gốc → cây non → cây trưởng thành theo thời gian. Có thể trồng mầm cây để tạo khu rừng riêng.

---

## 💰 Kinh tế

Hai loại tiền tệ: **Vàng (Gold)** (tiền mềm, từ quái rơi và bán đồ cho NPC) và **Kim cương (Diamonds)** (tiền cứng, từ hạ gục Tinh anh, Boss và mạch quặng vùng sâu).

Phần thưởng vàng tăng theo cấp độ nhưng không tăng tuyến tính, giúp nội dung cấp cao vẫn có giá trị mà không làm vàng ở cấp thấp bị mất giá. Bốn cơ chế rút tiền tự nhiên — chênh lệch giá NPC, phí sửa đồ, phí trạm chế tạo và vật phẩm tiêu hao — giữ cho nền kinh tế không bị lạm phát theo thời gian.

Chế tạo tại trạm giúp bạn biến nguyên liệu thô thành trang bị, thức ăn và bộ công trình. Chi phí chế tạo luôn cao hơn giá bán lại cho NPC (có chủ đích), nên giá trị nằm ở những món đồ mạnh không bán ngoài tiệm.

---

## 🌙 Chu kỳ Ngày / Đêm

Đồng hồ thế giới chạy theo thời gian thực. Một ngày đầy đủ kéo dài 10 phút. Vào ban đêm:
- Ánh sáng môi trường chuyển sang xanh thẫm; đèn lồng, lửa trại và lò nung tỏa vùng sáng ấm áp
- Quái vật phát sáng mắt, có hào quang, tăng +25% tầm phát hiện và hung hăng hơn
- Một số loài sinh vật chỉ xuất hiện vào ban đêm
- Bầu trời đầy sao và có chu kỳ trăng

Thời tiết mưa cũng phủ lên thế giới, thay đổi không khí và làm tiêu hao thể lực nhanh hơn.

<div align="center">

![Lit Furnace at Night](docs/screenshots/furnace_lit_night.png)

</div>

---

## 🌊 Nước & Bơi lội

Đi xuống đại dương sẽ chuyển qua 3 tầng độ sâu:

| Tầng | Hành vi |
| :--- | :--- |
| **Lội nước (Wading)** | Di chuyển bình thường, chậm hơn một chút |
| **Bơi (Swimming)** | Hoạt ảnh bơi, tiêu hao độ đói gấp 2.5 lần |
| **Lặn (Diving)** | Tầm nhìn dưới nước, tích tụ hiệu ứng **Đuối nước (Drowning)** |

Vùng nước sâu qua thềm lục địa dẫn xuống vực thẳm — tối đen như mực, nơi chỉ có Abyss Leviathan ẩn náu.

---

## 🌐 Chơi mạng (Multiplayer)

Carbon là thế giới trực tuyến bền vững. Mọi người chơi cùng chia sẻ một bản đồ và có thể nhìn thấy, chiến đấu cùng nhau, trò chuyện, lập bang hội hoặc giao dịch theo thời gian thực.

- **Giao dịch trực tiếp:** Trao đổi trang bị, nguyên liệu và vàng an toàn qua cửa sổ giao dịch 2 chiều có khóa và xác nhận
- **Bạn bè & Bang hội:** Kết bạn, lập bang hội (tối đa 50 thành viên) với phân cấp chức vụ, nhắn tin riêng và kênh chat bang
- **Kênh chat đa dạng:** Thế giới, Gần, Mật (PM), Bang và Hệ thống — hỗ trợ đầy đủ Tiếng Anh & Tiếng Việt
- **Thế giới mượt mà & bền vững:** Cập nhật độ trễ thấp, tải theo vùng lân cận (Spatial AoI) và tự động quay lại đúng vị trí cũ khi kết nối lại

<div align="center">

![Guild and Friends HUD](docs/screenshots/social_guild.png)

![Player-to-Player Trade Window](docs/screenshots/player_trade_window.png)

![Giao diện và kênh chat Tiếng Việt](docs/screenshots/chat_panel_vi.png)

</div>

---

## 🤝 Đóng góp & Giấy phép

Bạn muốn cùng xây dựng Carbon (code, pixel art, âm thanh, bản dịch, thiết kế game hay chơi thử tìm lỗi)? Hãy xem [Hướng dẫn đóng góp (CONTRIBUTING.md)](CONTRIBUTING.md) để bắt đầu.

Dự án được phát hành theo giấy phép [Apache License, Version 2.0](LICENSE).
