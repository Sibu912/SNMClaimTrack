import { DatePipe } from '@angular/common';
import { Component, effect, inject, input, signal, untracked } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { ApiService, problemMessage } from '../../core/api.service';
import { CLAIM_STATUSES, ClaimStatus, ClaimSummary } from '../../core/models';
import { BadgeComponent, LabelPipe, RandPipe } from '../../shared/ui';

@Component({
  selector: 'app-claim-list',
  imports: [RouterLink, DatePipe, BadgeComponent, LabelPipe, RandPipe],
  template: `
    <div class="page-head">
      <div><span class="sys">// SYS.CLAIMS-05</span><h1>Claims</h1><p>Submit claims from a policy page. Open a claim to assess, approve, reject or pay it.</p></div>
    </div>
    <section class="card">
      <div class="filters">
        <div class="tabs">
          <button type="button" [class.on]="status() === ''" (click)="setStatus('')">All</button>
          @for (s of statuses; track s) {
            <button type="button" [class.on]="status() === s" (click)="setStatus(s)">{{ s | label }}</button>
          }
        </div>
      </div>
      @if (error(); as message) { <div class="alert-box error">{{ message }}</div> }
      <div class="table-wrap">
        <table class="nowrap">
          <thead>
            <tr><th>Claim</th><th>Client</th><th>Policy</th><th>Incident</th><th class="num">Claimed</th>
                <th class="num">Approved</th><th>Status</th><th>Last update</th></tr>
          </thead>
          <tbody>
            @for (c of claims(); track c.id) {
              <tr class="clickable" (click)="open(c.id)">
                <td><a [routerLink]="['/claims', c.id]" class="mono">{{ c.claimNumber }}</a></td>
                <td>{{ c.clientName }}</td>
                <td class="mono">{{ c.policyNumber }}</td>
                <td>{{ c.incidentDate | date: 'd MMM y' }}</td>
                <td class="num">{{ c.amountClaimed | rand }}</td>
                <td class="num">{{ c.amountApproved | rand }}</td>
                <td><app-badge [value]="c.status" /></td>
                <td class="small muted">{{ c.lastUpdatedAtUtc | date: 'd MMM, HH:mm' }}</td>
              </tr>
            } @empty {
              <tr><td colspan="8" class="empty">No claims with this status.</td></tr>
            }
          </tbody>
        </table>
      </div>
    </section>
  `,
})
export class ClaimListPage {
  private readonly api = inject(ApiService);
  private readonly router = inject(Router);

  /** Optional ?status= from the URL (the dashboard links here). */
  readonly statusParam = input<string>(undefined, { alias: 'status' });

  protected readonly statuses = CLAIM_STATUSES;
  protected readonly status = signal<ClaimStatus | ''>('');
  protected readonly claims = signal<ClaimSummary[]>([]);
  protected readonly error = signal<string | null>(null);

  constructor() {
    effect(() => {
      const fromUrl = (this.statusParam() ?? '') as ClaimStatus | '';
      untracked(() => this.setStatus(CLAIM_STATUSES.includes(fromUrl as ClaimStatus) ? fromUrl : ''));
    });
  }

  protected async setStatus(status: ClaimStatus | ''): Promise<void> {
    this.status.set(status);
    try { this.claims.set(await this.api.claims(status)); this.error.set(null); }
    catch (e) { this.error.set(problemMessage(e)); }
  }

  protected open(id: number): void { this.router.navigate(['/claims', id]); }
}
