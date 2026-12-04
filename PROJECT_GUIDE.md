# Nimbus — hướng dẫn đọc lại và chạy dự án

Tài liệu này tóm tắt ba thư mục `ChatBotAI`, `NimbusRAG`, `nimbus-web`: vai trò từng phần, luồng dữ liệu và các lệnh để build/chạy lại trên máy local.

## 1. Sơ đồ tổng thể

```text
nimbus-web (Next.js :3000)
   │ upload / xem file / chat
   ▼
ChatBotAI (ASP.NET API :5112)
   ├── PostgreSQL: metadata file + outbox
   ├── MinIO: file gốc
   └── OutboxPublisherService → RabbitMQ
                                  │ file.uploaded / file.deleted
                                  ▼
NimbusRAG worker (Python)
   ├── upload: MinIO → Markdown → LightRAG
   └── delete: tìm document theo file_source → xóa khỏi LightRAG
                                      │
                                      ▼
LightRAG API/WebUI (:9621)
   ├── Ollama: embedding
   └── PostgreSQL database `lightrag`: chunks, vectors, graph, trạng thái
```

Các thư mục là ba project riêng, mỗi thư mục có Docker Compose hoặc lệnh chạy riêng:

| Thư mục | Vai trò | Công nghệ |
|---|---|---|
| `ChatBotAI/` | API quản lý file, metadata, MinIO và sự kiện | .NET, PostgreSQL, MinIO, RabbitMQ |
| `NimbusRAG/` | Worker nhận event và LightRAG server | Python, LightRAG, Ollama |
| `nimbus-web/` | Giao diện upload, danh sách file, trạng thái RAG và chat | Next.js |

## 2. Luồng upload và xóa

### Upload

1. Web gửi file tới Nimbus API.
2. API lưu file trong MinIO và metadata trong PostgreSQL.
3. Trong cùng lần lưu DB, API ghi event `file.uploaded` vào `outbox_messages`.
4. `OutboxPublisherService` chạy nền, đọc outbox chưa gửi, publish lên exchange `nimbus.files` của RabbitMQ, rồi đánh dấu message đã gửi.
5. Worker lấy message từ queue `nimbus.file-uploaded`, tải file từ MinIO, chuyển thành Markdown và gửi sang LightRAG.
6. LightRAG xử lý nền, tạo chunks, vectors và graph trong database `lightrag`.

Outbox giúp event vẫn được gửi lại nếu RabbitMQ tạm thời không hoạt động. Worker xử lý theo kiểu at-least-once, nên thao tác được thiết kế idempotent.

### Xóa file

`DELETE /api/files/{id}` giữ hành vi hiện tại của .NET: đánh dấu metadata đã xóa và xóa object khỏi MinIO. API đồng thời ghi `file.deleted` vào outbox. Worker nhận event, dựng `file_source` theo dạng `{file_id}_{file_name}`, tìm document LightRAG tương ứng và xóa nó. Nếu document không còn tồn tại thì worker coi như đã xử lý xong.

Event upload và delete dùng cùng queue để giữ thứ tự xử lý. Queue giữ tên cũ `nimbus.file-uploaded`, nhưng hiện nhận cả hai loại event.

## 3. Cấu hình môi trường

Không commit hoặc dán giá trị bí mật trong file này. Khi chạy, kiểm tra các file môi trường đã tồn tại và có cấu hình phù hợp:

- `NimbusRAG/lightrag/.env`: LightRAG API key, LLM provider/key, embedding và PostgreSQL.
- `NimbusRAG/worker/.env`: RabbitMQ, MinIO, LightRAG URL/API key, retry và giới hạn file.
- `nimbus-web/.env.local`: URL backend/LightRAG và cấu hình giao diện.

Nếu máy mới chưa có các file này, sao chép file `.env.example` tương ứng rồi điền giá trị tại máy local. Đừng thay file `.env` đang dùng bằng bản example.
Compose yêu cầu các mật khẩu thay vì nhúng credential mặc định. Đồng bộ PostgreSQL password giữa `ChatBotAI/.env` và `NimbusRAG/lightrag/.env`; đồng bộ RabbitMQ và MinIO credential với `NimbusRAG/worker/.env`.

Các điểm kết nối trong Docker Compose hiện tại:

- API trong container gọi PostgreSQL, MinIO và RabbitMQ bằng tên service Docker.
- Worker gọi MinIO qua `minio:9000`, LightRAG qua `lightrag:9621`, RabbitMQ qua `rabbitmq:5672`.
- Worker và LightRAG cùng dùng network Docker `nimbus_default`, do Compose của `ChatBotAI` tạo.
- Web browser gọi Next.js; Next.js proxy tiếp tới API/LightRAG theo cấu hình server-side.

## 4. Build và chạy lại toàn bộ stack

Mở terminal tại từng thư mục. Khởi động theo đúng thứ tự để network và dependency sẵn sàng.

### Bước 1: Backend, PostgreSQL, MinIO, RabbitMQ

```bash
cd ~/ChatBotAI
test -f .env || cp .env.example .env
docker compose up -d --build
docker compose ps
```

API: <http://localhost:5112/swagger>  
MinIO API/console: <http://localhost:9000> / <http://localhost:9001>  
RabbitMQ management: <http://localhost:15672>

### Bước 2: LightRAG và worker

```bash
cd ~/NimbusRAG
test -f lightrag/.env || cp lightrag/.env.example lightrag/.env
test -f worker/.env || cp worker/.env.example worker/.env
docker compose up -d --build
docker compose ps
```

LightRAG WebUI/API: <http://localhost:9621>  
Swagger: <http://localhost:9621/docs>

Lần chạy đầu có thể cần thời gian để Ollama tải embedding model. Worker chỉ bắt đầu khi LightRAG healthy.

### Bước 3: Web client

```bash
cd ~/nimbus-web
npm install
npm run dev
```

Mở <http://localhost:3000>, dùng tab Upload, Files và LightRAG để thử luồng.

## 5. Xem trạng thái và log

```bash
# Trong ChatBotAI
docker compose ps
docker compose logs -f api

# Trong NimbusRAG
docker compose ps
docker compose logs -f worker
docker compose logs -f lightrag
```

Queue và dead-letter queue có thể xem trong RabbitMQ management hoặc bằng:

```bash
docker exec nimbus-rabbitmq rabbitmqctl list_queues name messages consumers
```

Khi xóa file, kiểm tra log worker để thấy event `file.deleted` được xử lý; nếu thất bại hết lượt, xem queue `nimbus.file-uploaded.dlq`.

## 6. Dừng và dữ liệu lưu ở đâu

Để dừng container mà giữ dữ liệu:

```bash
cd ~/NimbusRAG && docker compose down
cd ~/ChatBotAI && docker compose down
```

Không thêm cờ `-v` nếu muốn giữ dữ liệu Docker volumes. PostgreSQL, MinIO và RabbitMQ dùng named volumes trong Compose của `ChatBotAI`; LightRAG có thư mục dữ liệu bind mount ở `NimbusRAG/lightrag/data/`, còn Ollama dùng named volume. Vì vậy chỉ xóa container không đồng nghĩa xóa dữ liệu.

Khởi động lại theo thứ tự ở mục 4. Nếu chỉ sửa source code .NET hoặc worker, build lại service tương ứng:

```bash
cd ~/ChatBotAI && docker compose up -d --build api
cd ~/NimbusRAG && docker compose up -d --build worker
```

## 7. Tài liệu chi tiết trong repo

- `ChatBotAI/README.md`: endpoint file, multipart upload, cấu hình API và topology RabbitMQ.
- `NimbusRAG/README.md`: worker, xử lý lỗi, cấu hình LightRAG.
- `NimbusRAG/docs/knowledge-graph-ingestion.md`: chi tiết pipeline từ upload đến knowledge graph.
- `nimbus-web/README.md`: các tab giao diện và proxy tới backend/LightRAG.

## 8. Quy ước nhánh và commit

Xem [`CONTRIBUTING.md`](CONTRIBUTING.md) để biết quy ước tạo nhánh và đặt tiêu đề commit.

## 9. Deploy trên server

Network dùng chung là `nimbus_default`. Cách chạy riêng DB/MinIO/RabbitMQ, các file env dưới `/etc/django`, và Jenkins pipeline được mô tả trong [`DEPLOYMENT.md`](DEPLOYMENT.md).
