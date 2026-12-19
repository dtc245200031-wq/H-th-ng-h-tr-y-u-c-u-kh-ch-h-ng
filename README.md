# Hệ thống hỗ trợ yêu cầu khách hàng

Giải pháp .NET 10 gồm giao diện web, ASP.NET Core Support API, SQLite,
RabbitMQ, Assignment Worker và Notification Service dùng SignalR.

## Chức năng chính

1. Tạo yêu cầu hỗ trợ mới.
2. Tra cứu danh sách và chi tiết yêu cầu.
3. Đưa yêu cầu mới vào queue để xử lý phân loại.
4. Worker gán nhóm hoặc nhân viên xử lý theo quy tắc đơn giản.
5. Cập nhật trạng thái yêu cầu: `New`, `Assigned`, `InProgress`, `Resolved`.
6. Phát sự kiện realtime khi trạng thái hoặc người xử lý thay đổi; giao diện nhận sự kiện qua SignalR và tự làm mới danh sách.

## Yêu cầu

- Docker Desktop đang chạy.
- .NET 10 SDK nếu muốn chạy ứng dụng Console.

## Chạy toàn bộ hệ thống

Trước khi khởi động, dừng API cũ đang chạy bằng `dotnet run` (nhấn `Ctrl+C`
trong terminal tương ứng) để nhường cổng `5100`.

Mở Terminal tại thư mục chứa `docker-compose.yml`, sau đó chạy:

```powershell
docker compose up --build
```

Khi các container khởi động:

- Giao diện web: <http://localhost:5100>
- OpenAPI: <http://localhost:5100/openapi/v1.json>
- RabbitMQ Management: <http://localhost:15672> (`support` / `support`, chỉ dùng cho môi trường demo)
- SignalR hub: <http://localhost:5200/hubs/tickets>

Các thông số có thể thay đổi bằng biến môi trường trước lệnh `docker compose up`:

```powershell
$env:RABBITMQ_USER="support"
$env:RABBITMQ_PASSWORD="support"
$env:SUPPORT_API_PORT="5100"
$env:NOTIFICATION_SERVICE_PORT="5200"
$env:RABBITMQ_HOST_PORT="5672"
$env:RABBITMQ_MANAGEMENT_PORT="15672"
docker compose up --build
```

Nhấn `Ctrl+C` để dừng. Dữ liệu SQLite được lưu trong Docker volume và vẫn còn
sau khi chạy `docker compose down`. Chỉ dùng `docker compose down -v` nếu muốn
xóa dữ liệu demo.

## Luồng xử lý

1. Support API lưu yêu cầu vào SQLite và gửi mã yêu cầu đến RabbitMQ.
2. Assignment Worker nhận yêu cầu từ queue và tự gán nhóm:
   - `Low`, `Normal` → `General Support`
   - `High`, `Urgent` → `Priority Support`
3. Worker ghi trạng thái, nhóm xử lý và lịch sử vào cùng cơ sở dữ liệu SQLite.
4. Notification Service nhận sự kiện từ RabbitMQ và gửi `TicketUpdated` qua
   SignalR; giao diện web tự làm mới danh sách.

## Dữ liệu và API

Khi tạo yêu cầu, các trường bắt buộc là `requesterId`, `subject`,
`description`; `priority` nhận `Low`, `Normal`, `High` hoặc `Urgent` và mặc
định là `Normal`.

- `POST /tickets` — tạo và đưa yêu cầu vào queue.
- `GET /tickets` — lấy danh sách yêu cầu.
- `GET /tickets/{id}` — lấy chi tiết và lịch sử.
- `GET /users/{userId}/tickets` — lấy yêu cầu theo người gửi.
- `POST /tickets/{id}/queue` — đưa yêu cầu hiện có vào queue.
- `POST /tickets/{id}/assign` — gán thủ công nhân viên/nhóm.
- `PATCH /tickets/{id}/status` — cập nhật `New`, `Assigned`, `InProgress` hoặc `Resolved`.

Khi trạng thái hoặc người xử lý thực sự thay đổi, hệ thống gửi sự kiện qua
RabbitMQ đến Notification Service, sau đó phát `TicketUpdated` qua SignalR với
mã yêu cầu, loại thay đổi, trạng thái và thông tin người xử lý/nhóm.

Các request mẫu nằm trong [SupportApi/SupportApi.http](./SupportApi/SupportApi.http).

## Chạy ứng dụng Console

Khởi động Docker Compose trước. Mở Terminal thứ hai tại thư mục giải pháp:

```powershell
dotnet run --project .\SupportConsole\SupportConsole.csproj -- http://localhost:5100
```

## Cấu hình demo

Thông tin RabbitMQ trong `docker-compose.yml` (`support` / `support`) chỉ dành
cho chạy local. Hãy thay bằng thông tin riêng trước khi triển khai ra môi
trường có người dùng khác.
