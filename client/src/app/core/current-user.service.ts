import { Injectable, signal } from '@angular/core';

const STORAGE_KEY = 'snm-claimtrack.current-user';

/**
 * Who is using the screen. There is no login in this demo, so the user picks a role in the top bar.
 * The name is sent as "ChangedBy"/"SubmittedBy" and appears in the claim audit trail.
 */
@Injectable({ providedIn: 'root' })
export class CurrentUserService {
  static readonly users = [
    'Call centre: K. Naidoo',
    'Assessor: M. Venter',
    'Claims manager: R. Govender',
    'Finance: P. Mahlangu',
  ];

  readonly name = signal(this.load());

  set(name: string): void {
    this.name.set(name);
    try { localStorage.setItem(STORAGE_KEY, name); } catch { /* storage unavailable: keep in memory */ }
  }

  private load(): string {
    try { return localStorage.getItem(STORAGE_KEY) ?? CurrentUserService.users[0]; }
    catch { return CurrentUserService.users[0]; }
  }
}
