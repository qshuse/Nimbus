# Nimbus project guide

This guide explains how the `ChatBotAI`, `NimbusRAG`, and `nimbus-web` checkouts fit together, how data flows through the system, and how to run the full stack locally. The commands below use `ChatBotAI` as the checkout directory for this backend repository.

## 1. System overview

```text
nimbus-web (Next.js :3000)
   │ upload / browse files / chat
   ▼
ChatBotAI (ASP.NET API :5112)
   ├── PostgreSQL: file metadata + outbox
   ├── MinIO: original files
   └── OutboxPublisherService → RabbitMQ
                                  │ file.uploaded / file.deleted
                                  ▼
NimbusRAG worker (Python)
   ├── upload: MinIO → Markdown → LightRAG
   └── delete: find the document by file_source → remove it from LightRAG
                                      │
                                      ▼
LightRAG API/WebUI (:9621)
   ├── Ollama: embedding
   └── PostgreSQL database `lightrag`: chunks, vectors, graph, processing status
```

Each project has its own Docker Compose configuration or startup commands.

| Directory | Responsibility | Technology |
| --- | --- | --- |
| `ChatBotAI/` | API for file storage, metadata, and file events. | .NET, PostgreSQL, MinIO, RabbitMQ |
| `NimbusRAG/` | File event worker and LightRAG server. | Python, LightRAG, Ollama |
| `nimbus-web/` | Web interface for uploads, file browsing, RAG status, and chat. | Next.js |

## 2. File upload and deletion workflows

### Upload a file

1. The web client uploads the file to the Nimbus API.
2. The API stores the original file in MinIO and its metadata in PostgreSQL.
3. In the same database transaction as the metadata change, the API writes a `file.uploaded` event to `outbox_messages`.
4. The background `OutboxPublisherService` reads pending events, publishes them to the RabbitMQ exchange `nimbus.files`, and marks them as sent.
5. The worker consumes the event from `nimbus.file-uploaded`, downloads the original file from MinIO, converts it to Markdown, and submits it to LightRAG.
6. LightRAG processes the document in the background and stores chunks, vectors, and graph data in the `lightrag` database.

The outbox lets the publisher retry events after a temporary RabbitMQ outage. Delivery is at least once, so the worker handles events idempotently.

### Delete a file

`DELETE /api/files/{id}` marks the metadata as deleted, records `file.deleted` in the outbox, and calls MinIO to remove the stored object. The worker builds `file_source` as `{file_id}_{file_name}`, finds the matching document in LightRAG, and removes it. If the document is already absent, the worker treats the deletion as complete.

Both event types use the `nimbus.file-uploaded` queue to preserve processing order.

## 3. Environment configuration

Keep secret values out of this guide and out of Git. Check that these environment files exist and contain the settings for your installation.

| File | Settings |
| --- | --- |
| `NimbusRAG/lightrag/.env` | LightRAG API key, LLM provider and key, embedding settings, and PostgreSQL. |
| `NimbusRAG/worker/.env` | RabbitMQ, MinIO, LightRAG URL and API key, retries, and file limits. |
| `nimbus-web/.env.local` | Backend and LightRAG URLs, plus web client settings. |

On a new machine, copy the corresponding `.env.example` for any missing environment file and fill in the local values. Keep any existing environment files. Compose requires the database and service credentials to be set explicitly. Use the same PostgreSQL credentials in `ChatBotAI/.env` and `NimbusRAG/lightrag/.env`. Match the RabbitMQ and MinIO credentials in `NimbusRAG/worker/.env` to those in `ChatBotAI/.env`.

- The API container reaches PostgreSQL, MinIO, and RabbitMQ by their Docker service names.
- The worker connects to MinIO at `minio:9000`, LightRAG at `lightrag:9621`, and RabbitMQ at `rabbitmq:5672`.
- The worker and LightRAG join `nimbus_default`, the Docker network created by the backend Compose project.
- The browser connects to Next.js. Next.js proxies requests to the API and LightRAG using its server-side configuration.

## 4. Build and run the full stack

Start the projects in the following order so that the shared network and dependencies are available.

### Step 1 — Backend, PostgreSQL, MinIO, and RabbitMQ

```bash
cd ~/ChatBotAI
test -f .env || cp .env.example .env
docker compose up -d --build
docker compose ps
```

- Nimbus API documentation. [Swagger UI](http://localhost:5112/swagger)
- MinIO. [S3 API](http://localhost:9000) · [Console](http://localhost:9001)
- RabbitMQ. [Management UI](http://localhost:15672)

### Step 2 — LightRAG and worker

```bash
cd ~/NimbusRAG
test -f lightrag/.env || cp lightrag/.env.example lightrag/.env
test -f worker/.env || cp worker/.env.example worker/.env
docker compose up -d --build
docker compose ps
```

Ollama may need time to download the embedding model on the first run. The worker starts after LightRAG becomes healthy.

- LightRAG. [Web UI](http://localhost:9621) · [API documentation](http://localhost:9621/docs)

### Step 3 — Web client

```bash
cd ~/nimbus-web
npm install
npm run dev
```

Use the Upload, Files, and LightRAG tabs to try the full workflow. [Web client](http://localhost:3000)

## 5. Check status and logs

```bash
# In ChatBotAI
docker compose ps
docker compose logs -f api

# In NimbusRAG
docker compose ps
docker compose logs -f worker
docker compose logs -f lightrag
```

You can inspect the queue and dead-letter queue in RabbitMQ Management or run the following command.

```bash
docker exec nimbus-rabbitmq rabbitmqctl list_queues name messages consumers
```

After deleting a file, check the worker log for `file.deleted`. If the worker exhausts its retries, inspect `nimbus.file-uploaded.dlq`.

## 6. Stop the stack and keep its data

Stop the containers with these commands.

```bash
cd ~/NimbusRAG && docker compose down
cd ~/ChatBotAI && docker compose down
```

Omit `-v` to preserve Docker volumes. PostgreSQL, MinIO, and RabbitMQ use named volumes in the backend Compose project. LightRAG uses the bind-mounted directory `NimbusRAG/lightrag/data/`, and Ollama uses a named volume. These storage locations persist when their containers are removed.

Restart the projects in the order shown in section 4. If a change affects only the .NET API or the worker, rebuild the corresponding service.

```bash
cd ~/ChatBotAI && docker compose up -d --build api
cd ~/NimbusRAG && docker compose up -d --build worker
```

## 7. Related documentation

- Backend architecture, file workflows, and local API setup. [README.md](README.md)
- Worker behavior, error handling, and LightRAG setup in `NimbusRAG/README.md`.
- The pipeline from file upload to knowledge graph in `NimbusRAG/docs/knowledge-graph-ingestion.md`.
- Web client tabs and proxy configuration in `nimbus-web/README.md`.

## 8. Branch and commit conventions

See the branch naming and commit title rules in [CONTRIBUTING.md](CONTRIBUTING.md).

## 9. Server deployment

The server stack uses the shared `nimbus_default` network. Setup covers the infrastructure services, environment files under `/etc/django`, and the Jenkins pipelines. [DEPLOYMENT.md](DEPLOYMENT.md)
