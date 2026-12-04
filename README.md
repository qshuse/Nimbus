# Nimbus – File Storage API (.NET 11 + MinIO)

Kiến trúc theo `cloud-mes-backend` (nhánh `develop`): **Domain / Infrastructure / API**, Repository + RepositoryManager, ServiceManager, `ApiResponse<T>`, `AppException` + `ReturnCodes`.

```
Nimbus.Domain          Entities, DTOs, Settings, ReturnCodes, repository interfaces
Nimbus.Infrastructure  EF Core (PostgreSQL), repositories, MinIO storage, services, DI
Nimbus.API             Controllers, filters, global exception handler, Program.cs
```

## Chạy local

```bash
test -f .env || cp .env.example .env  # chỉ tạo file nếu chưa có; đổi placeholder
docker compose up -d --build   # PostgreSQL :5432, MinIO :9000/:9001, RabbitMQ :5672/:15672, API :5112/swagger
```

Ở Development, `SqlSettings:AutoMigrate=true` tự chạy migration; bucket được tạo tự động khi khởi động.

Thêm migration: `dotnet ef migrations add <Name> -p Nimbus.Infrastructure -s Nimbus.API -o Data/Migrations`

## Upload

| Cách | Khi nào | Endpoint |
|---|---|---|
| Direct (multipart/form-data) | file ≤ `MaxDirectUploadSizeMb` (100 MB) | `POST /api/files/upload` (field `Files`, 1 hoặc nhiều file) |
| Chunked qua BE | file lớn, client không truy cập được MinIO | initiate → `PUT /multipart/{id}/parts/{n}` (field `Chunk`) → complete |
| Chunked presigned | file lớn, client PUT thẳng lên MinIO (không tốn băng thông BE) | initiate → `POST /multipart/{id}/presigned-urls` → client PUT từng part → complete |

Luồng chunked:

1. `POST /api/files/multipart/initiate` `{ fileName, contentType, size }` → `{ fileId, partSize, totalParts }`
2. Cắt file theo `partSize` (part cuối nhỏ hơn), upload từng part. Có thể upload song song.
3. Resume: `GET /api/files/multipart/{fileId}/parts` để biết part nào đã có.
4. `POST /api/files/multipart/{fileId}/complete` với body `{}` (server tự lấy danh sách part từ MinIO) hoặc `{ parts: [{ partNumber, eTag }] }`.
5. Huỷ: `DELETE /api/files/multipart/{fileId}`.

Cấu hình cho FE: `GET /api/files/upload-config` trả `multipartThresholdBytes` (file lớn hơn thì dùng multipart), `partSizeBytes`, các giới hạn dung lượng, `allowedExtensions`.

Download: `GET /api/files/{id}/download` (stream qua BE) hoặc `GET /api/files/{id}/download-url` (presigned URL).

## Authentication và RBAC

API dùng JWT 30 ngày. Password được hash bằng ASP.NET PasswordHasher; permission được cache trong Redis; logout blacklist `jti` đến khi token hết hạn. Redis chạy độc lập ngoài Compose, gắn vào network `nimbus_default`; API container kết nối qua `REDIS_CONNECTION_STRING=redis:6379,abortConnect=false`.

Sau migration `AddRbacAuthentication`, tạo admin đầu tiên một lần bằng `POST /api/users/bootstrap-admin` với `username` và password dài ít nhất 12 ký tự. Endpoint bị khóa khi database đã có user. Đăng nhập tại `POST /api/auth/login`; logout phiên hiện tại tại `POST /api/auth/logout` với bearer token.

Admin có role `Administrators` với quyền `*:*`. Dùng `GET/POST /api/users`, `PUT /api/users/{userId}/roles`, `GET/POST /api/roles` và `PUT /api/roles/{roleId}/permissions` để quản lý. Gắn quyền lên endpoint bằng `[RequirePermission(PermissionFunction.Files, PermissionAction.Upload)]`. `All/All` chỉ hợp lệ theo cặp và được lưu thành `*:*`.

## Event file qua RabbitMQ

Mỗi file upload thành công (cả `/upload` và multipart `complete`) phát `file.uploaded`. Khi gọi `DELETE /api/files/{id}`, API vẫn xóa metadata/MinIO như hiện tại và phát thêm `file.deleted` để worker gỡ document khỏi LightRAG:

```
exchange  nimbus.files (topic) --[file.uploaded, file.deleted]--> queue nimbus.file-uploaded (quorum)
                                                                    └─ lỗi --> nimbus.files.dlx --> nimbus.file-uploaded.dlq
```

- **Outbox pattern**: event được ghi vào bảng `outbox_messages` cùng transaction với file, `OutboxPublisherService` đẩy lên RabbitMQ (publisher confirm, retry backoff). RabbitMQ chết thì upload vẫn thành công, event được gửi khi broker lên lại.
- **At-least-once**: consumer phải idempotent theo `file_id` / `event_id` (`message_id` của AMQP = `event_id`). Upload và delete cùng queue để giữ thứ tự xử lý.
- Tên exchange / routing key / queue khai báo bằng enum `RabbitExchange`, `RabbitRoutingKey`, `RabbitQueue` (`Nimbus.Domain/Constants/RabbitMq.cs`), không cấu hình trong appsettings. `IRabbitMqClient` nhận các tham số này, tự khai báo exchange (topic), queue (quorum), `{exchange}.dlx`, `{queue}.dlq` và binding khi dùng lần đầu. Consumer Python chỉ `queue_declare(passive=True)`.
- Payload `file.uploaded` (snake_case): `event_id, event_type, occurred_at, file_id, file_name, extension, content_type, size, bucket, object_key, e_tag, ref_name, ref_key, upload_type`. Payload `file.deleted`: `event_id, event_type, occurred_at, file_id, file_name`.
- Consumer Python (MinIO → Markdown → LightRAG) nằm ở project riêng `../NimbusRAG`.
- RabbitMQ 4.x không tăng delivery-count khi `nack(requeue=True)` → đừng requeue vô hạn; retry trong worker rồi `nack(requeue=False)` để vào DLQ.
- Management UI: http://localhost:15672 (admin/admin).

## Cấu hình

- `MinioSettings:Endpoint`: địa chỉ BE gọi MinIO. `PublicEndpoint`: địa chỉ client truy cập được, dùng để ký presigned URL (vd BE gọi `http://minio:9000`, client dùng `https://files.domain.com`).
- `UploadSettings`: `MultipartThresholdMb` (mặc định 20), `PartSizeMb` (≥ 5), `MaxDirectUploadSizeMb`, `MaxMultipartUploadSizeMb`, `AllowedExtensions` (vd `[".pdf", ".png"]`).
- Upload presigned từ browser: MinIO cần CORS cho phép `PUT` và expose header `ETag`.
