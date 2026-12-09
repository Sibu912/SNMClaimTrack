import { DatePipe } from '@angular/common';
import { Component, effect, inject, input, signal, untracked } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { ApiService, problemMessage } from '../../core/api.service';
import { POLICY_STATUSES, PolicyStatus, PolicySummary } from '../../core/models';
import { BadgeComponent, RandPipe } from '../../shared/ui';

@Component({
  selector: 'app-policy-list',
  imports: [RouterLink, DatePipe, BadgeComponent, RandPipe],
  template: `
    <div class="page-head">
      <div><span class="sys">// SYS.POLICIES-04</span><h1>Policies</h1><p>Every policy issued, newest first.</p></div>
      <a class="btn" routerLink="/quote">New quote</a>
    </div>

    <section class="card">
      <div class="filters">
        <input type="search" placeholder="Policy number or client" [value]="searchTerm()" (input)="onSearch($event)" />
        <select (change)="onStatus($event)">
          <option value="">All statuses</option>
          @for (s of statuses; track s) { <option [value]="s">{{ s }}</option> }
        </select>
        <span class="muted small">{{ policies().length }} policies</span>
      </div>
      @if (error(); as message) { <div class="alert-box error">{{ message }}</div> }
      <div class="table-wrap">
        <table class="nowrap">
          <thead>
            <tr><th>Policy</th><th>Client</th><th>Product</th><th>Area</th><th class="num">Sum insured</th>
                <th class="num">Premium / month</th><th>Cover</th><th>Status</th></tr>
          </thead>
          <tbody>
            @for (p of policies(); track p.id) {
              <tr class="clickable" (click)="open(p.id)">
                <td><a [routerLink]="['/policies', p.id]" class="mono">{{ p.policyNumber }}</a></td>
                <td>{{ p.clientName }}</td>
                <td>{{ p.product }}</td>
                <td>{{ p.area }}</td>
                <td class="num">{{ p.sumInsured | rand }}</td>
                <td class="num">{{ p.monthlyPremium | rand }}</td>
                <td class="small">{{ p.startDate | date: 'd MMM y' }} – {{ p.endDate | date: 'd MMM y' }}</td>
                <td><app-badge [value]="p.status" /></td>
              </tr>
            } @empty {
              <tr><td colspan="8" class="empty">No policies match.</td></tr>
            }
          </tbody>
        </table>
      </div>
    </section>
  `,
})
export class PolicyListPage {
  private readonly api = inject(ApiService);
  private readonly router = inject(Router);
  private timer?: ReturnType<typeof setTimeout>;

  /** Optional ?search= from the URL (e.g. the Clients page links here). */
  readonly search = input<string>();

  protected readonly statuses = POLICY_STATUSES;
  protected readonly policies = signal<PolicySummary[]>([]);
  protected readonly searchTerm = signal('');
  protected readonly status = signal<PolicyStatus | ''>('');
  protected readonly error = signal<string | null>(null);

  constructor() {
    effect(() => {
      const fromUrl = this.search() ?? '';
      untracked(() => { this.searchTerm.set(fromUrl); this.load(); });
    });
  }

  protected onSearch(event: Event): void {
    this.searchTerm.set((event.target as HTMLInputElement).value);
    clearTimeout(this.timer);
    this.timer = setTimeout(() => this.load(), 250);
  }

  protected onStatus(event: Event): void {
    this.status.set((event.target as HTMLSelectElement).value as PolicyStatus | '');
    this.load();
  }

  protected open(id: number): void { this.router.navigate(['/policies', id]); }

  private async load(): Promise<void> {
    try {
      this.policies.set(await this.api.policies(this.status(), this.searchTerm()));
      this.error.set(null);
    } catch (e) {
      this.error.set(problemMessage(e));
    }
  }
}
