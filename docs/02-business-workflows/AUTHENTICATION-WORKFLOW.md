# Authentication, Onboarding & Subscription Workflows — ShipFlow

**Document ID**: `DOC-WF-002`  
**Workflows Covered**: `WF-AUTH-001`, `WF-ONB-001`, `WF-SUB-001`  

---

## 1. Authentication & Refresh Token Rotation (`WF-AUTH-001`)
1. User submits credentials (`Email`, `Password`, optional `PortalScope`: `Admin`, `Customer`, `Mobile`, `SuperAdmin`) to `POST /api/v1/auth/login`.
2. Backend validates credentials via ASP.NET Core Identity, verifies account lock status, tenant activation/subscription status (for tenant users), and role portal eligibility (`ROLE-PLAT-01` isolated to Super Admin).
3. Server issues:
   - **Access Token (JWT, 15 min)**: Claims include `sub` (`UserId`), `company_id` (null for SuperAdmin), `branch_ids` (comma/JSON claim), `roles`, `permissions`, `portal_scope`, `jti`.
   - **Refresh Token (cryptographically random 64 bytes, 14–30 days)**: Stored hashed (`SHA-256`) in `RefreshTokens` with `TokenFamilyId`, `ExpiresAtUtc`, `DeviceInfo`.
4. On `POST /api/v1/auth/refresh`:
   - Server hashes incoming token and looks up record.
   - If `RevokedAtUtc != null` (**reuse attack detected**): immediately revoke the entire `TokenFamilyId`, write security `AuditLog`, return `401 Unauthorized`.
   - If valid & unexpired: mark old token `UsedAtUtc`/`RevokedAtUtc`, issue new JWT + new Refresh Token in the same `TokenFamilyId`.
5. On `POST /api/v1/auth/logout`: revoke current refresh token family.

---

## 2. Company Registration & Tenant Onboarding (`WF-ONB-001`)
1. Prospective company submits registration (`CompanyName`, `LegalName`, `AdminEmail`, `Phone`, `Country`, `CurrencyCode`, `TaxRegistrationNo`, `RequestedPlanId`, `InitialBranchName`).
2. System creates `Company` (`Status = PENDING_APPROVAL`), initial `CompanySubscription` (`PENDING`), and pending admin user (`IsActive = false`).
3. Super Admin reviews pending registrations in Super Admin Portal:
   - **Approve**: `Company.Status = ACTIVE`, provisions default `CompanySettings` (divisor `5000`, POD defaults, AWB prefix), seeds default role templates (`Company Owner`..`Support Staff`), activates initial `Branch` + `Warehouse`, activates `Company Owner` user, sends onboarding email.
   - **Reject**: `Company.Status = REJECTED` with reason logged and notification sent.

---

## 3. Subscription Lifecycle (`WF-SUB-001`)
- **Quota Checks**: Creating a new `Branch`, `User`, or monthly `Shipment` checks `SubscriptionPlans` limits (`MaxBranches`, `MaxUsers`, `MaxMonthlyShipments`).
- **Upgrades / Downgrades**: Plan upgrades apply immediately (prorated or full cycle invoice); downgrades validate current usage <= target plan quotas or schedule for next cycle.
- **Expiry & Grace (`BR-DEC-005`)**:
  - Past `EndDateUtc`: status becomes `GRACE_PERIOD` for 7 days (new bookings blocked with `SUBSCRIPTION_GRACE_BOOKING_BLOCKED`; active shipments can still be delivered/settled).
  - After 7 days unpaid: status becomes `SUSPENDED` (read-only access, all operational mutations blocked).
