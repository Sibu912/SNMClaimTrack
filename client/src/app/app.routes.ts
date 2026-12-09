import { Routes } from '@angular/router';

// Each page is lazy-loaded so the first screen downloads only what it needs.
export const routes: Routes = [
  { path: '', pathMatch: 'full', redirectTo: 'dashboard' },
  { path: 'dashboard', title: 'Dashboard · SNMClaimTrack', loadComponent: () => import('./pages/dashboard/dashboard').then(m => m.DashboardPage) },
  { path: 'quote', title: 'New quote · SNMClaimTrack', loadComponent: () => import('./pages/quote/quote').then(m => m.QuotePage) },
  { path: 'clients', title: 'Clients · SNMClaimTrack', loadComponent: () => import('./pages/clients/clients').then(m => m.ClientsPage) },
  { path: 'policies', title: 'Policies · SNMClaimTrack', loadComponent: () => import('./pages/policies/policy-list').then(m => m.PolicyListPage) },
  { path: 'policies/:id', title: 'Policy · SNMClaimTrack', loadComponent: () => import('./pages/policies/policy-detail').then(m => m.PolicyDetailPage) },
  { path: 'claims', title: 'Claims · SNMClaimTrack', loadComponent: () => import('./pages/claims/claim-list').then(m => m.ClaimListPage) },
  { path: 'claims/:id', title: 'Claim · SNMClaimTrack', loadComponent: () => import('./pages/claims/claim-detail').then(m => m.ClaimDetailPage) },
  { path: 'tickets', title: 'Support tickets · SNMClaimTrack', loadComponent: () => import('./pages/tickets/tickets').then(m => m.TicketsPage) },
  { path: '**', redirectTo: 'dashboard' },
];
