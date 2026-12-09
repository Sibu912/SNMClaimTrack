import { DatePipe, LowerCasePipe } from '@angular/common';
import { Component, effect, inject, input, signal, untracked } from '@angular/core';
import { FormBuilder, ReactiveFormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { ApiService, isConflict, problemMessage } from '../../core/api.service';
import { CurrentUserService } from '../../core/current-user.service';
import { ClaimDetail, ClaimStatus } from '../../core/models';
import { BadgeComponent, LabelPipe, RandPipe } from '../../shared/ui';

const ACTION_LABELS: Record<ClaimStatus, string> = {
  Submitted: 'Submit',
  UnderAssessment: 'Start assessment',
  Approved: 'Approve',
  Rejected: 'Reject',
  Paid: 'Mark as paid',
};

@Component({
  selector: 'app-claim-detail',
  imports: [RouterLink, DatePipe, LowerCasePipe, ReactiveFormsModule, BadgeComponent, LabelPipe, RandPipe],
  templateUrl: './claim-detail.html',
})
export class ClaimDetailPage {
  private readonly api = inject(ApiService);
  protected readonly user = inject(CurrentUserService);
  private readonly fb = inject(FormBuilder).nonNullable;

  readonly id = input.required<string>();

  protected readonly detail = signal<ClaimDetail | null>(null);
  protected readonly error = signal<string | null>(null);
  protected readonly conflict = signal(false);
  protected readonly success = signal<string | null>(null);
  protected readonly selected = signal<ClaimStatus | null>(null);
  protected readonly busy = signal(false);

  protected readonly actionForm = this.fb.group({
    note: [''],
    approvedAmount: [0],
  });

  constructor() {
    effect(() => {
      const id = Number(this.id());
      untracked(() => this.load(id));
    });
  }

  protected actionLabel(status: ClaimStatus): string { return ACTION_LABELS[status]; }

  protected choose(status: ClaimStatus): void {
    const d = this.detail();
    this.selected.set(status);
    this.error.set(null);
    this.success.set(null);
    this.actionForm.reset({ note: '', approvedAmount: d?.claim.amountClaimed ?? 0 });
  }

  /** Sends the version we loaded; the API answers 409 if someone else changed the claim since. */
  protected async apply(): Promise<void> {
    const d = this.detail();
    const toStatus = this.selected();
    if (!d || !toStatus) return;

    const { note, approvedAmount } = this.actionForm.getRawValue();
    this.busy.set(true);
    this.error.set(null);
    this.conflict.set(false);
    try {
      const updated = await this.api.transitionClaim(d.claim.id, {
        toStatus,
        changedBy: this.user.name(),
        note: note || null,
        approvedAmount: toStatus === 'Approved' ? approvedAmount : null,
        version: d.version,
      });
      this.detail.set(updated);
      this.selected.set(null);
      this.success.set(`Claim moved to "${new LabelPipe().transform(updated.claim.status)}".`);
    } catch (e) {
      this.error.set(problemMessage(e));
      this.conflict.set(isConflict(e));
    } finally {
      this.busy.set(false);
    }
  }

  protected async reload(): Promise<void> {
    const d = this.detail();
    if (d) await this.load(d.claim.id);
  }

  private async load(id: number): Promise<void> {
    try {
      this.detail.set(await this.api.claim(id));
      this.error.set(null);
      this.conflict.set(false);
      this.selected.set(null);
    } catch (e) {
      this.error.set(problemMessage(e));
    }
  }
}
