export interface PagedResult<T> {
  items: T[];
  page: number;
  pageSize: number;
  totalCount: number;
  totalPages: number;
}

export interface UserProfile {
  id: string;
  companyId: string | null;
  companyCode: string | null;
  companyName: string | null;
  email: string;
  fullName: string;
  userType: string;
  portalScope: string;
  roles: string[];
  permissions: string[];
}

export interface AuthTokenResponse {
  accessToken: string;
  refreshToken: string;
  accessTokenExpiresAtUtc: string;
  user: UserProfile;
}

export interface PublicTrackingMilestone {
  status: string;
  locationSummary: string;
  eventUtc: string;
}

export interface PublicTracking {
  awbNumber: string;
  currentStatus: string;
  originCity: string;
  destinationCity: string;
  serviceTypeName: string;
  bookedAtUtc: string;
  deliveredAtUtc: string | null;
  timeline: PublicTrackingMilestone[];
  brandDisplayName?: string | null;
  brandLogoUrl?: string | null;
  brandPrimaryColor?: string | null;
  brandAccentColor?: string | null;
  isInternational?: boolean;
  originCountryCode?: string | null;
  destinationCountryCode?: string | null;
  customsStatus?: string | null;
}

export interface Branch {
  id: string;
  branchCode: string;
  name: string;
  branchType: string;
  city: string;
  state: string;
  postalCode: string;
  isActive: boolean;
}

export interface ServiceType {
  id: string;
  code: string;
  name: string;
  estimatedDaysMin: number;
  estimatedDaysMax: number;
  isActive: boolean;
}

export interface CustomerAddress {
  id: string;
  label: string;
  contactName: string;
  contactPhone: string;
  addressLine1: string;
  addressLine2: string | null;
  city: string;
  state: string;
  postalCode: string;
  country: string;
  isDefault: boolean;
}

export interface RateEstimateResponse {
  currencyCode: string;
  effectiveVolumetricDivisor: number;
  totalActualWeightKg: number;
  totalVolumetricWeightKg: number;
  chargeableWeightKg: number;
  baseCharge: number;
  weightCharge: number;
  fuelSurcharge: number;
  handlingFee: number;
  codFee: number;
  subtotal: number;
  taxRatePercent: number;
  taxAmount: number;
  grandTotal: number;
}

export interface ShipmentSummary {
  id: string;
  awbNumber: string;
  currentStatus: string;
  paymentMode: string;
  paymentStatus: string;
  chargeableWeightKg: number;
  totalAmount: number;
  originBranchId: string;
  destinationBranchId: string;
  bookedAtUtc: string;
  currencyCode?: string;
  isInternational?: boolean;
  customsStatus?: string;
}

export interface ShipmentDetail extends ShipmentSummary {
  senderName: string;
  senderPhone: string;
  senderAddressJson: string;
  receiverName: string;
  receiverPhone: string;
  receiverAddressJson: string;
  freightCharge: number;
  taxAmount: number;
  codAmount: number;
  deliveredAtUtc: string | null;
  hsCode?: string | null;
  incoterm?: string | null;
  customsDutyAmount?: number;
  packages: { id: string; description: string; quantity: number; weightKg: number; lengthCm: number; widthCm: number; heightCm: number; volumetricWeightKg: number }[];
  trackings: { id: string; status: string; locationSummary: string; remarks: string | null; eventUtc: string }[];
}

export interface CommercialInvoice {
  awbNumber: string;
  htmlDocument: string;
}

export interface ThermalLabel {
  awbNumber: string;
  html4x6Document: string;
}

export interface CustomerGdprExport {
  customerId: string;
  customerCode: string;
  name: string;
  email: string;
  exportedAtUtc: string;
  savedAddresses: unknown[];
  shipmentsSummary: unknown[];
}

export interface ShipmentLabel {
  awbNumber: string;
  originBranchCode: string;
  destinationBranchCode: string;
  serviceTypeName: string;
  chargeableWeightKg: number;
  barcodeSvgBase64: string;
}

export interface Invoice {
  id: string;
  invoiceNumber: string;
  subtotal: number;
  taxAmount: number;
  grandTotal: number;
  paidAmount: number;
  status: string;
  issuedAtUtc: string;
  dueAtUtc: string;
}

export interface OnlineCheckoutResponse {
  gatewayReference: string;
  checkoutUrl: string;
  signature: string;
}

export interface NotificationItem {
  id: string;
  title: string;
  message: string;
  isRead: boolean;
  createdAtUtc: string;
}

export interface SupportTicket {
  id: string;
  subject: string;
  description: string;
  status: string;
  priority: string;
  resolutionNotes: string | null;
  createdAtUtc: string;
}
