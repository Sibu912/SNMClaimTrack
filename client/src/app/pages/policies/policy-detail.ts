import { DatePipe } from '@angular/common';
import { Component, effect, inject, input, signal, untracked } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { ApiService, problemMessage } from '../../core/api.service';
import { CurrentUserService } from '../../core/current-user.service';
import { PolicyDetail } from '../../core/models';
import { BadgeComponent, RandPipe, localDateString } from '../../shared/ui';

@Component({
  selector: 'app-policy-detail',
  imports: [RouterLink, DatePipe, ReactiveFormsModule, BadgeComponent, RandPipe],
  templateUrl: './policy-detail.html',
})
export class PolicyDetailPage {
  private readonly api = inject(ApiService);
  private readonly router = inject(Router);
  private readonly user = inject(CurrentUserService);
  private readonly fb = inject(FormBuilder).nonNullable;

  /** Route parameter :id (bound by withComponentInputBinding). */
  readonly id = input.required<string>();

  protected readonly detail = signal<PolicyDetail | null>(null);
  protected readonly error = signal<string | null>(null);
  protected readonly paymentError = signal<string | null>(null);
  protected readonly claimError = signal<string | null>(null);
  protected readonly confirmCancel = signal(false);
  protected readonly busy = signal(false);
  protected readonly today = localDateString();

  protected readonly paymentForm = this.fb.group({
    amount: [0, [Validators.required, Validators.min(0.01)]],
    periodMonth: [localDateString().slice(0, 7), Validators.required], // yyyy-MM from <input type="month">
  });

  protected readonly claimForm = this.fb.group({
    incidentDate: [localDateString(), Validators.required],
    amountClaimed: [0, [Validators.required, Validators.min(0.01)]],
    description: ['', [Validators.required, Validators.maxLength(1000)]],
  });

  constructor() {
    effect(() => {
      const id = Number(this.id());
      untracked(() => this.load(id));
    });
  }

  protected async recordPayment(): Promise<void> {
    const d = this.detail();
    if (!d || this.paymentForm.invalid) { this.paymentForm.markAllAsTouched(); return; }
    const { amount, periodMonth } = this.paymentForm.getRawValue();
    await this.run(this.paymentError, async () => {
      this.detail.set(await this.api.recordPayment(d.policy.id, amount, `${periodMonth}-01`));
    });
  }

  protected async submitClaim(): Promise<void> {
    const d = this.detail();
    if (!d || this.claimForm.invalid) { this.claimForm.markAllAsTouched(); return; }
    await this.run(this.claimError, async () => {
      const claim = await this.api.submitClaim({
        policyId: d.policy.id, ...this.claimForm.getRawValue(), submittedBy: this.user.name(),
      });
      await this.router.navigate(['/claims', claim.claim.id]);
    });
  }

  protected async cancelPolicy(): Promise<void> {
    const d = this.detail();
    if (!d) return;
    await this.run(this.error, async () => {
      this.detail.set(await this.api.cancelPolicy(d.policy.id));
      this.confirmCancel.set(false);
    });
  }

  private async load(id: number): Promise<void> {
    await this.run(this.error, async () => {
      const d = await this.api.policy(id);
      this.detail.set(d);
      this.paymentForm.patchValue({ amount: d.policy.monthlyPremium });
    });
  }

  private async run(errorSignal: typeof this.error, work: () => Promise<void>): Promise<void> {
    this.busy.set(true);
    errorSignal.set(null);
    try { await work(); }
    catch (e) { errorSignal.set(problemMessage(e)); }
    finally { this.busy.set(false); }
  }
}
