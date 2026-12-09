import { Component, Pipe, PipeTransform, computed, input } from '@angular/core';

/** 1221.48 → "R 1,221.48" */
@Pipe({ name: 'rand' })
export class RandPipe implements PipeTransform {
  private static readonly format = new Intl.NumberFormat('en-US', { minimumFractionDigits: 2, maximumFractionDigits: 2 });

  transform(value: number | null | undefined): string {
    return value === null || value === undefined ? '—' : `R ${RandPipe.format.format(value)}`;
  }
}

/** "UnderAssessment" → "Under assessment" */
@Pipe({ name: 'label' })
export class LabelPipe implements PipeTransform {
  transform(value: string | null | undefined): string {
    if (!value) return '';
    const spaced = value.replace(/([a-z])([A-Z])/g, '$1 $2').toLowerCase();
    return spaced.charAt(0).toUpperCase() + spaced.slice(1);
  }
}

/** 0.6410 → "64.1%" */
@Pipe({ name: 'ratio' })
export class RatioPipe implements PipeTransform {
  transform(value: number | null | undefined): string {
    return value === null || value === undefined ? 'n/a' : `${(value * 100).toFixed(1)}%`;
  }
}

// Tones are styled per theme in styles.css (.badge[data-tone=...]).
const TONES: Record<string, string> = {
  Submitted: 'info', UnderAssessment: 'warn', Approved: 'ok', Rejected: 'bad', Paid: 'done',
  Active: 'ok', Lapsed: 'warn', Cancelled: 'muted',
  Open: 'info', InProgress: 'prog', Resolved: 'done',
  Critical: 'crit', High: 'hi', Medium: 'info', Low: 'muted',
};

/** Tag for any status or priority value. Pass `text` to show something else (e.g. a count) in that status's style. */
@Component({
  selector: 'app-badge',
  imports: [LabelPipe],
  template: `<span class="badge" [attr.data-tone]="tone()">{{ text() ?? (value() | label) }}</span>`,
})
export class BadgeComponent {
  readonly value = input.required<string>();
  readonly text = input<string | number>();
  protected readonly tone = computed(() => TONES[this.value()] ?? 'muted');
}

/** Today's date as yyyy-MM-dd in the user's local time zone (for <input type="date">). */
export function localDateString(offsetDays = 0): string {
  const d = new Date();
  d.setDate(d.getDate() + offsetDays);
  const pad = (n: number) => String(n).padStart(2, '0');
  return `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}`;
}
