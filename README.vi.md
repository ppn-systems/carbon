# Carbon

> **Game nhập vai trực tuyến (MMORPG) 2.5D thế giới mở** — bản đồ sinh ngẫu nhiên theo seed, chiến đấu thời gian thực, cơ chế sinh tồn, xây dựng tự do và phát triển nhân vật không giới hạn.

<p align="center">
  <a href="README.md">English</a> · <b>Tiếng Việt</b> · <a href="docs/README.md">Tài liệu</a> · <a href="ARCHITECTURE.md">Kiến trúc</a> · <a href="CONTRIBUTING.md">Đóng góp</a> · <a href="LICENSE">Giấy phép (Apache-2.0)</a>
</p>

<div align="center">

![Làng ven sông trong Carbon](docs/screenshots/readme_world_vi.png)

</div>

Carbon là tựa game nhập vai trực tuyến xây dựng trên .NET 10 (server Native AOT + client Silk.NET OpenGL), nơi mọi thế giới đều được sinh tất định từ một mã seed. Bạn khởi đầu với hai bàn tay trắng — không class cố định, không giới hạn cấp độ, không khóa cấp trang bị — và tự mở lối đi riêng qua khám phá, chiến đấu, chế tạo, xây nhà và giao thương.

**Khám phá:** [Thế giới](#-thế-giới-mở-sinh-ngẫu-nhiên) · [Chiến đấu & Boss](#-chiến-đấu-quái-vật-và-đấu-trường) · [Tiến trình](#-tiến-trình-tự-do-và-đồng-hành) · [Trang bị & Đời sống](#-trang-bị-chế-tạo-và-đời-sống) · [Chơi mạng](#-chơi-mạng-xã-hội-và-modding) · [Chơi thử trên máy](#-chơi-thử-trên-máy)

---

## 🌍 Thế giới mở sinh ngẫu nhiên

Mọi thế giới đều dùng chung bộ sinh địa hình theo seed trên cả server lẫn client với **16 quần xã sinh vật** — từ Đồng Bằng Xanh, Rừng Hoa Anh Đào, Cao Nguyên Đỏ đến Lãnh Nguyên Băng Giá, Tro Tàn Núi Lửa và Đại Dương Sâu.

- **Địa hình & Hang ngầm:** Núi non, thung lũng xói mòn, sông ngòi bắc cầu, đường đèo và hệ thống hang động nhiều tầng buồng tối tăm với hầm mộ Boss cùng bẫy ngầm.
- **Làng mạc & Thánh địa Skyhaven:** Làng mạc theo từng vùng với nội thất thật, biển tên làng và thương nhân chống đầu cơ, cùng trung tâm nổi **Skyhaven** và khinh khí cầu ([làng mạc](docs/villages-and-traders.md), [di chuyển](docs/travel-and-shrines.md)).
- **Ngày/Đêm & Thời tiết:** Chu kỳ ngày/đêm 10 phút với ánh sáng đèn lồng ấm áp về đêm, cùng mưa đọng vũng, tuyết, sét và cơ chế trú ẩn ([thời tiết](docs/weather.md)).
- **Đại dương, Thú cưỡi & Bản đồ:** Lội, bơi và lặn biển sâu, **chèo thuyền buồm**, **thú cưỡi**, trụ dịch chuyển và **Bản đồ Thế giới `[M]`** ([thuyền](docs/boats.md), [thú cưỡi](docs/mounts.md)).

<div align="center">

![Quầy hàng làng rực sáng đèn lồng về đêm](docs/screenshots/readme_night_vi.png)

</div>

---

## 💥 Chiến đấu, Quái vật và Đấu trường

Mọi cú chém, phát bắn và phép thuật đều do **server xử lý** theo vòng lặp 3 pha (**Vung đòn → Ra đòn → Hồi chiêu**) với chuỗi combo, phép diện rộng AoE, choáng khi cạn thể lực, khựng đòn (hit-stop) và hiệu ứng trạng thái.

- **45 loài sinh vật:** Hệ sinh thái trên cạn, hang ngầm và đại dương với AI bầy đàn, thả diều, hung hăng hơn vào ban đêm và biến thể Tinh anh ([quái vật](docs/monsters.md), [AI quái vật](docs/monster-ai.md)).
- **World Boss, Tháp & Rift:** 9 boss hang ổ vùng đất và vực sâu, **World Boss** toàn server mỗi 2 giờ, **Tháp Thử Thách** 30 tầng solo và **Rift Tổ Đội** tính giờ với quy tắc ngẫu nhiên ([world boss](docs/world-boss.md), [tháp thử thách](docs/challenge-tower.md), [rift](docs/rifts.md)).

<div align="center">

![Tổng hợp Quái vật và Hoạt ảnh Tấn công](docs/screenshots/monsters_showcase.png)

![World Boss Hoạt ảnh và Cuồng nộ](docs/screenshots/bosses_showcase.png)

</div>

---

## 🧙 Tiến trình tự do và Đồng hành

- **Sức Mạnh (`SM`) & Tiềm Năng (`TN`) không giới hạn:** Không class cố định, không trần cấp độ, không khóa cấp mặc đồ. Đột phá qua **12 Cảnh Giới Sức Mạnh**, cộng `TN` trực tiếp vào **9 thuộc tính** và tẩy điểm hoàn trả `100%` bất cứ lúc nào bằng *Tẩy Tủy Đan* ([tiến trình](docs/progression.md)).
- **Luyện Kỹ Năng 7 Cấp theo thời gian:** Luyện 15 kỹ năng chủ động và bị động theo thời gian thực (kể cả khi ngoại tuyến) tại Đại Sư Kỹ Năng, hoặc lĩnh ngộ tức thì bằng Bí Kíp.
- **Nhiệm vụ, Đồ giám & Thú cưng:** Chuỗi **55 nhiệm vụ cốt truyện** `[L]`, Bảng Truy Nã 8 bậc hàng ngày, mở khóa bảng rơi đồ & **40 thành tựu / 15 danh hiệu** trong Đồ giám `[J]`, và thuần hóa **thú cưng** chiến đấu bên cạnh ([nhiệm vụ](docs/quests.md), [thành tựu](docs/achievements.md), [thú cưng](docs/pets.md)).

<div align="center">

![Bảng Nhân vật và Xem trước Cộng Tiềm Năng](docs/screenshots/readme_character_vi.png)

</div>

---

## 🎒 Trang bị, Chế tạo và Đời sống

<div align="center">

![Danh mục Vật phẩm Carbon](docs/screenshots/items_showcase.png)

</div>

- **6 Bậc trang bị & Lò rèn:** Sưu tầm đồ Gỗ → Huyền thoại trong túi 42 ô và rương 27/54 ô; cường hóa lên **`+10`**, phù phép **rune**, khảm **ngọc** và bảo trì độ bền ([cường hóa](docs/enhancement.md), [phù phép](docs/enchanting.md), [khảm ngọc](docs/gem-sockets.md)).
- **Xây dựng & Phòng thủ căn cứ:** Đặt bản vẽ và dựng nhà, lò nung, lò rèn, bếp nấu, bàn giả kim, giường ngủ ở bất cứ đâu ngoài làng — rồi thổi tù và chống **5 đợt quái công thành** ([xây dựng](docs/building.md), [phòng thủ căn cứ](docs/base-defence.md)).
- **Sinh tồn, Nông trại, Câu cá & Kinh tế:** Quản lý **Đói, Nghỉ ngơi, Tâm trạng**; trồng 6 loại cây, câu cá, săn **bản đồ kho báu** và giao thương trong nền kinh tế **Vàng & Kim cương** chống lạm phát ([sinh tồn](docs/survival-needs.md), [nông trại](docs/farming.md), [câu cá](docs/fishing.md), [kinh tế](docs/economy.md)).

<div align="center">

![Lò Rèn với 3 tab Cường hóa, Phù phép và Khảm ngọc](docs/screenshots/readme_forge_vi.png)

</div>

---

## 🌐 Chơi mạng, Xã hội và Modding

- **Tổ đội, Bang hội & PvP:** Tổ đội 5 người chia sẻ thưởng, Bang hội 50 thành viên với chức vụ & kho bang, **Bang Chiến** định kỳ và **Tỷ thí 1v1** không mất đồ ([tổ đội](docs/party.md), [cộng đồng](docs/social.md), [bang chiến](docs/guild-war.md), [tỷ thí](docs/duels.md)).
- **Giao thương, Chat & Lễ hội:** **Giao dịch trực tiếp** 2 chiều, **Nhà Đấu Giá**, **Hòm thư** gửi đồ/vàng, chat đa kênh song ngữ và **Sự kiện Lễ hội** theo âm lịch ([giao dịch](docs/trade.md), [đấu giá](docs/auction-house.md), [thư tín](docs/mail.md), [lễ hội](docs/seasons.md)).
- **Hỗ trợ Mod cộng đồng:** Gói mod cấu hình, vector art, âm thanh và bản dịch (`.cpack`) an toàn với Native AOT, tự đồng bộ từ server xuống client ([hướng dẫn mod](docs/modding/README.vi.md)).

<div align="center">

![Giao diện Cộng đồng và Quản lý Bang hội](docs/screenshots/readme_guild_vi.png)

</div>

---

## 🚀 Chơi thử trên máy

**Yêu cầu:** [.NET 10 SDK](https://dotnet.microsoft.com/download) và GPU hỗ trợ OpenGL 3.3 trở lên.

```bash
# Khởi chạy Desktop client (hỗ trợ sẵn Chơi Đơn offline lẫn kết nối máy chủ Chơi Mạng)
dotnet run --project desktop/Carbon.Desktop -c Release
```

Để tự mở máy chủ chơi mạng (mặc định dùng SQLite, hoặc PostgreSQL qua Docker Compose):

```bash
dotnet run --project server/Carbon.Host -c Release
# hoặc: docker compose -f deploy/docker-compose.yml up --build
```

Xem thêm [docs/server-operations.md](docs/server-operations.md), [ARCHITECTURE.md](ARCHITECTURE.md) và [CONTRIBUTING.md](CONTRIBUTING.md). Phát hành theo giấy phép [Apache-2.0](LICENSE).
