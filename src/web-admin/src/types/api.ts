export interface PagedResult<T> {
  items: T[];
  page: number;
  pageSize: number;
  totalCount: number;
  totalPages: number;
}

export interface BranchSummary { id: string; branchCode: string; name: string; branchType: string; }

export interface UserProfile {
  id: string;
  companyId: string | null;
  companyCode: string | null;
  companyName: string | null;
  email: string;
  fullName: string;
  userType: string;
  portalScope: string;
  hasAllBranchAccess: boolean;
  branches: BranchSummary[];
  roles: string[];
  permissions: string[];
}

export interface AuthTokenResponse {
  accessToken: string;
  refreshToken: string;
  accessTokenExpiresAtUtc: string;
  user: UserProfile;
}

export interface DashboardKpis {
  totalShipments: number;
  inTransitShipments: number;
  deliveredShipments: number;
  failedOrRtoShipments: number;
  totalRevenue: number;
  pendingCodAmount: number;
}

export interface CompanyProfile {
  id: string;
  companyCode: string;
  legalName: string;
  displayName: string;
  awbPrefix: string;
  contactEmail: string;
  contactPhone: string;
  country: string;
  currencyCode: string;
  taxRegistrationNo: string | null;
  status: string;
}

export interface CompanySetting {
  volumetricDivisor: number;
  taxProfileName: string;
  taxRatePercent: number;
  maxDeliveryAttempts: number;
  requirePodOtp: boolean;
  requirePodSignature: boolean;
  requirePodPhoto: boolean;
  requirePodGps: boolean;
  requirePodReceiverName: boolean;
}

export interface CompanySubscription {
  id: string;
  planCode: string;
  planName: string;
  billingCycle: string;
  status: string;
  startDateUtc: string;
  endDateUtc: string;
  nextBillingAmount: number;
  maxBranches: number;
  maxUsers: number;
  maxMonthlyShipments: number;
}

export interface Branch {
  id: string;
  branchCode: string;
  name: string;
  branchType: string;
  addressLine: string;
  city: string;
  state: string;
  postalCode: string;
  zoneCode: string;
  timeZoneId: string;
  isActive: boolean;
}

export interface Warehouse { id: string; branchId: string; warehouseCode: string; name: string; isActive: boolean; }
export interface UserItem { id: string; email: string; fullName: string; phoneNumber: string | null; hasAllBranchAccess: boolean; isActive: boolean; branches: BranchSummary[]; roles: string[]; }
export interface PermissionItem { id: string; code: string; module: string; description: string; }
export interface RoleItem { id: string; name: string; description: string | null; isSystemRole: boolean; permissions: string[]; }
export interface CustomerItem { id: string; customerCode: string; name: string; email: string; phone: string; customerType: string; taxId: string | null; isCreditApproved: boolean; creditLimit: number; currentBalance: number; isActive: boolean; }
export interface ServiceType { id: string; code: string; name: string; volumetricDivisorOverride: number | null; estimatedDaysMin: number; estimatedDaysMax: number; isActive: boolean; }
export interface RateCard { id: string; serviceTypeId: string; serviceTypeName: string; originZone: string; destinationZone: string; fuelSurchargePercent: number; handlingFee: number; codFeePercent: number; minCodFee: number; isActive: boolean; slabs: { id: string; minWeightKg: number; maxWeightKg: number; baseCharge: number; perAdditionalKgCharge: number }[]; }
export interface RateEstimateResponse { currencyCode: string; chargeableWeightKg: number; subtotal: number; taxAmount: number; grandTotal: number; }
export interface ShipmentSummary { id: string; awbNumber: string; currentStatus: string; paymentMode: string; paymentStatus: string; chargeableWeightKg: number; totalAmount: number; originBranchId: string; destinationBranchId: string; bookedAtUtc: string; }
export interface ShipmentDetail extends ShipmentSummary { senderName: string; senderPhone: string; receiverName: string; receiverPhone: string; codAmount: number; trackings: { id: string; status: string; locationSummary: string; remarks: string | null; eventUtc: string }[]; }
export interface PickupItem { id: string; shipmentId: string; awbNumber: string; originBranchId: string; status: string; assignedAgentUserId: string | null; failureReasonCode: string | null; }
export interface WarehouseScanResult { scanId: string; awbNumber: string; currentStatus: string; scanStage: string; condition: string; isDuplicateScan: boolean; message: string; scannedAtUtc: string; }
export interface WarehouseDiscrepancy { scanId: string; awbNumber: string; branchId: string; scanStage: string; condition: string; discrepancyNotes: string | null; scannedAtUtc: string; }
export interface BagItem { id: string; bagCode: string; originBranchId: string; destinationBranchId: string; status: string; sealNumber: string | null; shipmentCount: number; }
export interface VehicleItem { id: string; registrationNumber: string; vehicleType: string; capacityKg: number; isActive: boolean; }
export interface DriverItem { id: string; driverName: string; licenseNumber: string; phone: string; userId: string | null; isActive: boolean; }
export interface ManifestItem { id: string; manifestNumber: string; manifestType: string; originBranchId: string; destinationBranchId: string; vehicleId: string | null; driverId: string | null; status: string; itemCount: number; }
export interface TransitEvent { id: string; manifestId: string; eventType: string; locationName: string; remarks: string | null; eventUtc: string; }
export interface DeliveryAssignment { id: string; shipmentId: string; awbNumber: string; branchId: string; agentUserId: string; currentStatus: string; attemptCount: number; requiresOtp: boolean; }
export interface InvoiceItem { id: string; invoiceNumber: string; customerId: string; grandTotal: number; paidAmount: number; status: string; issuedAtUtc: string; }
export interface PaymentItem { id: string; invoiceId: string; amount: number; paymentMethod: string; referenceNumber: string; status: string; paidAtUtc: string; }
export interface CodTransaction { id: string; shipmentId: string; awbNumber: string; expectedCodAmount: number; collectedAmount: number; collectionMethod: string; codStatus: string; branchSettlementRef: string | null; shipperRemittanceRef: string | null; }
export interface CodSummary { pendingCount: number; pendingAmount: number; settledAtBranchCount: number; settledAtBranchAmount: number; remittedCount: number; remittedAmount: number; }
export interface BranchPerformance { branchId: string; branchCode: string; branchName: string; originCount: number; destinationCount: number; deliveredCount: number; }
export interface AuditLogItem { id: string; actorUserId: string | null; action: string; entityType: string; entityId: string; createdAtUtc: string; }
export interface NotificationItem { id: string; title: string; message: string; isRead: boolean; createdAtUtc: string; }
