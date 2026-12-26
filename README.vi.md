# Carbon

> **Game nhập vai trực tuyến 2.5D thế giới mở** — bản đồ sinh ngẫu nhiên theo seed, chiến đấu thời gian thực, cơ chế sinh tồn, xây dựng tự do và phát triển nhân vật không giới hạn.

<p align="center">
  <a href="README.md">English</a> · <b>Tiếng Việt</b> · <a href="docs/README.md">Tài liệu</a> · <a href="ARCHITECTURE.md">Kiến trúc</a> · <a href="CONTRIBUTING.md">Đóng góp</a> · <a href="LICENSE">Giấy phép Apache-2.0</a>
</p>

<div align="center">

![Làng ven sông trong Carbon](docs/screenshots/readme/world-vi.png)

</div>

Carbon là tựa game nhập vai trực tuyến xây dựng trên .NET 10, nơi mọi thế giới đều được sinh tất định từ một mã seed. Bạn khởi đầu với hai bàn tay trắng — không class cố định, không giới hạn cấp độ, không khóa cấp trang bị — và tự mở lối đi riêng qua khám phá, chiến đấu, chế tạo, xây nhà và giao thương.

**Khám phá:** [Thế giới](#-thế-giới-mở-sinh-ngẫu-nhiên) · [Chiến đấu & Boss](#-chiến-đấu-quái-vật-và-đấu-trường) · [Tiến trình](#-tiến-trình-tự-do-và-đồng-hành) · [Trang bị & Đời sống](#-trang-bị-chế-tạo-và-đời-sống) · [Chơi mạng](#-chơi-mạng-xã-hội-và-modding)

---

## 🌍 Thế giới mở sinh ngẫu nhiên

Mọi thế giới đều dùng chung bộ sinh địa hình theo seed trên cả server lẫn client với **16 quần xã sinh vật** — từ Đồng Bằng Xanh, Rừng Hoa Anh Đào, Cao Nguyên Đỏ đến Lãnh Nguyên Băng Giá, Tro Tàn Núi Lửa và Đại Dương Sâu.

- **Địa hình & Hang ngầm:** Núi non, thung lũng xói mòn, sông ngòi bắc cầu, đường đèo và hệ thống hang động nhiều tầng buồng tối tăm với hầm mộ Boss cùng bẫy ngầm.
- **Làng mạc & Thánh địa Skyhaven:** Các [làng mạc](docs/world/villages-and-traders.md) theo từng vùng với nội thất thật, biển tên làng và thương nhân chống đầu cơ, cùng trung tâm nổi Skyhaven và [khinh khí cầu](docs/world/travel-and-shrines.md).
- **Ngày/Đêm & Thời tiết:** Chu kỳ ngày/đêm 10 phút với ánh sáng đèn lồng ấm áp về đêm, cùng mưa đọng vũng, tuyết, sét và cơ chế [thời tiết](docs/world/weather.md).
- **Đại dương, Thú cưỡi & Bản đồ:** Lội, bơi và lặn biển sâu, [chèo thuyền buồm](docs/world/boats.md), [thú cưỡi](docs/world/mounts.md), trụ dịch chuyển và Bản đồ Thế giới `[M]`.

<div align="center">

![Quầy hàng làng rực sáng đèn lồng về đêm](docs/screenshots/readme/night-vi.png)

</div>

---

## 💥 Chiến đấu, Quái vật và Đấu trường

Mọi cú chém, phát bắn và phép thuật đều do **server xử lý** theo vòng lặp 3 pha từ vung đòn, ra đòn đến hồi chiêu với chuỗi combo, phép diện rộng AoE, choáng khi cạn thể lực, khựng đòn và hiệu ứng trạng thái.

- **45 loài sinh vật:** Hệ sinh thái [quái vật](docs/gameplay/monsters.md) trên cạn, hang ngầm và đại dương với [AI bầy đàn](docs/gameplay/monster-ai.md), thả diều, hung hăng hơn vào ban đêm và biến thể Tinh anh.
- **World Boss, Tháp & Rift:** Chín boss hang ổ vùng đất và vực sâu, [World Boss](docs/gameplay/world-boss.md) toàn server mỗi 2 giờ, [Tháp Thử Thách](docs/gameplay/challenge-tower.md) 30 tầng solo và [Rift Tổ Đội](docs/gameplay/rifts.md) tính giờ với quy tắc ngẫu nhiên.

<div align="center">

![Chạm trán World Boss Khổng Lồ Băng Giá](docs/screenshots/readme/combat-vi.png)

</div>

---

## 🧙 Tiến trình tự do và Đồng hành

- **Sức Mạnh & Tiềm Năng không giới hạn:** Không class cố định, không trần cấp độ, không khóa cấp mặc đồ. Đột phá qua [12 Cảnh Giới Sức Mạnh](docs/gameplay/progression.md), cộng `TN` trực tiếp vào 9 thuộc tính và tẩy điểm hoàn trả `100%` bất cứ lúc nào bằng *Tẩy Tủy Đan*.
- **Luyện Kỹ Năng 7 Cấp theo thời gian:** Luyện 15 kỹ năng chủ động và bị động theo thời gian thực — kể cả khi ngoại tuyến — tại Đại Sư Kỹ Năng, hoặc lĩnh ngộ tức thì bằng Bí Kíp.
- **Nhiệm vụ, Đồ giám & Thú cưng:** Chuỗi [55 nhiệm vụ cốt truyện](docs/gameplay/quests.md) `[L]`, Bảng Truy Nã 8 bậc hàng ngày, mở khóa bảng rơi đồ cùng [40 thành tựu và 15 danh hiệu](docs/gameplay/achievements.md) trong Đồ giám `[J]`, và thuần hóa [thú cưng](docs/gameplay/pets.md) chiến đấu bên cạnh.

<div align="center">

![Bảng Nhân vật và Xem trước Cộng Tiềm Năng](docs/screenshots/readme/character-vi.png)

</div>

---

## 🎒 Trang bị, Chế tạo và Đời sống

- **6 Bậc trang bị & Lò rèn:** Sưu tầm đồ Gỗ → Huyền thoại trong túi 42 ô và rương 27/54 ô; [cường hóa lên `+10`](docs/gameplay/enhancement.md), [phù phép rune](docs/gameplay/enchanting.md), [khảm ngọc](docs/gameplay/gem-sockets.md) và bảo trì độ bền.
- **Xây dựng & Phòng thủ căn cứ:** Đặt bản vẽ và [dựng nhà](docs/world/building.md), lò nung, lò rèn, bếp nấu, bàn giả kim, giường ngủ ở bất cứ đâu ngoài làng — rồi thổi tù và [phòng thủ căn cứ](docs/world/base-defence.md) qua 5 đợt quái công thành.
- **Sinh tồn, Nông trại, Câu cá & Kinh tế:** Quản lý [đói, nghỉ ngơi, tâm trạng](docs/world/survival-needs.md); [trồng 6 loại cây](docs/world/farming.md), [câu cá](docs/world/fishing.md), săn bản đồ kho báu và giao thương trong nền kinh tế [Vàng & Kim cương](docs/gameplay/economy.md) chống lạm phát.

<div align="center">

![Lò Rèn với 3 tab Cường hóa, Phù phép và Khảm ngọc](docs/screenshots/readme/forge-vi.png)

</div>

---

## 🌐 Chơi mạng, Xã hội và Modding

- **Tổ đội, Bang hội & PvP:** [Tổ đội](docs/social/party.md) 5 người chia sẻ thưởng, [Bang hội](docs/social/social.md) 50 thành viên với chức vụ và kho bang, [Bang Chiến](docs/social/guild-war.md) định kỳ và [Tỷ thí 1v1](docs/social/duels.md) không mất đồ.
- **Giao thương, Chat & Lễ hội:** [Giao dịch trực tiếp](docs/social/trade.md) 2 chiều, [Nhà Đấu Giá](docs/social/auction-house.md), [Hòm thư](docs/social/mail.md) gửi đồ và vàng, chat đa kênh song ngữ và [Sự kiện Lễ hội](docs/social/seasons.md) theo âm lịch.
- **Hỗ trợ Mod cộng đồng:** Gói [mod cộng đồng](docs/modding/README.vi.md) gồm cấu hình, vector art, âm thanh và bản dịch an toàn với Native AOT, tự đồng bộ từ server xuống client.

<div align="center">

![Giao diện Cộng đồng và Quản lý Bang hội](docs/screenshots/social/guild-vi.png)

</div>

---

Xem thêm [danh mục tài liệu](docs/README.md), [kiến trúc hệ thống](ARCHITECTURE.md) và [hướng dẫn đóng góp](CONTRIBUTING.md). Phát hành theo giấy phép [Apache-2.0](LICENSE).
