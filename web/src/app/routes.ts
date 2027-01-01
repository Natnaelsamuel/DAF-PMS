import { inject } from '@angular/core';
import { Router, Routes } from '@angular/router';
import { Session } from './core/session';
import { pages } from './core/pages';
import { Auth } from './features/auth/auth';

export const routes: Routes = [
  { path: 'sign-in', component: Auth, canActivate: [() => {
    const session = inject(Session);
    if (session.forced()) return inject(Router).parseUrl('/change-password');
    return !session.profile() || session.choosing() || inject(Router).parseUrl('/overview');
  }] },
  { path: 'change-password', component: Auth, canActivate: [() => {
    const session = inject(Session);
    return session.forced() || session.allowed('platform.password.change') || inject(Router).parseUrl('/sign-in');
  }] },
  ...pages.map(page => ({
    path: page.path, data: { page },
    loadComponent: () => import('./features/workspace/workspace').then(m => m.Workspace),
    canActivate: [() => {
      const session = inject(Session);
      if (session.choosing()) return inject(Router).parseUrl('/sign-in');
      if (session.allowed(page.permission)) return true;
      const router = inject(Router);
      if (session.forced()) return router.parseUrl('/change-password');
      return router.parseUrl(session.allowed('platform.session.read') ? '/overview' : '/sign-in');
    }],
  })),
  { path: '**', redirectTo: 'sign-in' },
];
