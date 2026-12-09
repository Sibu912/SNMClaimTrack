import { Component, computed, inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { NavigationEnd, Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { filter, map } from 'rxjs';
import { CurrentUserService } from './core/current-user.service';
import { THEMES, ThemeService } from './core/theme.service';

@Component({
  selector: 'app-root',
  imports: [RouterOutlet, RouterLink, RouterLinkActive],
  templateUrl: './app.html',
})
export class App {
  private readonly router = inject(Router);
  protected readonly user = inject(CurrentUserService);
  protected readonly theme = inject(ThemeService);
  protected readonly users = CurrentUserService.users;
  protected readonly themes = THEMES;

  protected readonly nav = [
    { path: '/dashboard', label: 'Dashboard', code: '01' },
    { path: '/quote', label: 'New quote', code: '02' },
    { path: '/clients', label: 'Clients', code: '03' },
    { path: '/policies', label: 'Policies', code: '04' },
    { path: '/claims', label: 'Claims', code: '05' },
    { path: '/tickets', label: 'Support tickets', code: '06' },
  ];

  private readonly url = toSignal(
    this.router.events.pipe(filter((e) => e instanceof NavigationEnd), map((e) => (e as NavigationEnd).urlAfterRedirects)),
    { initialValue: this.router.url },
  );

  /** Breadcrumb label for the current page, e.g. "Claims". */
  protected readonly section = computed(() => {
    const path = '/' + (this.url().split(/[/?#]/)[1] ?? '');
    return this.nav.find((n) => n.path === path)?.label ?? '';
  });

  protected onUserChange(event: Event): void {
    this.user.set((event.target as HTMLSelectElement).value);
  }
}
