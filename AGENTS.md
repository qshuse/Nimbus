# Nimbus contributor guide

Nimbus is a controller-based ASP.NET Core API for file storage and access management. `Nimbus.slnx` contains three projects targeting `net11.0`. Use the .NET 11 SDK specified in `global.json`.

## Project structure

| Project | Responsibilities |
| --- | --- |
| `Nimbus.Domain` | Entities, DTOs, enums, events, settings, response models, error codes, and repository interfaces. Keep this project independent of ASP.NET Core, EF Core, and external clients. |
| `Nimbus.Infrastructure` | Service implementations and their interfaces, repository implementations, EF Core mappings and migrations, MinIO storage, RabbitMQ messaging, the LightRAG HTTP client used for chat, and Redis-backed authentication and permission support. |
| `Nimbus.API` | Controllers, HTTP request models, authorization filters, model validation, exception handling, and application startup in `Program.cs`. |

`Nimbus.API` references both other projects. `Nimbus.Infrastructure` references `Nimbus.Domain`. Keep ASP.NET-specific request models such as those using `IFormFile` in `Nimbus.API/Models/Requests`. Put shared request and response DTOs in the corresponding feature folder under `Nimbus.Domain/Dtos`.

## C# style

- Use file-scoped namespaces that match the project and folder, four-space indentation, and braces on their own lines for types and multiline blocks.
- Use PascalCase for types and public members, `I` prefixes for interfaces, camelCase for locals and parameters, and `_camelCase` for private fields. Use `readonly` for fields whose values are fixed after initialization.
- Follow the surrounding constructor style. File storage classes use explicit constructors and readonly fields. Newer auth and user classes also use primary constructors.
- Use nullable annotations to reflect optional values. Follow existing DTOs by using records for response data and classes or records for bound request models, without validation attributes.
- Use the `Async` suffix for asynchronous service and repository methods. Pass the caller's `CancellationToken` through database, storage, and messaging calls. Follow the local convention for `ct` or `cancellationToken`.

## API and service changes

- Keep controllers focused on HTTP binding, authorization, and response mapping. Put operation logic in infrastructure services. File endpoints use `BaseController` and `IServiceManager.FileObject`. Auth, user, and chat endpoints inject their service interfaces directly. Chat replies stream LightRAG's NDJSON through `IChatService`, which stores the question and the final answer in `chat_conversations` and `chat_messages`.
- Use `ApiResponse<T>` for JSON successes and `PagedApiResponse<T>` for paginated results. Match the HTTP status to the status in the response envelope and keep downloads as streamed file responses. Update Swagger response metadata when an endpoint contract changes.
- Validate requests with FluentValidation: add an `AbstractValidator<T>` for each bound request model under `Nimbus.API/Validators/<Feature>`. Validators are registered automatically from the API assembly. `FluentValidationFilter` runs them and formats failures, and `ModelStateValidationFilter` handles binding errors such as malformed bodies or oversized uploads. Raise expected service errors with `AppException` and a `ReturnCodes` entry so `GlobalExceptionHandler` formats them consistently.
- Apply `[RequirePermission]` to endpoints that require an RBAC permission. Follow existing attributes such as `[RequirePermission(PermissionFunction.Files, PermissionAction.Upload)]`. Keep JWT, permission caching, and token revocation in the existing auth services and registration. Register new dependencies in `Nimbus.Infrastructure/Extensions/ServiceCollectionExtensions.cs`.

## Persistence, storage, and events

- Follow the persistence pattern of the feature you are editing. File operations use `IRepositoryManager` and its shared `SaveChangesAsync`. Auth and user management services use `IApplicationDbContext`. Use projections or `AsNoTracking()` for read-only queries where appropriate.
- Put EF Core entity mappings in `Nimbus.Infrastructure/Data/Configurations` and migrations in `Nimbus.Infrastructure/Data/Migrations`. Preserve `BaseEntity` soft-delete filtering and UTC timestamps when changing persistence behavior.
- Route MinIO operations through `IObjectStorage`. Keep direct uploads and server-proxied or presigned multipart uploads compatible with the existing size limits, part validation, and file status transitions.
- Save `file.uploaded` and `file.deleted` outbox entries with the corresponding file metadata change in the same database transaction. Let `OutboxPublisherService` publish them. Preserve the snake_case event payload, the event ID as the RabbitMQ message ID, and the shared queue used by the NimbusRAG worker.

## Build and verification

Run these commands from the repository root with the SDK from `global.json`.

```sh
dotnet restore Nimbus.slnx
dotnet build Nimbus.slnx --no-restore
```

For local integration checks, configure `.env` using `.env.example` and run `docker compose up -d --build`. Compose starts PostgreSQL, MinIO, RabbitMQ, and the API. Redis is configured separately. Use `Nimbus.API/Nimbus.API.http` or Swagger in Development to exercise affected endpoints with the appropriate bearer token. The solution currently has no automated test project.

For EF Core schema changes, generate the migration and review it together with the model snapshot.

```sh
dotnet ef migrations add <Name> -p Nimbus.Infrastructure -s Nimbus.API -o Data/Migrations
```

See [README.md](README.md) and [PROJECT_GUIDE.md](PROJECT_GUIDE.md) for local setup and API flows, [DEPLOYMENT.md](DEPLOYMENT.md) for deployment, and [CONTRIBUTING.md](CONTRIBUTING.md) for branch and commit conventions.
