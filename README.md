# Nimbus API

> **Quản lý tệp, phân quyền theo vai trò và lập chỉ mục tài liệu.**
>
> Nimbus phục vụ ứng dụng web lưu trữ, tra cứu và tải xuống tệp. NimbusRAG đồng bộ nội dung sang LightRAG để tìm kiếm và hỏi đáp trên tài liệu.

![Công nghệ sử dụng: ASP.NET Core 11, PostgreSQL 17, MinIO, RabbitMQ và Redis](docs/images/technology-stack.svg)

**Tiếng Việt** · [English](README.en.md)

**Mục lục** · [Tính năng](#tính-năng-chính) · [Kiến trúc](#kiến-trúc-hệ-thống) · [Luồng tệp](#luồng-quản-lý-tệp) · [Phân quyền](#xác-thực-và-phân-quyền) · [Môi trường](#yêu-cầu-môi-trường) · [Chạy local](#chạy-trên-máy-local) · [Mã nguồn](#cấu-trúc-mã-nguồn)

---

## Tính năng chính

- 📁 **Quản lý tệp.** Tải lên trực tiếp hoặc chia tệp lớn thành nhiều phần. Tra cứu bằng metadata và tải xuống qua API hoặc URL ký sẵn.
- 🔎 **Lập chỉ mục tài liệu.** Khi tệp được tải lên hoặc xóa, các sự kiện qua RabbitMQ giúp NimbusRAG cập nhật LightRAG trong nền.
- 🔐 **Phân quyền theo vai trò.** Quản lý riêng quyền xem tệp, tải lên, tải xuống, xóa và các thao tác quản trị.

## Kiến trúc hệ thống

```mermaid
flowchart LR
    Client["nimbus-web / Client"] --> API["Nimbus API"]
    API --> MinIO["MinIO<br/>Nội dung tệp"]
    API --> DB["PostgreSQL<br/>Metadata, quyền và outbox"]
    API --> Redis["Redis<br/>Cache quyền và token bị thu hồi"]
    classDef client fill:#183B59,stroke:#63ABE1,color:#F5FAFF
    classDef service fill:#0D4259,stroke:#55C3DB,color:#F5FCFF,stroke-width:2px
    classDef storage fill:#282E4D,stroke:#92A2E5,color:#F5F6FF
    class Client client
    class API service
    class MinIO,DB,Redis storage
    linkStyle default stroke:#7589A6,stroke-width:1.7px
```

| Project | Trách nhiệm |
| --- | --- |
| [Nimbus.API](Nimbus.API) | Tiếp nhận request, xác thực, kiểm tra quyền và trả kết quả. |
| [Nimbus.Domain](Nimbus.Domain) | Định nghĩa thực thể, hợp đồng dữ liệu, sự kiện và kiểu quyền. |
| [Nimbus.Infrastructure](Nimbus.Infrastructure) | Điều phối nghiệp vụ và kết nối PostgreSQL, MinIO, RabbitMQ và Redis. |

`nimbus-web` và `NimbusRAG` nằm ở các repo riêng. Xem cách chạy các thành phần cùng nhau trong [hướng dẫn toàn hệ thống](PROJECT_GUIDE.md).

## Luồng quản lý tệp

```mermaid
flowchart LR
    Outbox["Outbox<br/>PostgreSQL"] --> Publisher["Outbox<br/>Publisher"]
    Publisher --> Broker["RabbitMQ"]
    Broker --> Worker["NimbusRAG<br/>Worker"]
    Worker --> LightRAG["LightRAG"]
    classDef application fill:#0D4259,stroke:#55C3DB,color:#F5FCFF
    classDef message fill:#493815,stroke:#E6B65E,color:#FFF8E8
    classDef index fill:#224337,stroke:#68B59B,color:#F1FFF8
    class Outbox application
    class Publisher,Broker message
    class Worker,LightRAG index
    linkStyle default stroke:#7589A6,stroke-width:1.7px
```

| Thao tác | Dữ liệu đi qua hệ thống |
| --- | --- |
| **Tải lên** | Client gửi tệp qua Nimbus hoặc gửi từng phần thẳng lên MinIO bằng URL ký sẵn. Khi hoàn tất, Nimbus lưu metadata và `file.uploaded` trong cùng giao dịch PostgreSQL. |
| **Lập chỉ mục** | Publisher gửi sự kiện từ outbox sang RabbitMQ. Worker tải tệp gốc từ MinIO, chuyển thành Markdown và gửi vào LightRAG. Outbox cho phép thử gửi lại khi RabbitMQ tạm gián đoạn. Worker xử lý được sự kiện trùng. |
| **Tra cứu và tải xuống** | Nimbus đọc metadata từ PostgreSQL. Client tải nội dung qua API hoặc qua URL ký sẵn có thời hạn. |
| **Xóa** | Nimbus đánh dấu metadata đã xóa và ghi `file.deleted` trong cùng giao dịch, sau đó gọi MinIO để dọn tệp. Worker nhận sự kiện để gỡ tài liệu khỏi LightRAG. |

## Xác thực và phân quyền

```mermaid
flowchart LR
    User["Người dùng"] -->|Được gán| Role["Vai trò"]
    Role -->|Cấp| Permission["Quyền"]
    classDef identity fill:#183B59,stroke:#63ABE1,color:#F5FAFF
    classDef role fill:#282E4D,stroke:#92A2E5,color:#F5F6FF
    classDef permission fill:#224337,stroke:#68B59B,color:#F1FFF8
    class User identity
    class Role role
    class Permission permission
    linkStyle default stroke:#7589A6,stroke-width:1.7px
```

JWT xác thực người dùng. Mỗi thao tác được bảo vệ kiểm tra quyền theo RBAC. Một người dùng có thể có nhiều vai trò và nhận các quyền từ tất cả vai trò được gán.

- **Quyền tệp.** `Files:Read` để xem metadata, `Files:Upload` để tải lên và `Files:Download` để tải xuống.
- **Quyền quản trị.** `Users:Manage` và `Roles:Manage` là hai quyền riêng. Cặp `*:*` cấp toàn quyền.
- **Cache quyền và thu hồi token.** PostgreSQL lưu tài khoản, vai trò và quyền. Redis cache quyền và lưu token đã thu hồi. Khi phân quyền thay đổi, Nimbus xóa các mục cache liên quan.

## Yêu cầu môi trường

| Thành phần | Yêu cầu |
| --- | --- |
| Docker và Docker Compose v2 | Khởi động Docker trước khi chạy API, PostgreSQL, MinIO và RabbitMQ bằng Compose. |
| Redis | Dùng Redis có sẵn mà container API kết nối được hoặc khởi động một instance ở bước 2 bên dưới. |
| .NET 11 SDK | Cần khi build hoặc chạy API trực tiếp trên máy. Phiên bản SDK cơ sở là `11.0.100` theo [`global.json`](global.json). |
| Cổng trên máy local | Khi dùng cấu hình Compose mặc định, để trống các cổng `5112` (API), `5432` (PostgreSQL), `9000` và `9001` (MinIO), `5672` và `15672` (RabbitMQ). |

## Chạy trên máy local

### 1. Chuẩn bị cấu hình

Tại thư mục gốc, sao chép [`.env.example`](.env.example) thành `.env` nếu chưa có, rồi điền cấu hình môi trường.

### 2. Khởi động dịch vụ hạ tầng

```sh
docker compose up -d postgres minio rabbitmq
```

Redis chạy riêng. Đặt `REDIS_CONNECTION_STRING` trỏ đến Redis mà container API có thể truy cập. Nếu cần tạo Redis local mới theo địa chỉ mặc định `redis:6379`, chạy lệnh sau.

```sh
docker run -d --name nimbus-redis --network nimbus_default --network-alias redis -v nimbus_redis_data:/data redis:7-alpine redis-server --appendonly yes --appendfsync everysec
```

### 3. Khởi động API

```sh
docker compose up -d --build api
docker compose ps
```

Xem hợp đồng API ở chế độ Development. [Swagger UI](http://localhost:5112/swagger) · [Request mẫu](Nimbus.API/Nimbus.API.http)

## Cấu trúc mã nguồn

```text
Nimbus/
├── Nimbus.API/                    # HTTP API
│   ├── Authorization/             # Kiểm tra quyền RBAC
│   ├── Controllers/               # Xử lý request HTTP
│   ├── Filters/                   # Kiểm tra dữ liệu request
│   ├── Middlewares/               # Xử lý ngoại lệ tập trung
│   ├── Models/Requests/           # Model dành riêng cho HTTP
│   └── Program.cs                 # Khởi động và cấu hình API
├── Nimbus.Domain/                 # Mô hình và hợp đồng dùng chung
│   ├── Common/                    # Kiểu dữ liệu phản hồi
│   ├── Constants/                 # Mã lỗi và tên RabbitMQ
│   ├── Dtos/                      # DTO tệp, xác thực và phân quyền
│   ├── Entities/                  # Thực thể dữ liệu
│   ├── Enums/                     # Trạng thái tệp và kiểu quyền
│   ├── Events/                    # Sự kiện vòng đời của tệp
│   ├── Exceptions/                # Ngoại lệ nghiệp vụ
│   ├── Repositories/Interfaces/   # Hợp đồng repository
│   └── Settings/                  # Kiểu cấu hình ứng dụng
├── Nimbus.Infrastructure/         # Nghiệp vụ và tích hợp
│   ├── Data/                      # DbContext cho PostgreSQL
│   │   ├── Configurations/        # Ánh xạ thực thể EF Core
│   │   └── Migrations/            # Các thay đổi schema
│   ├── Extensions/                # Đăng ký DI và tiện ích HTTP
│   ├── Mappings/                  # Chuyển thực thể tệp sang DTO
│   ├── Messaging/                 # RabbitMQ và trình gửi outbox
│   ├── Repositories/              # Triển khai truy cập dữ liệu
│   ├── Services/                  # Nghiệp vụ tệp, xác thực và quản trị
│   │   └── Interfaces/            # Hợp đồng service
│   └── Storage/                   # Lưu trữ đối tượng qua MinIO
└── Nimbus.slnx                    # Solution của ba project .NET
```

## Tài liệu phát triển

| Tài liệu | Nội dung |
| --- | --- |
| [PROJECT_GUIDE.md](PROJECT_GUIDE.md) | Kiến trúc và cách chạy toàn bộ hệ thống. |
| [AGENTS.md](AGENTS.md) | Quy ước mã nguồn, lệnh build .NET và migration EF Core. |
| [DEPLOYMENT.md](DEPLOYMENT.md) | Triển khai với Docker Compose và Jenkins. |
| [CONTRIBUTING.md](CONTRIBUTING.md) | Quy ước nhánh và commit. |
