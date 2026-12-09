import { HttpClient, HttpErrorResponse, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import {
  ClaimDetail, ClaimStatus, ClaimSummary, Client, CreateClientRequest, CreatePolicyRequest, CreateTicketRequest,
  Dashboard, PolicyDetail, PolicyStatus, PolicySummary, ProblemDetails, QuoteRequest, QuoteResponse,
  SubmitClaimRequest, Ticket, TicketStatus, TransitionClaimRequest,
} from './models';

/**
 * Thin wrapper over the REST API. Methods return Promises so components can use async/await
 * and put the results into signals. In development, /api is proxied to http://localhost:5080.
 */
@Injectable({ providedIn: 'root' })
export class ApiService {
  private readonly http = inject(HttpClient);
  private readonly base = '/api';

  // Reports
  dashboard() { return this.get<Dashboard>('/reports/dashboard'); }

  // Clients
  clients(search?: string) { return this.get<Client[]>('/clients', { search }); }
  createClient(body: CreateClientRequest) { return this.post<Client>('/clients', body); }

  // Quotes & policies
  quote(body: QuoteRequest) { return this.post<QuoteResponse>('/quotes', body); }
  policies(status?: PolicyStatus | '', search?: string) { return this.get<PolicySummary[]>('/policies', { status, search }); }
  policy(id: number) { return this.get<PolicyDetail>(`/policies/${id}`); }
  createPolicy(body: CreatePolicyRequest) { return this.post<PolicyDetail>('/policies', body); }
  recordPayment(id: number, amount: number, periodMonth: string) {
    return this.post<PolicyDetail>(`/policies/${id}/payments`, { amount, periodMonth });
  }
  cancelPolicy(id: number) { return this.post<PolicyDetail>(`/policies/${id}/cancel`, {}); }

  // Claims
  claims(status?: ClaimStatus | '', policyId?: number) { return this.get<ClaimSummary[]>('/claims', { status, policyId }); }
  claim(id: number) { return this.get<ClaimDetail>(`/claims/${id}`); }
  submitClaim(body: SubmitClaimRequest) { return this.post<ClaimDetail>('/claims', body); }
  transitionClaim(id: number, body: TransitionClaimRequest) { return this.post<ClaimDetail>(`/claims/${id}/transitions`, body); }

  // Support tickets
  tickets(status?: TicketStatus | '', breachedOnly = false) { return this.get<Ticket[]>('/tickets', { status, breachedOnly }); }
  createTicket(body: CreateTicketRequest) { return this.post<Ticket>('/tickets', body); }
  startTicket(id: number) { return this.post<Ticket>(`/tickets/${id}/start`, {}); }
  resolveTicket(id: number, resolutionNotes: string) { return this.post<Ticket>(`/tickets/${id}/resolve`, { resolutionNotes }); }

  private get<T>(path: string, query: Record<string, string | number | boolean | undefined | null> = {}): Promise<T> {
    let params = new HttpParams();
    for (const [key, value] of Object.entries(query)) {
      if (value !== undefined && value !== null && value !== '' && value !== false) params = params.set(key, String(value));
    }
    return firstValueFrom(this.http.get<T>(this.base + path, { params }));
  }

  private post<T>(path: string, body: unknown): Promise<T> {
    return firstValueFrom(this.http.post<T>(this.base + path, body));
  }
}

/** Turns an API error (ProblemDetails or validation errors) into one readable sentence. */
export function problemMessage(error: unknown): string {
  if (error instanceof HttpErrorResponse) {
    if (error.status === 0) return 'Cannot reach the API. Is it running on http://localhost:5080?';
    const problem = error.error as ProblemDetails | null;
    if (problem?.errors) return Object.values(problem.errors).flat().join(' ');
    if (problem?.detail) return problem.detail;
    return `${error.status} ${error.statusText}`;
  }
  return 'Something went wrong.';
}

export function isConflict(error: unknown): boolean {
  return error instanceof HttpErrorResponse && error.status === 409;
}
