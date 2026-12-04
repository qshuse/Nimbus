# Deploy bằng Jenkins và Docker Compose

## Docker network

Các service dùng chung Docker network **`nimbus_default`**:

- `ChatBotAI/docker-compose.yml` có project name `nimbus`, tạo network `nimbus_default` khi khởi động PostgreSQL, MinIO hoặc RabbitMQ.
- `NimbusRAG` và `nimbus-web` khai báo network này là external.
- Khởi động hạ tầng trước bằng lệnh riêng bên dưới; lệnh đó tạo network.

Trong network, các URL nội bộ là `postgres:5432`, `minio:9000`, `rabbitmq:5672`, `redis:6379`, `api:8080` và `lightrag:9621`.

Redis chạy độc lập ngoài Compose và kết nối vào network `nimbus_default`:

```bash
docker run -d --name nimbus-redis --restart unless-stopped \
  --network nimbus_default --network-alias redis \
  -v nimbus_redis_data:/data redis:7-alpine \
  redis-server --appendonly yes --appendfsync everysec
```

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
REDIS_CONNECTION_STRING=redis:6379,abortConnect=false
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
docker compose --env-file /etc/django/chatbotai.compose.env -f ChatBotAI/docker-compose.yml up -d --build --no-deps api

# 3. LightRAG + worker
LIGHTRAG_ENV_FILE=/etc/django/nimbusrag.lightrag.env WORKER_ENV_FILE=/etc/django/nimbusrag.worker.env docker compose -f NimbusRAG/docker-compose.yml up -d --build

# 4. Web
NIMBUS_WEB_ENV_FILE=/etc/django/nimbus-web.env docker compose -f nimbus-web/docker-compose.yml up -d --build
```

Xem trạng thái với `docker compose ps` trong từng project. Cổng public mặc định: API `5112`, MinIO `9000/9001`, RabbitMQ `5672/15672`, LightRAG `9621`, web `3000`.

## Jenkins

Mỗi repo có một `Jenkinsfile` riêng. Tạo ba job kiểu **Multibranch Pipeline**, lần lượt trỏ tới `qshuse/Nimbus`, `qshuse/NimbusWorker` và `qshuse/NimbusClient`. Mỗi pipeline chỉ deploy khi chạy trên nhánh `develop`, nên sau khi PR được merge vào `develop`, job tương ứng deploy riêng API, LightRAG/worker hoặc web. Các job không khởi động DB, MinIO hay RabbitMQ.

Jenkins agent cần Docker CLI, Docker Compose v2, quyền truy cập Docker daemon, quyền đọc `/etc/django/*` và network `nimbus_default` đã được tạo trước đó bằng lệnh khởi động hạ tầng. Ba repo hiện public nên checkout không cần credential; nếu chuyển sang private, thêm Jenkins credential.

Từng pipeline chỉ build và deploy service thuộc repo của nó; pipeline API dùng `--no-deps` để không tự khởi động hạ tầng. Tất cả container tham gia network `nimbus_default`.
