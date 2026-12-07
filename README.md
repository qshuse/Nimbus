# Nimbus API

Nimbus là API lưu trữ tệp và quản lý quyền truy cập, xây dựng trên ASP.NET Core 11. Nội dung tệp được lưu trong MinIO, metadata trong PostgreSQL. Sự kiện tải lên và xóa tệp được chuyển qua RabbitMQ để worker NimbusRAG cập nhật tài liệu trong LightRAG.

## Chạy trên máy local

Cần Docker và Docker Compose v2. Tại thư mục gốc, sao chép [`.env.example`](.env.example) thành `.env` nếu chưa có, rồi điền cấu hình môi trường. Khởi động các dịch vụ hạ tầng trước để Docker tạo mạng `nimbus_default`.

```sh
docker compose up -d postgres minio rabbitmq
```

Redis chạy riêng. Nếu đã có Redis, đặt `REDIS_CONNECTION_STRING` trỏ tới địa chỉ mà container API có thể truy cập. Nếu chưa có, chạy lệnh sau một lần để dùng địa chỉ `redis:6379` trong cấu hình mẫu.

```sh
docker run -d --name nimbus-redis --network nimbus_default --network-alias redis -v nimbus_redis_data:/data redis:7-alpine redis-server --appendonly yes --appendfsync everysec
```

Build và khởi động API, rồi kiểm tra trạng thái các service.

```sh
docker compose up -d --build api
docker compose ps
```

Mở [Swagger UI](http://localhost:5112/swagger) khi `ASPNETCORE_ENVIRONMENT=Development`. Có thể kiểm tra API đã sẵn sàng qua [endpoint cấu hình tải lên](http://localhost:5112/api/files/upload-config), endpoint này truy cập được công khai. Xem log startup bằng `docker compose logs -f api`.

| Dịch vụ | Địa chỉ từ máy local |
| --- | --- |
| Nimbus API | `http://localhost:5112` |
| PostgreSQL | `localhost:5432` |
| MinIO | S3 API tại `localhost:9000`, console tại `localhost:9001` |
| RabbitMQ | AMQP tại `localhost:5672`, console tại `localhost:15672` |

## Sử dụng API

### Tải tệp lên

Gọi `GET /api/files/upload-config` để lấy ngưỡng multipart, kích thước mỗi phần, giới hạn tải lên và danh sách phần mở rộng được phép. Dùng `multipartThresholdBytes` để chọn luồng tải lên theo cấu hình hiện hành.

| Luồng | Cách gửi tệp |
| --- | --- |
| Trực tiếp | Gửi một hoặc nhiều tệp tới `POST /api/files/upload` dưới dạng `multipart/form-data`, trường `Files`. |
| Multipart qua API | Gửi từng phần tới Nimbus qua `PUT /api/files/multipart/{fileId}/parts/{partNumber}`, trường form `Chunk`. |
| Multipart qua MinIO | Gọi `POST /api/files/multipart/{fileId}/presigned-urls`, rồi dùng `PUT` để gửi dữ liệu từng phần tới URL tương ứng. |

Với cả hai luồng multipart, thực hiện các bước sau.

1. Gửi `fileName`, `contentType` và `size` (byte) tới `POST /api/files/multipart/initiate` để nhận `fileId`, `partSize` và `totalParts` trong `metadata`.
2. Chia tệp theo `partSize` của phiên, đánh số phần từ 1 và tải lên theo một trong hai cách ở trên. Gọi `GET /api/files/multipart/{fileId}/parts` để tiếp tục phiên bị gián đoạn.
3. Gọi `POST /api/files/multipart/{fileId}/complete` với body `{}` để API dùng danh sách các phần hiện có trên MinIO. Có thể gửi thêm `parts` gồm các cặp `partNumber` và `eTag` để API đối chiếu. Dùng `DELETE /api/files/multipart/{fileId}` để hủy phiên đang tải.

Khi dùng URL ký sẵn, `MinioSettings:PublicEndpoint` phải truy cập được từ client. Nếu client là trình duyệt, cấu hình CORS của MinIO để cho phép `PUT` và cho phép đọc header `ETag`.

### Tra cứu, tải xuống và xóa

| Thao tác | Endpoint |
| --- | --- |
| Tìm kiếm và phân trang | `GET /api/files` |
| Xem metadata | `GET /api/files/{id}` |
| Tìm tệp theo đối tượng liên kết | `GET /api/files/ref/{refName}/{refKey}` |
| Cập nhật liên kết | `PUT /api/files/{id}/ref` |
| Tải xuống qua API | `GET /api/files/{id}/download` |
| Lấy URL tải xuống có thời hạn | `GET /api/files/{id}/download-url` |
| Xóa tệp | `DELETE /api/files/{id}` |

JSON trả dữ liệu qua trường `metadata`. Kết quả phân trang có thêm `totalCount` và `totalPage`. Xem các request mẫu trong [Nimbus.API.http](Nimbus.API/Nimbus.API.http).

### Xác thực và phân quyền

`POST /api/auth/login` cấp JWT. Gửi header `Authorization: Bearer <token>` khi gọi các endpoint được bảo vệ. `GET /api/auth/me` trả thông tin tài khoản hiện tại và `POST /api/auth/logout` thu hồi token của phiên. Redis lưu cache quyền và các token đã thu hồi.

Các endpoint quản trị nằm dưới `/api/users` và `/api/roles`. Quyền được kiểm tra theo cặp chức năng và hành động, chẳng hạn `Files/Upload`. Môi trường mới cần có sẵn tài khoản được cấp quyền quản trị để sử dụng nhóm endpoint này.

## Sự kiện tệp và NimbusRAG

Khi tải tệp hoàn tất hoặc xóa tệp qua API, Nimbus lưu sự kiện vào bảng `outbox_messages` cùng giao dịch cập nhật metadata. `OutboxPublisherService` gửi sự kiện lên RabbitMQ trong nền và thử lại khi phát sinh lỗi publish.

| Routing key | Khi nào phát | Công việc của NimbusRAG |
| --- | --- | --- |
| `file.uploaded` | Tải trực tiếp hoặc multipart hoàn tất | Đọc tệp từ MinIO, chuyển sang Markdown và gửi vào LightRAG. |
| `file.deleted` | API ghi nhận thao tác xóa | Gỡ tài liệu tương ứng khỏi LightRAG. |

Cả hai sự kiện đi qua exchange `nimbus.files` vào queue quorum `nimbus.file-uploaded`. Dead-letter exchange là `nimbus.files.dlx` và dead-letter queue là `nimbus.file-uploaded.dlq`. Payload dùng `snake_case`, với `event_id` trùng `message_id` của RabbitMQ. Cơ chế gửi là *at least once*, nên consumer phải xử lý được sự kiện trùng. Xem hợp đồng payload trong [Nimbus.Domain/Events](Nimbus.Domain/Events).

## Phát triển

| Project | Trách nhiệm |
| --- | --- |
| [Nimbus.API](Nimbus.API) | HTTP endpoint, xác thực, kiểm tra request và cấu hình startup. |
| [Nimbus.Domain](Nimbus.Domain) | Entity, DTO, sự kiện, mã lỗi và interface repository. |
| [Nimbus.Infrastructure](Nimbus.Infrastructure) | Service nghiệp vụ, EF Core, repository và tích hợp MinIO, RabbitMQ, Redis. |

Để build ngoài Docker, cài .NET 11 SDK theo [`global.json`](global.json) và chạy từ thư mục gốc.

```sh
dotnet build Nimbus.slnx
```

API áp dụng migration khi `SqlSettings:AutoMigrate` được bật. MinIO bucket được khởi tạo khi API khởi động. Khi thay đổi schema, tạo migration bằng EF Core CLI.

```sh
dotnet ef migrations add <Name> -p Nimbus.Infrastructure -s Nimbus.API -o Data/Migrations
```

Xem [hướng dẫn chạy toàn bộ hệ thống](PROJECT_GUIDE.md), [hướng dẫn triển khai](DEPLOYMENT.md) và [quy ước đóng góp](CONTRIBUTING.md).
