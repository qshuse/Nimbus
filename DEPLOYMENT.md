# Deployment with Jenkins and Docker Compose

## Docker network

The services share the `nimbus_default` Docker network.

- `ChatBotAI/docker-compose.yml` sets the project name to `nimbus`. Starting PostgreSQL, MinIO, or RabbitMQ creates `nimbus_default`.
- `NimbusRAG` and `nimbus-web` declare that network as external.
- Start the infrastructure services first using the server commands below so that the network is available to the other projects.

Containers use the internal addresses `postgres:5432`, `minio:9000`, `rabbitmq:5672`, `redis:6379`, `api:8080`, and `lightrag:9621`.

Run Redis separately from Compose and attach it to `nimbus_default`.

```bash
docker run -d --name nimbus-redis --restart unless-stopped \
  --network nimbus_default --network-alias redis \
  -v nimbus_redis_data:/data redis:7-alpine \
  redis-server --appendonly yes --appendfsync everysec
```

## Server environment files

Create `/etc/django` on the server and add the following files. Give the Jenkins agent read access and keep these files outside Git.

```text
/etc/django/chatbotai.compose.env
/etc/django/nimbusrag.lightrag.env
/etc/django/nimbusrag.worker.env
/etc/django/nimbus-web.env
```

`chatbotai.compose.env` supplies Compose variables for PostgreSQL, MinIO, RabbitMQ, and the API. Replace the sample values with the settings for your deployment.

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

Use `NimbusRAG/lightrag/.env.example` as the template for `nimbusrag.lightrag.env` and `NimbusRAG/worker/.env.example` for `nimbusrag.worker.env`. Set the same `LIGHTRAG_API_KEY` in both files. The worker uses Docker DNS for `RABBITMQ_URL=amqp://...@rabbitmq:5672/%2F`, `MINIO_ENDPOINT=minio:9000`, and `LIGHTRAG_URL=http://lightrag:9621`.

Use `nimbus-web/.env.example` as the template for `nimbus-web.env` and set its service URLs to internal Docker addresses.

```dotenv
NIMBUS_API_URL=http://api:8080
LIGHTRAG_URL=http://lightrag:9621
LIGHTRAG_API_KEY=change-this
```

Set the file owner and group so that Jenkins can read the files, using a mode such as `640). Keep real secret values out of both the repository and Jenkins logs.

## Run services manually on the server

Run these commands from a workspace containing all three repository checkouts.

```bash
# 1. Start PostgreSQL, MinIO, and RabbitMQ to create the nimbus_default network
docker compose --env-file /etc/django/chatbotai.compose.env -f ChatBotAI/docker-compose.yml up -d postgres minio rabbitmq

# 2. Nimbus API
docker compose --env-file /etc/django/chatbotai.compose.env -f ChatBotAI/docker-compose.yml up -d --build --no-deps api

# 3. LightRAG and worker
LIGHTRAG_ENV_FILE=/etc/django/nimbusrag.lightrag.env WORKER_ENV_FILE=/etc/django/nimbusrag.worker.env docker compose -f NimbusRAG/docker-compose.yml up -d --build

# 4. Web client
NIMBUS_WEB_ENV_FILE=/etc/django/nimbus-web.env docker compose -f nimbus-web/docker-compose.yml up -d --build
```

Run `docker compose ps` in each project to check its status. The default published ports are `5112` for the API, `9000` and `9001` for MinIO, `5672` and `15672` for RabbitMQ, `9621` for LightRAG, and `3000` for the web client.

## Jenkins

Each repository has its own `Jenkinsfile`. Create one **Multibranch Pipeline** job for each repository.

| Repository | Deployment |
| --- | --- |
| `qshuse/Nimbus` | Nimbus API |
| `qshuse/NimbusWorker` | LightRAG and worker |
| `qshuse/NimbusClient` | Web client |

Each pipeline deploys its own services only when it runs on `develop`. Merging a pull request into `develop` triggers the corresponding deployment. Start PostgreSQL, MinIO, and RabbitMQ separately using the infrastructure command above.

The Jenkins agent needs the Docker CLI, Docker Compose v2, access to the Docker daemon, and read access to `/etc/django/*`. Create `nimbus_default` before running the jobs. Public repositories can be checked out directly. Configure Jenkins credentials for any private repository.

The API pipeline uses `--no-deps` to deploy only the API service. All containers join `nimbus_default`.
