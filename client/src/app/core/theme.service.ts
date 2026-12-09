import { Injectable, signal } from '@angular/core';

export type Theme = 'hud' | 'light' | 'cyan';

export const THEMES: { id: Theme; label: string; hint: string }[] = [
  { id: 'hud', label: 'HUD', hint: 'Dark HUD: black, orange and lime' },
  { id: 'light', label: 'Light', hint: 'Light: white background, blue text' },
  { id: 'cyan', label: 'Cyan', hint: 'Cyan: dark navy with a cyan glow' },
];

const STORAGE_KEY = 'snm-claimtrack.theme';

/**
 * The three views of the app. The theme is a data-theme attribute on <html>; every colour,
 * font and corner style in styles.css comes from CSS variables set per theme.
 * index.html applies the saved theme before Angular starts, so there is no flash.
 */
@Injectable({ providedIn: 'root' })
export class ThemeService {
  readonly theme = signal<Theme>(this.load());

  constructor() {
    this.apply(this.theme());
  }

  set(theme: Theme): void {
    this.theme.set(theme);
    this.apply(theme);
    try { localStorage.setItem(STORAGE_KEY, theme); } catch { /* storage unavailable: keep in memory */ }
  }

  private apply(theme: Theme): void {
    document.documentElement.dataset['theme'] = theme;
  }

  private load(): Theme {
    try {
      const saved = localStorage.getItem(STORAGE_KEY);
      return saved === 'light' || saved === 'cyan' ? saved : 'hud';
    } catch {
      return 'hud';
    }
  }
}
