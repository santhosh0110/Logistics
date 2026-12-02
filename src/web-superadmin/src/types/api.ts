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
  hasAllBranchAccess: boolean;
  roles: string[];
  permissions: string[];
}

export interface AuthTokenResponse {
  accessToken: string;
  refreshToken: string;
  accessTokenExpiresAtUtc: string;
  user: UserProfile;
}

export interface PlatformAnalytics {
  totalCompanies: number;
  activeCompanies: number;
  pendingCompanies: number;
  suspendedCompanies: number;
  activeSubscriptions: number;
  estimatedMonthlyRecurringRevenue: number;
}

export interface CompanySummary {
  id: string;
  companyCode: string;
  legalName: string;
  displayName: string;
  awbPrefix: string;
  contactEmail: string;
  country: string;
  currencyCode: string;
  status: string;
  planCode: string | null;
  subscriptionStatus: string | null;
  createdAtUtc: string;
}

export interface SubscriptionPlan {
  id: string;
  code: string;
  name: string;
  monthlyPrice: number;
  annualPrice: number;
  maxBranches: number;
  maxUsers: number;
  maxMonthlyShipments: number;
  isActive: boolean;
}

export interface HealthSummary {
  status: string;
  totalDurationMs: number;
  checks: Record<string, { status: string; durationMs: number }>;
}

export interface SupportTicket {
  id: string;
  companyId: string;
  createdByUserId: string;
  subject: string;
  description: string;
  status: string;
  priority: string;
  resolutionNotes: string | null;
  createdAtUtc: string;
  resolvedAtUtc: string | null;
}
