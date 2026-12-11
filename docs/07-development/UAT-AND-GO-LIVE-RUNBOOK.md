# UAT Demo, Verification & Production Go-Live Runbook — ShipFlow

**Document ID**: `DOC-DEV-003`  
**Phase**: Version 2.0 Global Release (`SF-017`–`SF-021`)  
**Last Updated**: 2026-12-11  

---

## 1. Local Development & UAT Launch Guide

### Prerequisites
- `.NET 10 SDK` (`10.0.404+`) + `.NET MAUI` / Android workloads
- `Node.js v22+` & `npm 10+`
- `SQL Server` (`localhost`, database `ShipFlowDb` migrated via EF Core)

### Step 1 — Start Backend API (`http://localhost:5000`)
Set non-hardcoded UserSecrets or environment variables before booting UAT demo seed:
```powershell
dotnet user-secrets --project src/backend/ShipFlow.Api set "Jwt:SigningKey" "<min-32-char-secret>"
dotnet user-secrets --project src/backend/ShipFlow.Api set "Seed:SuperAdminEmail" "superadmin@shipflow.io"
dotnet user-secrets --project src/backend/ShipFlow.Api set "Seed:SuperAdminPassword" "<strong-password>"
dotnet user-secrets --project src/backend/ShipFlow.Api set "Seed:EnableDemoData" "true"
dotnet user-secrets --project src/backend/ShipFlow.Api set "Seed:DemoAdminEmail" "ops@apexdemo.io"
dotnet user-secrets --project src/backend/ShipFlow.Api set "Seed:DemoAdminPassword" "<strong-password>"
dotnet run --project src/backend/ShipFlow.Api --urls http://localhost:5000
```

### Step 2 — Start All 3 Web Portals
- **Admin Portal** (`http://localhost:5173`): `Set-Location src/web-admin; npm run dev`
- **Customer Portal & Public Tracker** (`http://localhost:5174`): `Set-Location src/web-customer; npm run dev`
- **Super Admin Portal** (`http://localhost:5175`): `Set-Location src/web-superadmin; npm run dev`

### Step 3 — Launch `.NET MAUI` Mobile App
- **Android Emulator** (uses `http://10.0.2.2:5000` by default):
  `dotnet build src/mobile/ShipFlow.Mobile/ShipFlow.Mobile.csproj -t:Run -f net10.0-android`
- **Windows Desktop**:
  `dotnet build src/mobile/ShipFlow.Mobile/ShipFlow.Mobile.csproj -t:Run -f net10.0-windows10.0.19041.0`

---

## 2. UAT Scenario Walkthrough Checklist

1. **Tenant Onboarding (`SF-009`)**: Submit Company registration in Admin Portal -> Approve in Super Admin Portal (`http://localhost:5175`) -> Verify active subscription quota.
2. **Master Setup & Booking (`SF-010`)**: Create Destination Branch, Service Type, Zone Rate Card, and Customer in Admin Portal -> Book parcel (`CREDIT_ACCOUNT` or `COD`) -> Confirm AWB and verify anonymous `/track/:awb` hides customer phone/address/financial amounts (`BR-TEN-006`).
3. **Field Mobile Offline & Hub Flow (`SF-011`, `SF-015`)**: Assign pickup -> Turn off Android network -> Confirm pickup in `ShipFlow.Mobile` -> Verify `OfflineSyncQueue` displays `PENDING` -> Restore connectivity -> Tap **Sync Now** -> Confirm backend status transitions to `PICKED_UP` and `SyncHistoryLogs` records `SYNCED`.
4. **Warehouse, Bagging, Manifest & Transit (`SF-011`, `SF-012`)**: Scan origin receive (verify duplicate scan notice on second scan `BR-SHIP-004`) -> Sort -> Bag & Seal -> Create/Close/Dispatch Manifest -> Log Transit Checkpoint -> Receive at Destination Hub.
5. **Delivery, POD, Failure & RTO (`SF-012`)**: Assign OFD -> Verify failed attempt rejects missing reason (`400`) -> Reattempt -> Capture OTP + Signature Pad + Photo + GPS + COD -> Confirm `DELIVERED` while `PaymentStatus` remains independent (`BR-FIN-001`).
6. **Billing & 2-Step COD (`SF-013`)**: Consolidate customer invoice -> Export PDF -> Complete online checkout / webhook payment -> Settle COD at branch -> Remit to shipper.
7. **Multi-Currency FX & Cross-Border Customs (`SF-018`–`SF-020`)**: Configure tenant FX rate (e.g. `EUR -> USD`) -> Book international parcel with HS code, `DDP`/`DAP` Incoterm, and declared customs value -> Verify duty calculation and currency snapshot on invoice -> Advance via `CUSTOMS_CLEARANCE` / `CUSTOMS_HELD` / release (from Web Admin or offline Mobile Customs Checkpoint scan) -> Generate Commercial Invoice & 4×6 Thermal Label.
8. **i18n / RTL, Dark Mode, Timezone & Imperial Units (`BR-GLB-001`)**: Switch between `en`, `es`, `fr`, `de`, `ar` (RTL layout flip across Web & MAUI `FlowDirection`), and `hi`, toggle Dark Mode, switch IANA timezone & `METRIC`/`IMPERIAL` (`kg`/`lb`) weights, and verify persistence via `PUT /api/v1/auth/me/preferences`.
9. **White-Label Branding & PII-Safe Tracking (`BR-GLB-004`)**: Set tenant primary/accent hex colors, logo URL, and support domain -> Confirm `/track/:awb` renders tenant branding while hiding phone numbers, addresses, and financial charges.
10. **Enterprise API Keys, HMAC Webhooks & GDPR (`BR-GLB-005`)**: Provision tenant `X-Api-Key` (SHA-256 stored) and `WebhookSubscription` -> Trigger shipment booking/status update -> Verify signed `WebhookDeliveryLog` HMAC-SHA256 payload -> Execute GDPR customer PII export & irreversible anonymization while retaining immutable fiscal ledgers.

---

## 3. SQL Server Backup, Restore & Rollback Verification

Before any production schema change:
```sql
BACKUP DATABASE [ShipFlowDb]
TO DISK = N'S:\Backups\ShipFlowDb_PreDeploy.bak'
WITH INIT, COMPRESSION, CHECKSUM;
RESTORE VERIFYONLY FROM DISK = N'S:\Backups\ShipFlowDb_PreDeploy.bak';
```
If rollback is required, roll back EF migrations (`dotnet ef database update <PreviousMigration>`) or restore `[ShipFlowDb]` from verified `.bak` backup before restarting the previous application build.

---

## 4. Production Go-Live Readiness Checklist

- [ ] Replace placeholder `__REPLACE_WITH_*__` keys in `appsettings.Production.json` via Azure Key Vault / environment variables (`Jwt:SigningKey`, `ConnectionStrings:DefaultConnection`).
- [ ] Enforce HTTPS (`UseHsts`, TLS 1.2/1.3) behind reverse proxy and restrict `Cors:AllowedOrigins` to production HTTPS domains.
- [ ] Disable `Seed:EnableDemoData` (`false`) in production configuration.
- [ ] Verify `/health` returns `200 Healthy` and Serilog rolling logs write with `CorrelationId`, `CompanyId`, and `UserId` enrichment.
- [ ] Confirm automated full regression passes (`dotnet test` + all 3 `npm run build && npm test` + `.NET MAUI` Android/Windows builds).
