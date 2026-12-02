# Data Dictionary & Table Relationships — ShipFlow

**Document ID**: `DOC-DB-003`  
**Phase**: Phase 4 — Database Design  

---

## 1. Platform & Tenant Tables
- **`SubscriptionPlans`**: `Id`, `Code` (UQ), `Name`, `MonthlyPrice (18,2)`, `AnnualPrice (18,2)`, `MaxBranches`, `MaxUsers`, `MaxMonthlyShipments`, `IsActive`.
- **`Companies`**: `Id`, `CompanyCode` (UQ), `LegalName`, `DisplayName`, `AwbPrefix` (UQ, 2–5 chars), `ContactEmail`, `ContactPhone`, `Country`, `CurrencyCode`, `Status` (`PENDING_APPROVAL | ACTIVE | GRACE_PERIOD | SUSPENDED | REJECTED`), `CreatedAtUtc`.
- **`CompanySubscriptions`**: `Id`, `CompanyId` (FK), `PlanId` (FK), `BillingCycle` (`MONTHLY | ANNUAL`), `Status`, `StartDateUtc`, `EndDateUtc`, `GraceEndsAtUtc`, `NextBillingAmount (18,2)`.
- **`SubscriptionPayments`**: `Id`, `CompanyId` (FK), `SubscriptionId` (FK), `Amount (18,2)`, `GatewayRef`, `Status`, `PaidAtUtc`.
- **`CompanySettings`**: `Id`, `CompanyId` (UQ FK), `VolumetricDivisor (18,3)`, `TaxProfileName`, `TaxRatePercent (5,2)`, `MaxDeliveryAttempts`, `RequirePodOtp`, `RequirePodSignature`, `RequirePodPhoto`, `RequirePodGps`, `RequirePodReceiverName`.

## 2. Organization, Identity & RBAC Tables
- **`Branches`**: `Id`, `CompanyId` (FK), `BranchCode`, `Name`, `BranchType` (`ORIGIN | HUB | DESTINATION | ALL`), `City`, `State`, `PostalCode`, `ZoneCode`, `TimeZoneId`, `IsActive`. *(Unique: `CompanyId, BranchCode`)*
- **`Warehouses`**: `Id`, `CompanyId` (FK), `BranchId` (FK), `WarehouseCode`, `Name`, `IsActive`.
- **`AspNetUsers` (`Users`)**: Identity fields + `CompanyId` (nullable only for SuperAdmin), `UserType` (`SUPER_ADMIN | TENANT_STAFF | CUSTOMER`), `FullName`, `HasAllBranchAccess`, `IsActive`.
- **`Roles` / `Permissions` / `RolePermissions` / `UserRoles` / `UserBranches`**: Branch & permission mappings (`UserBranches`: `UserId, BranchId, CompanyId`).
- **`RefreshTokens`**: `Id`, `UserId` (FK), `TokenFamilyId`, `TokenHash`, `ExpiresAtUtc`, `RevokedAtUtc`, `ReplacedByTokenId`, `DeviceInfo`.

## 3. Customer & Pricing Tables
- **`Customers`**: `Id`, `CompanyId` (FK), `UserId` (nullable FK for portal login), `CustomerCode`, `Name`, `Email`, `Phone`, `CustomerType` (`RETAIL | B2B`), `TaxId`, `IsCreditApproved`, `CreditLimit (18,2)`, `CurrentBalance (18,2)`, `IsActive`.
- **`CustomerAddresses`**: `Id`, `CompanyId` (FK), `CustomerId` (FK), `Label`, `ContactName`, `ContactPhone`, `AddressLine1`, `AddressLine2`, `City`, `State`, `PostalCode`, `Country`, `IsDefault`.
- **`ServiceTypes`**: `Id`, `CompanyId` (FK), `Code`, `Name`, `VolumetricDivisorOverride (18,3 nullable)`, `EstimatedDaysMin`, `EstimatedDaysMax`, `IsActive`.
- **`RateCards`**: `Id`, `CompanyId` (FK), `ServiceTypeId` (FK), `OriginZone`, `DestinationZone`, `FuelSurchargePercent (5,2)`, `HandlingFee (18,2)`, `CodFeePercent (5,2)`, `MinCodFee (18,2)`, `EffectiveFromUtc`, `IsActive`.
- **`RateSlabs`**: `Id`, `CompanyId` (FK), `RateCardId` (FK), `MinWeightKg (18,3)`, `MaxWeightKg (18,3)`, `BaseCharge (18,2)`, `PerAdditionalKgCharge (18,2)`.

## 4. Shipment, Tracking & Operations Tables
- **`Shipments`**: `Id`, `CompanyId` (FK), `AwbNumber` (UQ globally), `CustomerId` (FK), `OriginBranchId` (FK), `DestinationBranchId` (FK), `CurrentBranchId` (FK nullable), `ServiceTypeId` (FK), `SenderName`, `SenderPhone`, `SenderAddressJson`, `ReceiverName`, `ReceiverPhone`, `ReceiverAddressJson`, `TotalActualWeightKg (18,3)`, `TotalVolumetricWeightKg (18,3)`, `ChargeableWeightKg (18,3)`, `FreightCharge (18,2)`, `TaxAmount (18,2)`, `TotalAmount (18,2)`, `PaymentMode`, `PaymentStatus`, `CodAmount (18,2)`, `CurrentStatus` (19 values), `DeliveryAttemptCount`, `BookedByUserId`, `BookedAtUtc`, `DeliveredAtUtc`, `RowVersion`.
- **`ShipmentPackages`**: `Id`, `CompanyId` (FK), `ShipmentId` (FK), `Description`, `Quantity`, `WeightKg (18,3)`, `LengthCm (18,3)`, `WidthCm (18,3)`, `HeightCm (18,3)`, `VolumetricWeightKg (18,3)`.
- **`ShipmentTrackings`**: `Id`, `CompanyId` (FK), `ShipmentId` (FK), `Status`, `BranchId` (FK nullable), `LocationSummary`, `Remarks`, `ActorUserId`, `EventUtc`, `IsPublicVisible`. *(Append-only)*
- **`ShipmentDocuments`**: `Id`, `CompanyId` (FK), `ShipmentId` (FK), `DocumentType`, `StoragePath`, `ContentType`, `SizeBytes`, `CreatedAtUtc`.
- **`PickupRequests` / `PickupAssignments`**: Pickup scheduling, assigned `AgentUserId`, `ScheduledWindowStartUtc`, `Status`, `FailureReasonCode`, `CollectedAtUtc`.
- **`Bags` / `BagShipments`**: `BagCode`, `OriginBranchId`, `DestinationBranchId`, `Status` (`OPEN | SEALED | OPENED_AT_DEST`), `SealNumber`, `SealedAtUtc`, `SealedByUserId`.
- **`WarehouseScans`**: `Id`, `CompanyId` (FK), `ShipmentId` (FK), `BranchId` (FK), `ScanStage`, `Condition`, `IsDuplicate`, `DiscrepancyNotes`, `ScannedByUserId`, `ScannedAtUtc`.
- **`Vehicles` / `Drivers`**: Fleet master (`RegistrationNumber`, `VehicleType`, `CapacityKg`, `DriverName`, `LicenseNumber`, `Phone`, `UserId nullable`).
- **`Manifests` / `ManifestItems`**: `ManifestNumber`, `ManifestType` (`FORWARD | RETURN`), `OriginBranchId`, `DestinationBranchId`, `VehicleId`, `DriverId`, `Status` (`OPEN | CLOSED | DISPATCHED | RECEIVED`), `PlannedDepartureUtc`, `DispatchedAtUtc`, `RowVersion`.
- **`TransitEvents`**: `Id`, `CompanyId` (FK), `ManifestId` (FK), `EventType`, `BranchId` (nullable), `LocationName`, `Latitude (9,6)`, `Longitude (9,6)`, `Remarks`, `RecordedByUserId`, `EventUtc`.
- **`DeliveryAssignments` / `DeliveryAttempts` / `ProofOfDeliveries`**: Delivery assignment, OTP hash/expiry, attempt number & `FailureReasonCode`, POD evidence (`ReceiverName`, `OtpVerified`, `SignaturePath`, `PhotoPath`, `Latitude`, `Longitude`, `DeliveredUtc`).

## 5. Billing, COD & Platform Observability Tables
- **`Invoices` / `InvoiceItems`**: `InvoiceNumber` (UQ per company), `CustomerId`, `Subtotal (18,2)`, `TaxAmount (18,2)`, `GrandTotal (18,2)`, `PaidAmount (18,2)`, `Status` (`DRAFT | ISSUED | PARTIALLY_PAID | PAID | VOID`), `IssuedAtUtc`, `DueAtUtc`, `RowVersion`.
- **`Payments`**: `Id`, `CompanyId`, `InvoiceId`, `Amount (18,2)`, `PaymentMethod`, `ReferenceNumber`, `Status`, `PaidAtUtc`, `RecordedByUserId`.
- **`CODTransactions`**: `Id`, `CompanyId`, `ShipmentId` (UQ), `ExpectedCodAmount (18,2)`, `CollectedAmount (18,2)`, `CollectionMethod`, `CollectedByUserId`, `CollectedAtUtc`, `CodStatus` (`PENDING | COLLECTED_BY_AGENT | SETTLED_AT_BRANCH | REMITTED_TO_SHIPPER`), `BranchSettlementRef`, `SettledAtBranchUtc`, `ShipperRemittanceRef`, `RemittedAtUtc`.
- **`Notifications` / `AuditLogs` / `SupportTickets` / `IdempotencyRecords`**: Cross-cutting notifications, immutable security/financial audit trail, customer/tenant support tickets, and idempotent request cache.
