import { DatePipe } from '@angular/common';
import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { ApiService, problemMessage } from '../../core/api.service';
import { ClaimSummary, Dashboard, Ticket } from '../../core/models';
import { BadgeComponent, LabelPipe, RandPipe, RatioPipe } from '../../shared/ui';

@Component({
  selector: 'app-dashboard',
  imports: [RouterLink, DatePipe, BadgeComponent, LabelPipe, RandPipe, RatioPipe],
  templateUrl: './dashboard.html',
})
export class DashboardPage implements OnInit {
  private readonly api = inject(ApiService);

  protected readonly data = signal<Dashboard | null>(null);
  protected readonly breached = signal<Ticket[]>([]);
  protected readonly awaiting = signal<ClaimSummary[]>([]);
  protected readonly error = signal<string | null>(null);

  protected readonly totalClaims = computed(() =>
    (this.data()?.claimsByStatus ?? []).reduce((sum, r) => sum + r.count, 0));

  async ngOnInit(): Promise<void> {
    try {
      const [dashboard, breached, submitted, assessing] = await Promise.all([
        this.api.dashboard(),
        this.api.tickets('', true),
        this.api.claims('Submitted'),
        this.api.claims('UnderAssessment'),
      ]);
      this.data.set(dashboard);
      this.breached.set(breached.filter(t => t.status !== 'Resolved'));
      this.awaiting.set([...submitted, ...assessing]);
    } catch (e) {
      this.error.set(problemMessage(e));
    }
  }

  /** Status graph: top of the i-th status node (5 nodes, 58px apart). */
  protected nodeTop(i: number): number { return 12 + i * 58; }

  /** Status graph: curve from the centre ring to the i-th status node. */
  protected curve(i: number): string {
    const y = 34 + i * 58;
    return `M 140 150 C 195 150, 195 ${y}, 250 ${y}`;
  }

  /** Loss-ratio bar on a 0–300% scale; the tick marks 100%. */
  protected barWidth(ratio: number | null): number {
    return ratio === null ? 0 : Math.min(100, (ratio / 3) * 100);
  }
}
