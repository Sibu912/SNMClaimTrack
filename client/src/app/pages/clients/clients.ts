import { DatePipe } from '@angular/common';
import { Component, OnInit, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { ApiService, problemMessage } from '../../core/api.service';
import { Client } from '../../core/models';

@Component({
  selector: 'app-clients',
  imports: [ReactiveFormsModule, RouterLink, DatePipe],
  template: `
    <div class="page-head">
      <div><span class="sys">// SYS.CLIENTS-03</span><h1>Clients</h1><p>Policyholders. Add a client here before issuing them a policy.</p></div>
      <button class="btn" type="button" (click)="showForm.set(!showForm())">{{ showForm() ? 'Close' : 'Add client' }}</button>
    </div>

    @if (showForm()) {
      <section class="card" style="margin-bottom:16px">
        <h2>New client</h2>
        @if (formError(); as message) { <div class="alert-box error">{{ message }}</div> }
        <form [formGroup]="form" (ngSubmit)="create()" class="form-grid">
          <label class="field"><span>First name</span><input formControlName="firstName" maxlength="50" /></label>
          <label class="field"><span>Last name</span><input formControlName="lastName" maxlength="50" /></label>
          <label class="field"><span>Email</span><input type="email" formControlName="email" maxlength="120" /></label>
          <label class="field"><span>Phone</span><input formControlName="phone" maxlength="20" /></label>
          <label class="field"><span>Date of birth</span><input type="date" formControlName="dateOfBirth" /></label>
          <label class="field"><span>Suburb</span><input formControlName="suburb" maxlength="60" /></label>
          <div class="full actions"><button class="btn" type="submit" [disabled]="busy()">Save client</button></div>
        </form>
      </section>
    }

    <section class="card">
      <div class="filters">
        <input type="search" placeholder="Search name or email" (input)="search($event)" />
      </div>
      @if (error(); as message) { <div class="alert-box error">{{ message }}</div> }
      <div class="table-wrap">
        <table class="nowrap">
          <thead><tr><th>Name</th><th>Email</th><th>Phone</th><th class="num">Age</th><th>Suburb</th><th>Client since</th><th></th></tr></thead>
          <tbody>
            @for (c of clients(); track c.id) {
              <tr>
                <td><strong>{{ c.fullName }}</strong></td>
                <td>{{ c.email }}</td>
                <td>{{ c.phone }}</td>
                <td class="num">{{ c.age }}</td>
                <td>{{ c.suburb }}</td>
                <td>{{ c.createdAtUtc | date: 'd MMM y' }}</td>
                <td><a [routerLink]="['/policies']" [queryParams]="{ search: c.lastName }">Policies</a></td>
              </tr>
            } @empty {
              <tr><td colspan="7" class="empty">No clients found.</td></tr>
            }
          </tbody>
        </table>
      </div>
    </section>
  `,
})
export class ClientsPage implements OnInit {
  private readonly api = inject(ApiService);
  private readonly fb = inject(FormBuilder).nonNullable;
  private searchTimer?: ReturnType<typeof setTimeout>;

  protected readonly clients = signal<Client[]>([]);
  protected readonly error = signal<string | null>(null);
  protected readonly formError = signal<string | null>(null);
  protected readonly showForm = signal(false);
  protected readonly busy = signal(false);

  protected readonly form = this.fb.group({
    firstName: ['', [Validators.required, Validators.maxLength(50)]],
    lastName: ['', [Validators.required, Validators.maxLength(50)]],
    email: ['', [Validators.required, Validators.email]],
    phone: ['', Validators.required],
    dateOfBirth: ['', Validators.required],
    suburb: ['', Validators.required],
  });

  ngOnInit(): Promise<void> { return this.load(); }

  protected search(event: Event): void {
    const term = (event.target as HTMLInputElement).value;
    clearTimeout(this.searchTimer);
    this.searchTimer = setTimeout(() => this.load(term), 250); // debounce typing
  }

  protected async create(): Promise<void> {
    if (this.form.invalid) { this.form.markAllAsTouched(); return; }
    this.busy.set(true);
    this.formError.set(null);
    try {
      await this.api.createClient(this.form.getRawValue());
      this.form.reset();
      this.showForm.set(false);
      await this.load();
    } catch (e) {
      this.formError.set(problemMessage(e));
    } finally {
      this.busy.set(false);
    }
  }

  private async load(search?: string): Promise<void> {
    try { this.clients.set(await this.api.clients(search)); this.error.set(null); }
    catch (e) { this.error.set(problemMessage(e)); }
  }
}
