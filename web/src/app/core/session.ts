import { Injectable, inject, signal } from '@angular/core';
import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { Router } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { Key } from './messages';

interface Tokens {
  accessToken: string;
  refreshToken: string;
  accessUntil: string;
  refreshUntil: string;
  mustChangePassword: boolean;
}

export interface Company { membershipId: string; name: string }
export interface Profile {
  email: string;
  permissions: string[];
  platformStaff: boolean;
  activeCompany: Company | null;
  companies: Company[];
  hasMore: boolean;
}

const auth = '/api/v1/auth/';

export function errorKey(error: unknown, changing = false): Key {
  if (error instanceof HttpErrorResponse) {
    if (error.status === 429) return 'limited';
    if (error.status === 403) return 'forbidden';
    if (error.error?.code === 'invalid_credentials') return 'invalidLogin';
    if (error.error?.code === 'invalid_confirmation') return changing ? 'invalidChange' : 'invalidCode';
  }
  return 'failure';
}

@Injectable({ providedIn: 'root' })
export class Session {
  private readonly http = inject(HttpClient);
  private readonly router = inject(Router);
  private tokens?: Tokens;
  private rotation?: Promise<Tokens>;
  private generation = 0;
  readonly profile = signal<Profile | null>(null);
  readonly forced = signal(false);
  readonly expired = signal(false);

  allowed(permission: string) {
    return this.profile()?.permissions.includes(permission) ?? false;
  }

  post(path: 'request-verification' | 'verify-email' | 'forgot-password' | 'reset-password', body: object) {
    return firstValueFrom(this.http.post(auth + path, body));
  }

  async login(email: string, password: string, membershipId?: string) {
    if (this.tokens) await this.logout();
    this.expired.set(false);
    const attempt = ++this.generation;
    const tokens = await firstValueFrom(this.http.post<Tokens>(auth + 'login', { email, password, membershipId }));
    if (attempt !== this.generation) throw new Error('cancelled');
    this.tokens = tokens;
    this.forced.set(tokens.mustChangePassword);
    if (tokens.mustChangePassword) return null;
    try {
      const profile = await this.get<Profile>(auth + 'me');
      this.profile.set(profile);
      return profile;
    } catch (error) {
      if (attempt === this.generation) await this.logout();
      throw error;
    }
  }

  async companies(page: number) {
    const profile = await this.get<Profile>(auth + 'me?page=' + page);
    this.profile.set(profile);
  }

  async change(currentPassword: string, newPassword: string) {
    await this.request(auth + 'change-password', { currentPassword, newPassword });
    this.clear();
  }

  async logout() {
    try {
      if (this.tokens) await this.request(auth + 'logout', {});
    } finally {
      this.clear();
    }
  }

  private clear() {
    this.generation++;
    this.rotation = undefined;
    this.tokens = undefined;
    this.profile.set(null);
    this.forced.set(false);
  }

  get<T>(url: string) {
    return this.request<T>(url);
  }

  private async request<T>(url: string, body?: object) {
    if (!this.tokens || !(url.startsWith('/api/v1/') || url === '/ready')) throw new Error('invalid_request');
    const generation = this.generation;
    const send = (tokens: Tokens) => firstValueFrom(this.http.request<T>(body ? 'POST' : 'GET', url, {
      body, headers: { Authorization: 'Bearer ' + tokens.accessToken },
    }));
    let token = this.tokens;
    const needsRefresh = Date.parse(token.accessUntil) <= Date.now() + 15000 || !!this.rotation;
    if (needsRefresh) token = await this.refresh(token);
    try {
      const result = await send(token);
      if (generation !== this.generation) throw new Error('cancelled');
      return result;
    } catch (error) {
      if (generation !== this.generation || !(error instanceof HttpErrorResponse) || error.status !== 401) throw error;
      if (needsRefresh) {
        this.expire();
        throw error;
      }
      // A late 401 may refer to an access token that was already replaced.
      const replacement = this.tokens === token ? await this.refresh(token) : this.tokens;
      try {
        const result = await send(replacement);
        if (generation !== this.generation) throw new Error('cancelled', { cause: error });
        return result;
      } catch (retry) {
        if (generation === this.generation && retry instanceof HttpErrorResponse && retry.status === 401) this.expire();
        throw retry;
      }
    }
  }

  private refresh(tokens: Tokens) {
    if (this.rotation) return this.rotation;
    // A refresh token is single-use. Concurrent requests must await the same rotation.
    this.rotation = firstValueFrom(this.http.post<Tokens>(auth + 'refresh', { refreshToken: tokens.refreshToken }))
      .then(next => {
        if (this.tokens !== tokens) throw new Error('cancelled');
        this.tokens = next;
        return next;
      }).catch(error => {
        if (this.tokens === tokens) this.expire();
        throw error;
      }).finally(() => {
        if (this.rotation === rotation) this.rotation = undefined;
      });
    const rotation = this.rotation;
    return rotation;
  }

  private expire() {
    this.clear();
    this.expired.set(true);
    void this.router.navigateByUrl('/sign-in');
  }
}
