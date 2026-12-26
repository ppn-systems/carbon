# ADR-128: Máy chủ giữ nguyên địa hình của nó và thử lại lần lưu cuối

- **Date**: 2026-12-24
- **Status**: Accepted
- **Scope**: `server/`, `deploy/`, `.github/workflows/ci.yml`
- **Amended**: 2026-12-26, [ADR-175](ADR-175-what-a-server-keeps-and-how-it-ends.md) D1: D1 and D2 are one row for each stored world, from `worlds.json`.

## Context

Chunk delta, công trình và rương trong cơ sở dữ liệu chỉ khớp với địa hình sinh từ đúng seed, frequency và tile size lúc chúng được tạo, nhưng không giá trị nào được lưu. Biến `CARBON_WORLD_SEED` gõ sai bị bỏ qua và máy chủ chạy với mặc định. Lần lưu cuối khi tắt chỉ được thử một lần, thất bại thì tiến trình vẫn thoát với mã 0. Image Docker không dựng được.

## Decision

- **D1 — Cơ sở dữ liệu giữ địa hình của nó.** Bảng `world_settings` có một dòng: `seed`, `frequency`, `tile_size`, ghi ở lần khởi động đầu và không bao giờ sửa. Phiên bản lược đồ lên 2 (ADR-119 D3).
- **D2 — Khác thì không khởi động.** Máy chủ thoát với mã 5 và một câu nêu cả hai giá trị của mỗi mục khác nhau. Việc kiểm tra chạy trước khi thế giới được đọc hay ghi.
- **D3 — Biến số sai thì dừng.** Biến `CARBON_*` kiểu số có giá trị nhưng không đọc được, hoặc ngoài khoảng, làm máy chủ dừng và nêu tên biến. Biến rỗng coi như không đặt. Biến `CARBON_DEBUG_*` (chỉ có trong bản Debug) không thuộc quy tắc này.
- **D4 — Lần lưu cuối được thử lại.** Tối đa 4 lần, nghỉ 1, 2, 4 giây, tất cả trong 15 giây. Lần lưu định kỳ đang chạy dở được chờ tối đa 5 giây trong số đó, để phần bạn bè và guild bị treo không chặn việc lưu thế giới. Hết 15 giây thì máy chủ thôi chờ nhưng không hủy lệnh ghi đang chạy.
- **D5 — Mất dữ liệu thì nói.** Log ghi số nhân vật và chunk chưa lưu, mã thoát là 6. Nếu lượt chạy đã hỏng vì tick thì mã vẫn là 1.
- **D6 — Image dựng và chạy trên cùng một bản phân phối** (`10.0-noble`), lấy cả thư mục publish, làm việc trong volume `/data`. CI dựng image và chạy `--verify-boot` khi `deploy/`, `.dockerignore`, `server/`, `engine/`, `contracts/` hoặc `resources/` thay đổi.

## Alternatives considered

- **Tự dùng giá trị trong cơ sở dữ liệu thay cho cấu hình.** Bỏ: người vận hành không biết cấu hình của mình bị phớt lờ.
- **Thử lại bằng cách hủy lệnh ghi quá hạn.** Bỏ: lệnh lưu bị hủy giữa chừng có thể bỏ rơi các dòng đã thu gom.

## Consequences

- Mọi cơ sở dữ liệu phiên bản 1, kể cả thế giới chơi đơn, bị từ chối và phải tạo mới (ADR-119).
- Máy chủ chạy bằng `docker compose` có thêm volume `carbon_hostdata`, giữ luôn khóa bắt tay của máy chủ qua các lần tạo lại container.
- Seed riêng của các thế giới loại `TownHub` trong `worlds.json` chưa được lưu và kiểm tra.
