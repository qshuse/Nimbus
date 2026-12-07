# Nimbus API

> **File management, role-based access control, and document indexing.**
>
> Nimbus lets the web application store, find, and download files. NimbusRAG synchronizes document content with LightRAG for search and Q&A.

![Technology stack: ASP.NET Core 11, PostgreSQL 17, MinIO, RabbitMQ, and Redis](docs/images/technology-stack.svg)

[Tiếng Việt](README.md) · **English**

**Contents** · [Features](#key-features) · [Architecture](#system-architecture) · [File workflows](#file-workflows) · [Access control](#authentication-and-authorization) · [Requirements](#environment-requirements) · [Run locally](#run-locally) · [Source layout](#source-code-layout)

---

## Key features

- 📁 **File management.** Upload directly or split large files into parts. Find files by metadata and download them through the API or with a presigned URL.
- 🔎 **Document indexing.** Upload and deletion events travel through RabbitMQ so NimbusRAG can update LightRAG in the background.
- 🔐 **Role-based access control.** Manage permissions for file reads, uploads, downloads, deletions, and administrative actions.

## System architecture

```mermaid
flowchart LR
    Client["nimbus-web / Client"] --> API["Nimbus API"]
    API --> MinIO["MinIO<br/>File contents"]
    API --> DB["PostgreSQL<br/>Metadata, permissions, and outbox"]
    API --> Redis["Redis<br/>Permission cache and revoked tokens"]
    classDef client fill:#183B59,stroke:#63ABE1,color:#F5FAFF
    classDef service fill:#0D4259,stroke:#55C3DB,color:#F5FCFF,stroke-width:2px
    classDef storage fill:#282E4D,stroke:#92A2E5,color:#F5F6FF
    class Client client
    class API service
    class MinIO,DB,Redis storage
    linkStyle default stroke:#7589A6,stroke-width:1.7px
```

| Project | Responsibilities |
| --- | --- |
| [Nimbus.API](Nimbus.API) | Accepts requests, handles authentication and authorization, and returns responses. |
| [Nimbus.Domain](Nimbus.Domain) | Defines entities, data contracts, events, and permission types. |
| [Nimbus.Infrastructure](Nimbus.Infrastructure) | Runs application workflows and integrates PostgreSQL, MinIO, RabbitMQ, and Redis. |

`nimbus-web` and `NimbusRAG` live in separate repositories. See how to run them together in the [full stack guide](PROJECT_GUIDE.md).

## File workflows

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

| Operation | How data moves through the system |
| --- | --- |
| **Upload** | Clients send files through Nimbus or upload parts directly to MinIO using presigned URLs. When an upload completes, Nimbus saves the metadata and `file.uploaded` in the same PostgreSQL transaction. |
| **Index** | The publisher sends events from the outbox to RabbitMQ. The worker reads the original from MinIO, converts it to Markdown, and sends it to LightRAG. The outbox supports retries after a temporary RabbitMQ outage. The worker handles duplicate events. |
| **Find and download** | Nimbus reads metadata from PostgreSQL. Clients download file contents through the API or with an expiring presigned URL. |
| **Delete** | Nimbus marks the metadata as deleted and records `file.deleted` in the same transaction, then calls MinIO to clean up the file. The worker removes the corresponding document from LightRAG. |

## Authentication and authorization

```mermaid
flowchart LR
    User["User"] -->|Assigned| Role["Role"]
    Role -->|Grants| Permission["Permission"]
    classDef identity fill:#183B59,stroke:#63ABE1,color:#F5FAFF
    classDef role fill:#282E4D,stroke:#92A2E5,color:#F5F6FF
    classDef permission fill:#224337,stroke:#68B59B,color:#F1FFF8
    class User identity
    class Role role
    class Permission permission
    linkStyle default stroke:#7589A6,stroke-width:1.7px
```

JWTs authenticate users. Each protected operation checks its required permission through RBAC. A user can have multiple roles and receives the combined grants from those roles.

- **File permissions.** `Files:Read` allows reading metadata, `Files:Upload` allows uploads, and `Files:Download` allows downloads.
- **Administrative permissions.** `Users:Manage` and `Roles:Manage` grant separate administrative capabilities. The `*:*` pair grants full access.
- **Permission cache and token revocation.** PostgreSQL stores accounts, roles, and permissions. Redis caches permissions and tracks revoked tokens. Changes to role assignments or grants invalidate affected permission cache entries.

## Environment requirements

| Component | Requirement |
| --- | --- |
| Docker and Docker Compose v2 | Start Docker before using Compose to run the API, PostgreSQL, MinIO, and RabbitMQ. |
| Redis | Use an existing Redis instance the API container can reach or start one in step 2 below. |
| .NET 11 SDK | Required when building or running the API directly on the host. The base SDK version is `11.0.100` in [`global.json`](global.json). |
| Host ports | For the default Compose setup, keep ports `5112` (API), `5432` (PostgreSQL), `9000` and `9001` (MinIO), and `5672` and `15672` (RabbitMQ) available. |

## Run locally

### 1. Prepare local configuration

From the repository root, copy [`.env.example`](.env.example) to `.env` if the file is missing, then fill in the local settings.

### 2. Start infrastructure services

```sh
docker compose up -d postgres minio rabbitmq
```

Redis runs separately. Set `REDIS_CONNECTION_STRING` to a Redis address the API container can reach. To start a new Redis instance at the default `redis:6379` address, run this command.

```sh
docker run -d --name nimbus-redis --network nimbus_default --network-alias redis -v nimbus_redis_data:/data redis:7-alpine redis-server --appendonly yes --appendfsync everysec
```

### 3. Start the API

```sh
docker compose up -d --build api
docker compose ps
```

View the API contract when running in Development. [Swagger UI](http://localhost:5112/swagger) · [Example requests](Nimbus.API/Nimbus.API.http)

## Source code layout

```text
Nimbus/
├── Nimbus.API/                    # HTTP API
│   ├── Authorization/             # RBAC enforcement
│   ├── Controllers/               # HTTP request handlers
│   ├── Filters/                   # Request validation
│   ├── Middlewares/               # Centralized exception handling
│   ├── Models/Requests/           # HTTP-specific request models
│   └── Program.cs                 # API startup and configuration
├── Nimbus.Domain/                 # Shared models and contracts
│   ├── Common/                    # Response models
│   ├── Constants/                 # Error codes and RabbitMQ names
│   ├── Dtos/                      # File, authentication, and access DTOs
│   ├── Entities/                  # Data entities
│   ├── Enums/                     # File states and permission types
│   ├── Events/                    # File lifecycle events
│   ├── Exceptions/                # Application exceptions
│   ├── Repositories/Interfaces/   # Repository contracts
│   └── Settings/                  # Typed application settings
├── Nimbus.Infrastructure/         # Application logic and integrations
│   ├── Data/                      # PostgreSQL DbContext
│   │   ├── Configurations/        # EF Core entity mappings
│   │   └── Migrations/            # Database schema changes
│   ├── Extensions/                # Dependency registration and HTTP helpers
│   ├── Mappings/                  # File entity-to-DTO mappings
│   ├── Messaging/                 # RabbitMQ and outbox publishing
│   ├── Repositories/              # Data access implementations
│   ├── Services/                  # File, authentication, and management logic
│   │   └── Interfaces/            # Service contracts
│   └── Storage/                   # MinIO object storage
└── Nimbus.slnx                    # .NET solution for the three projects
```

## Developer documentation

| Document | Contents |
| --- | --- |
| [PROJECT_GUIDE.md](PROJECT_GUIDE.md) | Architecture and startup steps for the full stack. |
| [AGENTS.md](AGENTS.md) | Source conventions, .NET build commands, and EF Core migrations. |
| [DEPLOYMENT.md](DEPLOYMENT.md) | Deployment with Docker Compose and Jenkins. |
| [CONTRIBUTING.md](CONTRIBUTING.md) | Branch and commit conventions. |
