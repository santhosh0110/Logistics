# API Standards, Security, Versioning & Error Handling — ShipFlow

**Document ID**: `DOC-API-001`  
**Phase**: Phase 5 — API & UI/UX Design  

---

## 1. Versioning & Base Route
- URL path versioning: `/api/v1/...`
- All payloads use `camelCase` JSON with ISO-8601 UTC timestamps (`2026-12-02T07:30:00Z`).
- Never return EF Core entities directly; always map to explicit Request/Response DTOs.

## 2. Standard Pagination & Filtering
```json
{
  "items": [],
  "page": 1,
  "pageSize": 20,
  "totalCount": 142,
  "totalPages": 8
}
```
Query params: `?page=1&pageSize=20&search=...&sortBy=bookedAtUtc&sortDir=desc` (server caps `pageSize <= 100`).

## 3. Standard Error Format (RFC 7807 `ProblemDetails`)
```json
{
  "type": "https://shipflow.io/errors/invalid-state-transition",
  "title": "Invalid Shipment State Transition",
  "status": 409,
  "detail": "Cannot transition shipment SF202600001 from BOOKED to DELIVERED.",
  "errorCode": "INVALID_STATE_TRANSITION",
  "traceId": "00-..."
}
```
- `400`: FluentValidation / domain input errors (`VALIDATION_ERROR`)
- `401`: Missing/expired/revoked JWT (`UNAUTHORIZED`)
- `403`: Role, permission, branch, or tenant isolation violation (`FORBIDDEN`, `BRANCH_AUTHORIZATION_DENIED`, `SUBSCRIPTION_BLOCKED`)
- `404`: Entity missing or belongs to another tenant (`NOT_FOUND`)
- `409`: Invalid state transition, sealed bag/closed manifest mutation, concurrency `RowVersion` conflict (`CONFLICT`)
- `429`: Rate limit exceeded (`RATE_LIMITED`)

## 4. Security & Idempotency Headers
- `Authorization: Bearer <jwt>`
- `Idempotency-Key: <guid>` on critical mutations (booking, scans, bag seal, manifest close, delivery confirm, payments, mobile sync).
- File uploads (`POST /api/v1/proof-of-delivery/{shipmentId}/media`): `multipart/form-data`, whitelist `.jpg`, `.jpeg`, `.png`, `.webp`, max `5 MB`, MIME signature check.
