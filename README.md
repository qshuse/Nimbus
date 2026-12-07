# Nimbus API

**Tiếng Việt** · [English](README.en.md)

Nimbus là backend quản lý tệp và quyền truy cập của hệ thống Nimbus. Ứng dụng web dùng backend để tải lên, tra cứu và tải xuống tệp. Worker NimbusRAG đồng bộ các thay đổi sang LightRAG để phục vụ tìm kiếm và hỏi đáp trên tài liệu.

## Kiến trúc hệ thống

```mermaid
flowchart TD
    Web["nimbus-web hoặc ứng dụng tích hợp"] --> API["Nimbus API · ASP.NET Core"]
    API --> MinIO["MinIO · Nội dung tệp"]
    API --> DB["PostgreSQL · Metadata, phân quyền và outbox"]
    API --> Redis["Redis · Cache quyền và thu hồi token"]
    DB --> Publisher["Outbox Publisher"]
    Publisher --> RabbitMQ["RabbitMQ"]
    RabbitMQ --> Worker["NimbusRAG worker"]
    Worker -->|Đọc tệp gốc| MinIO
    Worker --> LightRAG["LightRAG · Chỉ mục tài liệu"]
```

| Project | Trách nhiệm |
| --- | --- |
| [Nimbus.API](Nimbus.API) | Tiếp nhận request, xác thực, kiểm tra quyền và trả kết quả cho client. |
| [Nimbus.Domain](Nimbus.Domain) | Định nghĩa thực thể, hợp đồng dữ liệu, sự kiện và kiểu quyền dùng chung. |
| [Nimbus.Infrastructure](Nimbus.Infrastructure) | Điều phối nghiệp vụ và tích hợp PostgreSQL, MinIO, RabbitMQ, Redis. |

`nimbus-web` và `NimbusRAG` nằm ở các repo riêng. Xem cách các thành phần chạy cùng nhau trong [hướng dẫn toàn hệ thống](PROJECT_GUIDE.md).

## Luồng quản lý tệp

1. **Tải lên.** Client có thể gửi tệp qua Nimbus hoặc dùng URL ký sẵn để gửi từng phần thẳng lên MinIO. Khi tải lên hoàn tất, Nimbus lưu metadata và sự kiện `file.uploaded` trong cùng giao dịch PostgreSQL.
2. **Lập chỉ mục.** Tiến trình nền đọc outbox và gửi sự kiện sang RabbitMQ. Worker tải tệp gốc từ MinIO, chuyển nội dung sang Markdown và gửi vào LightRAG. Outbox cho phép thử gửi lại khi RabbitMQ tạm gián đoạn. Worker cần xử lý được sự kiện trùng khi có lần gửi lại.
3. **Tra cứu và tải xuống.** Nimbus đọc metadata từ PostgreSQL. Nội dung tệp được truyền qua API hoặc tải trực tiếp từ MinIO qua URL ký sẵn có thời hạn.
4. **Xóa.** Nimbus đánh dấu metadata đã xóa và ghi `file.deleted` vào outbox trong cùng giao dịch, sau đó gọi MinIO để dọn tệp. Worker nhận sự kiện để gỡ tài liệu tương ứng khỏi LightRAG.

## Xác thực và phân quyền

Nimbus dùng JWT để xác định người dùng và RBAC để quyết định người dùng được thực hiện thao tác nào. PostgreSQL lưu tài khoản, vai trò và quyền. Redis lưu cache quyền và trạng thái thu hồi token.

- **Người dùng → Vai trò → Quyền.** Một người dùng có thể được gán nhiều vai trò. Quyền hiệu lực là hợp các quyền của những vai trò đó.
- **Quyền gồm chức năng và hành động.** Ví dụ, `Files:Read` cho phép xem metadata tệp, còn `Files:Upload` cho phép tải lên. `Users:Manage` và `Roles:Manage` là hai quyền quản trị riêng. Cặp `*:*` cấp toàn quyền.
- **Kiểm tra khi xử lý request.** Mỗi thao tác được bảo vệ yêu cầu quyền tương ứng. Thay đổi vai trò hoặc quyền sẽ xóa các mục cache quyền liên quan. Khi đăng xuất, Nimbus thu hồi token của phiên hiện tại.

## Chạy trên máy local

Cần Docker và Docker Compose v2. Tại thư mục gốc, sao chép [`.env.example`](.env.example) thành `.env` nếu chưa có, rồi điền cấu hình môi trường.

```sh
docker compose up -d postgres minio rabbitmq
```

Redis chạy riêng. Đặt `REDIS_CONNECTION_STRING` trỏ đến Redis mà container API có thể truy cập. Nếu cần tạo Redis local mới, chạy lệnh sau để dùng địa chỉ `redis:6379` như trong cấu hình mẫu.

```sh
docker run -d --name nimbus-redis --network nimbus_default --network-alias redis -v nimbus_redis_data:/data redis:7-alpine redis-server --appendonly yes --appendfsync everysec
```

```sh
docker compose up -d --build api
docker compose ps
```

Xem hợp đồng API trong [Swagger UI](http://localhost:5112/swagger) khi chạy ở chế độ Development. Các request mẫu nằm trong [Nimbus.API.http](Nimbus.API/Nimbus.API.http).

## Tài liệu phát triển

- Quy ước mã nguồn, lệnh build .NET và migration EF Core. [AGENTS.md](AGENTS.md)
- Cấu hình triển khai với Docker Compose và Jenkins. [DEPLOYMENT.md](DEPLOYMENT.md)
- Quy ước nhánh và commit. [CONTRIBUTING.md](CONTRIBUTING.md)
