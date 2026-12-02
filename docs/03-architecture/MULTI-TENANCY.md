# Multi-Tenancy Architecture — ShipFlow

**Document ID**: `DOC-ARCH-005`  
**Phase**: Phase 3 — Architecture  

---

## 1. Isolation Strategy: Shared Database with Mandatory `CompanyId` + Global Query Filters
- Every tenant-owned entity implements `ITenantEntity { Guid CompanyId { get; set; } }`.
- `ICurrentTenantService` resolves `CompanyId` strictly from the validated JWT `company_id` claim (`BR-TEN-003`).
- `ShipFlowDbContext.OnModelCreating` configures EF Core **Global Query Filters**:
  ```csharp
  modelBuilder.Entity<T>().HasQueryFilter(e => e.CompanyId == _currentTenantService.CompanyId);
  ```
- **SaveChanges Interceptor**: Automatically stamps `CompanyId` on new `ITenantEntity` rows from `ICurrentTenantService` and throws `TenantIsolationException` if an entity attempts to mutate `CompanyId` or write for a mismatched tenant.
- **Super Admin Scope**: Super Admin tokens have `portal_scope = SuperAdmin` and `company_id = null`. Super Admin endpoints query only `Platform` tables (`Companies`, `SubscriptionPlans`, `CompanySubscriptions`, `PlatformMetrics`, `SupportTickets`) and cannot invoke tenant operational endpoints (`BR-DEC-012`).
- **Defense in Depth**: All composite indexes lead with `CompanyId`; all by-ID queries check both `Id` and `CompanyId` (returning `404`/`403` on mismatch).
- See `decisions/ADR-002-SHARED-DB-TENANT-ISOLATION.md`.
