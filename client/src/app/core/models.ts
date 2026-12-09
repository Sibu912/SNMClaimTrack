// TypeScript shapes of the API's DTOs (SNMClaimTrack.Application/Dtos). Dates arrive as ISO strings:
// "...Utc" fields end in "Z" (UTC), DateOnly fields are "yyyy-MM-dd".

export type ProductType = 'Motor' | 'Home';
export type RiskArea = 'Low' | 'Medium' | 'High';
export type PolicyStatus = 'Active' | 'Lapsed' | 'Cancelled';
export type ClaimStatus = 'Submitted' | 'UnderAssessment' | 'Approved' | 'Rejected' | 'Paid';
export type TicketPriority = 'Low' | 'Medium' | 'High' | 'Critical';
export type TicketStatus = 'Open' | 'InProgress' | 'Resolved';

export const PRODUCTS: ProductType[] = ['Motor', 'Home'];
export const RISK_AREAS: RiskArea[] = ['Low', 'Medium', 'High'];
export const POLICY_STATUSES: PolicyStatus[] = ['Active', 'Lapsed', 'Cancelled'];
export const CLAIM_STATUSES: ClaimStatus[] = ['Submitted', 'UnderAssessment', 'Approved', 'Rejected', 'Paid'];
export const TICKET_PRIORITIES: TicketPriority[] = ['Critical', 'High', 'Medium', 'Low'];

export interface Client {
  id: number;
  firstName: string;
  lastName: string;
  fullName: string;
  email: string;
  phone: string;
  dateOfBirth: string;
  age: number;
  suburb: string;
  createdAtUtc: string;
}

export interface CreateClientRequest {
  firstName: string;
  lastName: string;
  email: string;
  phone: string;
  dateOfBirth: string;
  suburb: string;
}

export interface QuoteRequest {
  product: ProductType;
  sumInsured: number;
  clientAge: number;
  area: RiskArea;
  priorClaimsLast3Years: number;
}

export interface RatingFactor {
  name: string;
  multiplier: number;
}

export interface QuoteResponse {
  isDeclined: boolean;
  declineReason: string | null;
  baseMonthlyPremium: number;
  factors: RatingFactor[];
  monthlyPremium: number;
  annualPremium: number;
}

export interface PolicySummary {
  id: number;
  policyNumber: string;
  clientId: number;
  clientName: string;
  product: ProductType;
  area: RiskArea;
  sumInsured: number;
  monthlyPremium: number;
  startDate: string;
  endDate: string;
  status: PolicyStatus;
}

export interface Payment {
  id: number;
  amount: number;
  periodMonth: string;
  paidAtUtc: string;
}

export interface PolicyDetail {
  policy: PolicySummary;
  payments: Payment[];
  totalPremiumsPaid: number;
  claims: ClaimSummary[];
  createdAtUtc: string;
  cancelledAtUtc: string | null;
}

export interface CreatePolicyRequest {
  clientId: number;
  product: ProductType;
  area: RiskArea;
  sumInsured: number;
  startDate: string;
}

export interface ClaimSummary {
  id: number;
  claimNumber: string;
  policyId: number;
  policyNumber: string;
  clientName: string;
  product: ProductType;
  incidentDate: string;
  amountClaimed: number;
  amountApproved: number | null;
  status: ClaimStatus;
  submittedAtUtc: string;
  lastUpdatedAtUtc: string;
}

export interface ClaimHistory {
  fromStatus: ClaimStatus | null;
  toStatus: ClaimStatus;
  changedBy: string;
  note: string | null;
  changedAtUtc: string;
}

export interface ClaimDetail {
  claim: ClaimSummary;
  description: string;
  sumInsured: number;
  paidAtUtc: string | null;
  version: string;
  allowedNextStatuses: ClaimStatus[];
  history: ClaimHistory[];
}

export interface SubmitClaimRequest {
  policyId: number;
  incidentDate: string;
  description: string;
  amountClaimed: number;
  submittedBy: string;
}

export interface TransitionClaimRequest {
  toStatus: ClaimStatus;
  changedBy: string;
  note?: string | null;
  approvedAmount?: number | null;
  version: string;
}

export interface Ticket {
  id: number;
  ticketNumber: string;
  subject: string;
  description: string;
  priority: TicketPriority;
  status: TicketStatus;
  clientId: number | null;
  clientName: string | null;
  createdAtUtc: string;
  dueAtUtc: string;
  resolvedAtUtc: string | null;
  resolutionNotes: string | null;
  isBreached: boolean;
  minutesRemaining: number | null;
}

export interface CreateTicketRequest {
  subject: string;
  description: string;
  priority: TicketPriority;
  clientId: number | null;
}

export interface ClaimsByStatusRow {
  status: ClaimStatus;
  count: number;
  totalClaimed: number;
}

export interface LossRatioRow {
  product: ProductType;
  premiumsCollected: number;
  claimsPaid: number;
  lossRatio: number | null;
}

export interface Dashboard {
  activePolicies: number;
  openClaims: number;
  openTickets: number;
  breachedOpenTickets: number;
  totalPremiumsCollected: number;
  totalClaimsPaid: number;
  overallLossRatio: number | null;
  claimsByStatus: ClaimsByStatusRow[];
  lossRatioByProduct: LossRatioRow[];
}

/** RFC 7807 error body returned by the API. */
export interface ProblemDetails {
  title?: string;
  detail?: string;
  status?: number;
  errors?: Record<string, string[]>;
}
