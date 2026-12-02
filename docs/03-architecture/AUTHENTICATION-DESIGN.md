# Authentication, Authorization & Integration Design — ShipFlow

**Document ID**: `DOC-ARCH-006`  
**Phase**: Phase 3 — Architecture  

---

## 1. Authentication Design (`AUTHENTICATION-DESIGN.md` Summary)
- **ASP.NET Core Identity** (`ApplicationUser : IdentityUser<Guid>`) with `CompanyId` (nullable only for `SuperAdmin`), `UserType` (`SuperAdmin | TenantStaff | Customer`), `IsActive`.
- **JWT Bearer** (HS256/RS256, 15-min expiry) + **Opaque Rotating Refresh Tokens** (SHA-256 hashed in `RefreshTokens`, family revocation on reuse).
- **Portal Scope Validation**: `Admin` login rejects `Customer`/`SuperAdmin`; `Customer` login rejects `SuperAdmin`; `SuperAdmin` login rejects tenant accounts.

## 2. Authorization Design (`AUTHORIZATION-DESIGN.md` Summary)
- **Permission Policies**: `[HasPermission("shipment.book")]`, `[HasPermission("warehouse.receive")]`, `[HasPermission("manifest.dispatch")]`, etc.
- **Branch Authorization Service (`IBranchAccessValidator`)**:
  - Checks whether user has company-wide scope (`HasAllBranchAccess = true` for `CompanyOwner`/`CompanyAdmin`/`OperationsManager` where configured) or explicit membership in `UserBranches` for the target `BranchId`.
  - Enforces origin vs. destination separation (`BR-TEN-005`): origin operations validate `OriginBranchId`, destination operations validate `DestinationBranchId`.

## 3. Provider-Independent Integration Interfaces (`INTEGRATION-DESIGN.md` Summary)
| Interface | Purpose | Initial Local/Dev Adapter | Future Production Adapter |
| :--- | :--- | :--- | :--- |
| `IEmailSender` | Transactional emails | `LoggingEmailSender` / local SMTP | SendGrid / SES / Postmark |
| `ISmsSender` | OTP & delivery SMS alerts | `LoggingSmsSender` | Twilio / MSG91 |
| `IWhatsAppSender` | Customer status updates | `LoggingWhatsAppSender` | Meta Cloud API / Twilio |
| `IPushNotificationSender` | Mobile agent alerts | `LoggingPushSender` | Firebase FCM / APNs |
| `IPaymentGateway` | Online booking & subscription checkout | `MockSignedPaymentGateway` | Stripe / Razorpay |
| `IBarcodeGenerator` | AWB 1D/QR label images | `LocalSvgBarcodeGenerator` | ZXing.Net / SkiaSharp |
| `IPdfGenerator` | Labels, manifests, invoices | `LocalHtmlPdfGenerator` | QuestPDF / Playwright |
| `IFileStorage` | POD photos, signatures, docs | `LocalEncryptedFileStorage` (validated path/MIME) | Azure Blob / S3 |
| `IMapsService` | Distance/geocoding/navigation URLs | `DeepLinkMapsService` | Google Maps / Mapbox |
