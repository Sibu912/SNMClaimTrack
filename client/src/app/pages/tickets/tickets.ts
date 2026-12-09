import { DatePipe } from '@angular/common';
import { Component, DestroyRef, OnInit, computed, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ApiService, problemMessage } from '../../core/api.service';
import { Client, TICKET_PRIORITIES, Ticket, TicketPriority } from '../../core/models';
import { BadgeComponent } from '../../shared/ui';

type View = 'active' | 'breached' | 'resolved' | 'all';

@Component({
  selector: 'app-tickets',
  imports: [DatePipe, ReactiveFormsModule, BadgeComponent],
  templateUrl: './tickets.html',
})
export class TicketsPage implements OnInit {
  private readonly api = inject(ApiService);
  private readonly fb = inject(FormBuilder).nonNullable;

  protected readonly priorities = TICKET_PRIORITIES;
  protected readonly tickets = signal<Ticket[]>([]);
  protected readonly clients = signal<Client[]>([]);
  protected readonly view = signal<View>('active');
  protected readonly error = signal<string | null>(null);
  protected readonly formError = signal<string | null>(null);
  protected readonly showForm = signal(false);
  protected readonly resolvingId = signal<number | null>(null);
  protected readonly busy = signal(false);

  /** Ticks every 30 seconds so the SLA countdowns stay live without reloading. */
  protected readonly now = signal(Date.now());

  protected readonly visible = computed(() => {
    const now = this.now();
    const all = this.tickets();
    switch (this.view()) {
      case 'active': return all.filter(t => t.status !== 'Resolved');
      case 'breached': return all.filter(t => this.isBreached(t, now));
      case 'resolved': return all.filter(t => t.status === 'Resolved');
      default: return all;
    }
  });

  protected readonly counts = computed(() => {
    const now = this.now();
    const all = this.tickets();
    return {
      active: all.filter(t => t.status !== 'Resolved').length,
      breached: all.filter(t => this.isBreached(t, now)).length,
      resolved: all.filter(t => t.status === 'Resolved').length,
      all: all.length,
    };
  });

  protected readonly form = this.fb.group({
    subject: ['', [Validators.required, Validators.maxLength(150)]],
    description: ['', [Validators.required, Validators.maxLength(2000)]],
    priority: this.fb.control<TicketPriority>('Medium', Validators.required),
    clientId: this.fb.control<number | null>(null),
  });

  protected readonly resolveNotes = this.fb.control('', Validators.required);

  constructor() {
    const timer = setInterval(() => this.now.set(Date.now()), 30_000);
    inject(DestroyRef).onDestroy(() => clearInterval(timer));
  }

  async ngOnInit(): Promise<void> {
    await this.load();
    try { this.clients.set(await this.api.clients()); } catch { /* client list is optional */ }
  }

  /**
   * SLA status worked out in the browser from the UTC due time, so it counts down live.
   * new Date("...Z") is UTC; the browser converts it to the user's local time for display.
   */
  protected sla(t: Ticket, now: number): { text: string; tone: 'breached' | 'risk' | 'fine' } {
    const due = new Date(t.dueAtUtc).getTime();
    if (t.status === 'Resolved') {
      const late = new Date(t.resolvedAtUtc!).getTime() > due;
      return late ? { text: 'Missed', tone: 'breached' } : { text: 'Met', tone: 'fine' };
    }
    const minutes = Math.round((due - now) / 60_000);
    if (minutes < 0) return { text: `Overdue by ${this.duration(-minutes)}`, tone: 'breached' };
    return { text: `${this.duration(minutes)} left`, tone: minutes <= 60 ? 'risk' : 'fine' };
  }

  protected async create(): Promise<void> {
    if (this.form.invalid) { this.form.markAllAsTouched(); return; }
    this.busy.set(true);
    this.formError.set(null);
    try {
      const value = this.form.getRawValue();
      await this.api.createTicket({ ...value, clientId: value.clientId ? Number(value.clientId) : null });
      this.form.reset({ subject: '', description: '', priority: 'Medium', clientId: null });
      this.showForm.set(false);
      await this.load();
    } catch (e) {
      this.formError.set(problemMessage(e));
    } finally {
      this.busy.set(false);
    }
  }

  protected async start(t: Ticket): Promise<void> {
    await this.act(() => this.api.startTicket(t.id));
  }

  protected openResolve(t: Ticket): void {
    this.resolveNotes.reset('');
    this.resolvingId.set(t.id);
  }

  protected async resolve(t: Ticket): Promise<void> {
    if (this.resolveNotes.invalid) { this.resolveNotes.markAsTouched(); return; }
    await this.act(() => this.api.resolveTicket(t.id, this.resolveNotes.value));
    this.resolvingId.set(null);
  }

  private async act(call: () => Promise<Ticket>): Promise<void> {
    this.busy.set(true);
    this.error.set(null);
    try { await call(); await this.load(); }
    catch (e) { this.error.set(problemMessage(e)); }
    finally { this.busy.set(false); }
  }

  private async load(): Promise<void> {
    try { this.tickets.set(await this.api.tickets()); this.now.set(Date.now()); this.error.set(null); }
    catch (e) { this.error.set(problemMessage(e)); }
  }

  private isBreached(t: Ticket, now: number): boolean {
    const due = new Date(t.dueAtUtc).getTime();
    return t.status === 'Resolved' ? new Date(t.resolvedAtUtc!).getTime() > due : now > due;
  }

  private duration(totalMinutes: number): string {
    const days = Math.floor(totalMinutes / 1440);
    const hours = Math.floor((totalMinutes % 1440) / 60);
    const minutes = totalMinutes % 60;
    if (days > 0) return `${days}d ${hours}h`;
    if (hours > 0) return `${hours}h ${minutes}m`;
    return `${minutes}m`;
  }
}
