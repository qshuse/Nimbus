# Deploy bằng Jenkins và Docker Compose

## Docker network

Các service dùng chung Docker network **`nimbus_default`**:

- `ChatBotAI/docker-compose.yml` có project name `nimbus`, tạo network `nimbus_default` khi khởi động PostgreSQL, MinIO hoặc RabbitMQ.
- `NimbusRAG` và `nimbus-web` khai báo network này là external.
- Jenkins khởi động hạ tầng trước; không cần tạo network thủ công.

Trong network, các URL nội bộ là `postgres:5432`, `minio:9000`, `rabbitmq:5672`, `api:8080` và `lightrag:9621`.

## Env files trên máy chủ

Tạo thư mục `/etc/django` và đặt các file sau trên server. Jenkins agent cần quyền đọc; giữ các file chứa secret ngoài Git.

```text
/etc/django/chatbotai.compose.env
/etc/django/nimbusrag.lightrag.env
/etc/django/nimbusrag.worker.env
/etc/django/nimbus-web.env
```

`chatbotai.compose.env` cung cấp biến Compose cho DB, MinIO, RabbitMQ và API, gồm:

```dotenv
POSTGRES_USER=postgres
POSTGRES_PASSWORD=change-this
POSTGRES_DB=NimbusDb
ASPNETCORE_ENVIRONMENT=Production
JWT_SECRET=replace-with-a-unique-secret-at-least-32-characters
SQL_CONNECTION_STRING=Host=postgres;Port=5432;Database=NimbusDb;Username=postgres;Password=change-this
SQL_AUTO_MIGRATE=true
MINIO_ROOT_USER=change-this
MINIO_ROOT_PASSWORD=change-this
MINIO_INTERNAL_ENDPOINT=http://minio:9000
MINIO_PUBLIC_ENDPOINT=https://files.example.com
MINIO_ACCESS_KEY=change-this
MINIO_SECRET_KEY=change-this
RABBITMQ_USER=change-this
RABBITMQ_PASSWORD=change-this
RABBITMQ_VHOST=/
```

`nimbusrag.lightrag.env` dựa trên `NimbusRAG/lightrag/.env.example`; `nimbusrag.worker.env` dựa trên `NimbusRAG/worker/.env.example`. Đặt cùng `LIGHTRAG_API_KEY` ở cả hai file. Các URL từ worker dùng Docker DNS: `RABBITMQ_URL=amqp://...@rabbitmq:5672/%2F`, `MINIO_ENDPOINT=minio:9000`, `LIGHTRAG_URL=http://lightrag:9621`.

`nimbus-web.env` dùng các biến từ `nimbus-web/.env.example`, nhưng URL phải là URL nội bộ trong Docker network:

```dotenv
NIMBUS_API_URL=http://api:8080
LIGHTRAG_URL=http://lightrag:9621
LIGHTRAG_API_KEY=change-this
```

Đặt file quyền đọc cho user chạy Jenkins, ví dụ owner/group phù hợp và mode `640`. Không đưa giá trị thật vào repo hoặc log Jenkins.

## Lệnh chạy riêng trên server

Chạy từ workspace có checkout ba repo:

```bash
# 1. DB + MinIO + RabbitMQ; lệnh này tạo network nimbus_default
docker compose --env-file /etc/django/chatbotai.compose.env -f ChatBotAI/docker-compose.yml up -d postgres minio rabbitmq

# 2. Nimbus API
docker compose --env-file /etc/django/chatbotai.compose.env -f ChatBotAI/docker-compose.yml up -d --build api

# 3. LightRAG + worker
LIGHTRAG_ENV_FILE=/etc/django/nimbusrag.lightrag.env WORKER_ENV_FILE=/etc/django/nimbusrag.worker.env docker compose -f NimbusRAG/docker-compose.yml up -d --build

# 4. Web
NIMBUS_WEB_ENV_FILE=/etc/django/nimbus-web.env docker compose -f nimbus-web/docker-compose.yml up -d --build
```

Xem trạng thái với `docker compose ps` trong từng project. Cổng public mặc định: API `5112`, MinIO `9000/9001`, RabbitMQ `5672/15672`, LightRAG `9621`, web `3000`.

## Jenkins

`Jenkinsfile` deploy ba repo ở nhánh `develop`. Cấu hình Jenkins job kiểu **Multibranch Pipeline** trỏ tới `qshuse/Nimbus`, và chạy agent Linux có Docker CLI, Docker Compose v2, quyền truy cập Docker daemon và quyền đọc `/etc/django/*`. Ba repo hiện public nên checkout không cần credential; nếu chuyển sang private, thêm Jenkins credential.

Pipeline chạy theo thứ tự: checkout → kiểm tra env → hạ tầng → API → LightRAG/worker → web → trạng thái deployment. Build/deploy dùng Compose, nên các service được nối vào network `nimbus_default`.
