# ADR-002: Shared Database Multi-Tenancy with Mandatory `CompanyId` & EF Core Global Query Filters

- **Status**: Accepted
- **Date**: 2026-12-02
- **Context**: ShipFlow is a commercial multi-tenant SaaS serving SMEs to multi-branch logistics firms where provisioning separate databases per tenant increases migration overhead, cost, and connection pool fragmentation.
- **Decision**: Use a shared SQL Server database where all tenant-owned tables include `CompanyId` (indexed as leading key), enforced via `ICurrentTenantService`, EF Core Global Query Filters, and a `SaveChanges` tenant-guard interceptor.
- **Consequences**: Cost-effective SaaS hosting and unified migrations; requires strict discipline (never `IgnoreQueryFilters()` outside SuperAdmin/PublicTracking projections with explicit justification) and explicit cross-tenant integration tests (`TEST-TEN-001`).
