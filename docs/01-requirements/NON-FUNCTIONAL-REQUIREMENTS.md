# Non-Functional Requirements — ShipFlow

**Document ID**: `DOC-NFR-001`  
**Phase**: Phase 2 — Requirements  
**Status**: Approved Specification Baseline  

---

| NFR ID | Category | Requirement | Target / Verification |
| :--- | :--- | :--- | :--- |
| `NFR-SEC-001` | **Tenant Isolation** | Zero cross-tenant data leakage across API queries, SignalR broadcasts, file downloads, and reports. | Global EF Core query filters + integration tests simulating cross-tenant access (`403`/`404`). |
| `NFR-SEC-002` | **Authentication** | Passwords hashed with ASP.NET Core Identity PBKDF2; JWT signed with ≥256-bit secret; refresh tokens hashed at rest and rotated on every use. | Unit + API security tests verify reuse detection revokes token family. |
| `NFR-SEC-003` | **Transport & Secrets** | HTTPS enforced in non-local environments; zero hard-coded secrets in source control (`UserSecrets` / env vars / key vault). | Config inspection & startup validation. |
| `NFR-SEC-004` | **Upload & Rate Limiting** | POD signatures/photos validated by extension, MIME type, and size limit (≤ 5 MB); public tracking and auth endpoints protected by rate limiting. | API integration tests for oversized/invalid files and rate-limit responses (`429`). |
| `NFR-PERF-001` | **API Latency** | Standard CRUD & barcode scan endpoints respond in `< 300 ms` p95 under normal load; tracking lookup `< 200 ms` p95. | Proper SQL Server composite indexes (`CompanyId`, `AwbNumber`, `Status`, `CreatedAtUtc`). |
| `NFR-PERF-002` | **Pagination** | All list endpoints enforce bounded server-side pagination (default page size `20`, max `100`). | API standards compliance across all list controllers. |
| `NFR-REL-001` | **Transactional Integrity** | Multi-entity operations (booking + AWB + tracking + invoice; manifest close; POD completion) execute inside explicit database transactions. | SQL Server ACID transactions + EF Core execution strategy. |
| `NFR-REL-002` | **Offline Resilience** | Mobile app retains queued operations across app restarts via SQLite and handles intermittent connectivity without duplicate server mutations. | Mobile SQLite queue & idempotent sync integration tests. |
| `NFR-AUD-001` | **Auditability & UTC** | All timestamps persisted in UTC; `ShipmentTracking` and `AuditLogs` are append-only. | Schema inspection + domain unit tests. |
| `NFR-MNT-001` | **Maintainability** | Modular Monolith cleanly separates Domain, Application, Infrastructure, and API layers; provider integrations abstracted behind interfaces. | Solution architecture dependency checks & unit test isolation. |
| `NFR-OBS-001` | **Observability** | Structured logging (Serilog) with `CorrelationId`, `CompanyId`, `BranchId`, and `UserId` enrichment + `/health` endpoints. | Verified in API startup & health endpoint tests. |
