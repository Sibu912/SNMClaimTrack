import { Component, OnInit, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router } from '@angular/router';
import { ApiService, problemMessage } from '../../core/api.service';
import { Client, PRODUCTS, ProductType, QuoteResponse, RISK_AREAS, RiskArea } from '../../core/models';
import { RandPipe, localDateString } from '../../shared/ui';

@Component({
  selector: 'app-quote',
  imports: [ReactiveFormsModule, RandPipe],
  templateUrl: './quote.html',
})
export class QuotePage implements OnInit {
  private readonly api = inject(ApiService);
  private readonly router = inject(Router);
  private readonly fb = inject(FormBuilder).nonNullable;

  protected readonly products = PRODUCTS;
  protected readonly areas = RISK_AREAS;

  protected readonly form = this.fb.group({
    product: this.fb.control<ProductType>('Motor', Validators.required),
    sumInsured: this.fb.control(250000, [Validators.required, Validators.min(1)]),
    clientAge: this.fb.control(35, [Validators.required, Validators.min(18), Validators.max(85)]),
    area: this.fb.control<RiskArea>('Medium', Validators.required),
    priorClaimsLast3Years: this.fb.control(0, [Validators.required, Validators.min(0), Validators.max(20)]),
  });

  protected readonly issueForm = this.fb.group({
    clientId: this.fb.control(0, [Validators.required, Validators.min(1)]),
    startDate: this.fb.control(localDateString(1), Validators.required),
  });

  protected readonly quote = signal<QuoteResponse | null>(null);
  protected readonly clients = signal<Client[]>([]);
  protected readonly error = signal<string | null>(null);
  protected readonly issueError = signal<string | null>(null);
  protected readonly busy = signal(false);

  async ngOnInit(): Promise<void> {
    try { this.clients.set(await this.api.clients()); }
    catch (e) { this.error.set(problemMessage(e)); }
  }

  protected async calculate(): Promise<void> {
    if (this.form.invalid) { this.form.markAllAsTouched(); return; }
    this.error.set(null);
    this.busy.set(true);
    try {
      this.quote.set(await this.api.quote(this.form.getRawValue()));
    } catch (e) {
      this.quote.set(null);
      this.error.set(problemMessage(e));
    } finally {
      this.busy.set(false);
    }
  }

  /** The server re-prices from the client's real age and claims history, so the final premium may differ. */
  protected async issuePolicy(): Promise<void> {
    if (this.issueForm.invalid) { this.issueForm.markAllAsTouched(); return; }
    this.issueError.set(null);
    this.busy.set(true);
    try {
      const { product, area, sumInsured } = this.form.getRawValue();
      const { clientId, startDate } = this.issueForm.getRawValue();
      const created = await this.api.createPolicy({ clientId: Number(clientId), product, area, sumInsured, startDate });
      await this.router.navigate(['/policies', created.policy.id]);
    } catch (e) {
      this.issueError.set(problemMessage(e));
    } finally {
      this.busy.set(false);
    }
  }
}
