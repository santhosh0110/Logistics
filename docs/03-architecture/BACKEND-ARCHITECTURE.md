# Backend Architecture — ShipFlow

**Document ID**: `DOC-ARCH-002`  
**Phase**: Phase 3 — Architecture  

---

## 1. Solution & Layering (`ShipFlow.sln`)
1. **`ShipFlow.Domain`**: Entities, value objects, enums (19 `ShipmentStatus`, `PaymentStatus`, `PodRequirementFlags`), domain exceptions, and `IShipmentStateMachine` rules. Zero external NuGet dependencies.
2. **`ShipFlow.Application`**: Use-case services, DTOs, FluentValidation/validation rules, `ICurrentTenantService`, `ICurrentUserService`, `IDateTimeProvider`, provider interfaces (`IEmailSender`, `IPaymentGateway`, `IBarcodeGenerator`, `IFileStorage`, `IPdfGenerator`), and state machine orchestration.
3. **`ShipFlow.Infrastructure`**: EF Core `ShipFlowDbContext`, entity configurations, migrations, SQL Server repositories/unit-of-work, ASP.NET Core Identity, JWT/refresh token generator, Serilog setup, SignalR broadcaster, and local/dev provider implementations.
4. **`ShipFlow.Api`**: Versioned REST Controllers (`/api/v1/*`), SignalR Hubs, global exception handler (`ProblemDetails`), rate limiting, Swagger/OpenAPI, health checks (`/health`).
5. **`ShipFlow.Tests`**: Unit tests, state machine tests, SQL Server / InMemory / SQLite integration tests, tenant-isolation tests, and API `WebApplicationFactory` tests.

---

## 2. Cross-Cutting Pipeline
- **Request Flow**: CorrelationId -> Exception Handling Middleware -> HTTPS/CORS -> Rate Limiter -> JWT Auth -> Tenant/Subscription Guard Middleware -> Endpoint Authorization -> FluentValidation -> Application Service (Transaction) -> DTO Response.
- **Transactional Integrity**: `IDbContextTransaction` wraps multi-step writes (e.g., booking + AWB + tracking; manifest closure; POD + COD + delivery).
- **Real-Time SignalR**: `LogisticsHub` maps authenticated users to `tenant:{CompanyId}` and `branch:{BranchId}` groups strictly from server claims.
