# Billing, Payment, COD & Notification Workflows — ShipFlow

**Document ID**: `DOC-WF-006`  
**Workflows Covered**: `WF-BILL-001`, `WF-PAY-001`, `WF-COD-001`, `WF-NTF-001`  

---

## 1. Invoicing (`WF-BILL-001`)
- **Single-Shipment Invoice**: Generated at booking (Prepaid/Cash on Pickup) or on demand by Accounts Staff.
- **Consolidated B2B Invoice**: Accounts Staff generates a periodic invoice (weekly/monthly) aggregating unbilled `CREDIT_ACCOUNT` shipments for a B2B customer.
- **Immutability (`BR-FIN-003`)**: Once `Invoice.Status = ISSUED`, line items and totals cannot be edited directly; corrections require an audited Credit Note or Void-and-Reissue flow.

## 2. Payments (`WF-PAY-001`)
- Supported payment channels via `IPaymentGateway` + manual recording:
  - Online Gateway (Customer Website checkout webhook/callback verified server-side)
  - Cash / Bank Transfer / Cheque recorded by Accounts Staff
  - Customer Credit Ledger adjustment
- Each payment updates `Invoice.PaidAmount`, `Invoice.Status` (`UNPAID` -> `PARTIALLY_PAID` -> `PAID`), and `Shipment.PaymentStatus` independently of `Shipment.CurrentStatus`.

## 3. COD 2-Step Reconciliation (`WF-COD-001`)
1. **Collection**: On `DELIVERED`, Delivery Agent records `CODTransaction(CollectedAmount, CollectionMethod = CASH | DIGITAL_UPI)` -> `CodStatus = COLLECTED_BY_AGENT`.
2. **Step 1 — Agent to Branch Settlement**: Delivery Agent hands over cash/reference at Destination Branch; Branch Manager/Accounts Staff verifies & settles -> `CodStatus = SETTLED_AT_BRANCH`, `BranchSettlementRef`, `SettledAtBranchUtc`.
3. **Step 2 — Company to Shipper Remittance**: Accounts Staff batches settled COD amounts (minus carrier charges/COD fee if net-remitted) and records remittance to the shipper customer -> `CodStatus = REMITTED_TO_SHIPPER`, `ShipperRemittanceRef`.

## 4. Provider-Independent Notifications (`WF-NTF-001`)
- Domain events (`ShipmentBooked`, `PickupAssigned`, `OutForDelivery`, `Delivered`, `DeliveryFailed`, `ReturnInitiated`, `InvoiceIssued`) enqueue notification jobs dispatched via:
  - `IEmailSender`
  - `ISmsSender`
  - `IWhatsAppSender`
  - `IPushNotificationSender`
  - In-App `Notifications` table + SignalR real-time push.
