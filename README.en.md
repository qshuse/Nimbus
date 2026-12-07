# Nimbus API

[Tiếng Việt](README.md) · **English**

Nimbus is the file management and access control backend for the Nimbus system. The web application uses it to upload, find, and download files. The NimbusRAG worker synchronizes changes with LightRAG for document search and Q&A.

## System architecture

```mermaid
flowchart TD
    Web["nimbus-web or an integration client"] --> API["Nimbus API · ASP.NET Core"]
    API --> MinIO["MinIO · File contents"]
    API --> DB["PostgreSQL · Metadata, permissions, and outbox"]
    API --> Redis["Redis · Permission cache and token revocation"]
    DB --> Publisher["Outbox Publisher"]
    Publisher --> RabbitMQ["RabbitMQ"]
    RabbitMQ --> Worker["NimbusRAG worker"]
    Worker -->|Reads original files| MinIO
    Worker --> LightRAG["LightRAG · Document index"]
```

| Project | Responsibilities |
| --- | --- |
| [Nimbus.API](Nimbus.API) | Accepts requests, handles authentication and authorization, and returns responses. |
| [Nimbus.Domain](Nimbus.Domain) | Defines shared entities, data contracts, events, and permission types. |
| [Nimbus.Infrastructure](Nimbus.Infrastructure) | Runs application workflows and integrates PostgreSQL, MinIO, RabbitMQ, and Redis. |

`nimbus-web` and `NimbusRAG` live in separate repositories. The [full stack guide](PROJECT_GUIDE.md) explains how the components run together.

## File workflows

1. **Upload.** Clients can send files through Nimbus or upload individual parts directly to MinIO using presigned URLs. When the upload completes, Nimbus saves its metadata and the `file.uploaded` event in the same PostgreSQL transaction.
2. **Index.** A background process reads the outbox and publishes events to RabbitMQ. The worker reads the original file from MinIO, converts it to Markdown, and sends the result to LightRAG. The outbox lets the publisher retry after a temporary RabbitMQ outage. The worker needs to handle duplicate events when a delivery is retried.
3. **Find and download.** Nimbus reads file metadata from PostgreSQL. Clients can stream the file through the API or download it directly from MinIO using an expiring presigned URL.
4. **Delete.** Nimbus marks the metadata as deleted and writes `file.deleted` to the outbox in the same transaction, then calls MinIO to clean up the file. The worker consumes the event and removes the corresponding document from LightRAG.

## Authentication and authorization

Nimbus uses JWTs to identify users and role-based access control (RBAC) to decide which actions they can perform. PostgreSQL stores accounts, roles, and permissions. Redis caches permissions and tracks revoked tokens.

- **Users → Roles → Permissions.** A user can have multiple roles. Their effective permissions are the combined grants from those roles.
- **Permissions pair a function with an action.** For example, `Files:Read` allows reading file metadata and `Files:Upload` allows uploads. `Users:Manage` and `Roles:Manage` are separate administrative permissions. The `*:*` pair grants full access.
- **Permissions are checked per request.** Each protected operation requires its corresponding permission. Role or permission changes invalidate affected cache entries, and signing out revokes the current token.

## Run locally

You need Docker and Docker Compose v2. From the repository root, copy [`.env.example`](.env.example) to `.env` if the file is missing, then fill in your local configuration.

```sh
docker compose up -d postgres minio rabbitmq
```

Redis runs separately. Set `REDIS_CONNECTION_STRING` to a Redis address the API container can reach. To start a new local Redis instance at the sample configuration's `redis:6379` address, run the following command.

```sh
docker run -d --name nimbus-redis --network nimbus_default --network-alias redis -v nimbus_redis_data:/data redis:7-alpine redis-server --appendonly yes --appendfsync everysec
```

```sh
docker compose up -d --build api
docker compose ps
```

View the API contract in [Swagger UI](http://localhost:5112/swagger) when running in Development. See [Nimbus.API.http](Nimbus.API/Nimbus.API.http) for example requests.

## Developer documentation

- Source conventions, .NET build commands, and EF Core migrations. [AGENTS.md](AGENTS.md)
- Docker Compose and Jenkins deployment. [DEPLOYMENT.md](DEPLOYMENT.md)
- Branch and commit conventions. [CONTRIBUTING.md](CONTRIBUTING.md)
