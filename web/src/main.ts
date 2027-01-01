import { bootstrapApplication } from '@angular/platform-browser';
import { App } from './app/app';
import { provideHttpClient } from '@angular/common/http';
import { provideRouter } from '@angular/router';
import { routes } from './app/routes';
import { inject, provideAppInitializer } from '@angular/core';
import { Session } from './app/core/session';

bootstrapApplication(App, { providers: [
  provideRouter(routes),
  provideHttpClient(),
  provideAppInitializer(() => inject(Session).restore()),
] })
  .catch(error => console.error(error));
