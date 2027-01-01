import { Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { Preferences } from '../../core/preferences';
import { Session, errorKey } from '../../core/session';
import { Page, pages } from '../../core/pages';
import { Key } from '../../core/messages';
import { Brand, Calendar, LanguageSwitch, Pager } from '../../shared/controls';
import { Dialog } from '../../shared/dialog';
import { Table, Grid } from '../../shared/table';
import { Icon } from '../../shared/icon';
import { Courtyard } from './courtyard';
import { Skyline } from '../../shared/skyline';
import { records } from './records';
import { Applications } from '../onboarding/applications';
import { RegistrationSettings } from '../onboarding/registration-settings';
import { Subscriptions } from '../onboarding/subscriptions';
import { Directory } from '../onboarding/directory';
import { ActivityLog } from '../onboarding/activity';
import { CompanySetup } from '../onboarding/company-setup';

@Component({
  selector: 'app-workspace',
  imports: [RouterLink, Brand, Calendar, LanguageSwitch, Icon, Dialog, Table, Pager, Skyline, Courtyard,
    Applications, RegistrationSettings, Subscriptions, CompanySetup, Directory, ActivityLog],
  templateUrl: './workspace.html',
  styleUrl: './workspace.css',
})
export class Workspace {
  protected readonly session = inject(Session);
  private readonly router = inject(Router);
  private readonly p = inject(Preferences);
  protected readonly t = this.p.text;
  protected readonly page: Page = inject(ActivatedRoute).snapshot.data['page'];
  protected readonly menu = computed(() => pages.filter(page => this.session.allowed(page.permission)));
  protected readonly overview = this.page.title === 'overview';
  protected readonly current = this.overview ? this.menu().find(p => p.title === 'audit') :
    (this.page.title === 'settings' && this.session.allowed('platform.settings.manage')) ||
    ['audit', 'organizations', 'registrations', 'review', 'registrationSettings', 'plans', 'subscriptions'].includes(this.page.title)
      ? undefined : this.page;
  protected readonly open = signal(false);
  protected readonly number = signal(1);
  protected readonly grid = signal<(() => Grid) | null>(null);
  protected readonly data = computed(() => {
    const table = this.grid()?.();
    return table && this.overview ? { ...table, rows: table.rows.slice(0, 5) } : table;
  });
  protected readonly error = signal<Key | null>(null);
  protected readonly logoutError = signal(false);

  constructor() { void this.load(1); }

  protected async load(number: number) {
    if (!this.current) return;
    this.error.set(null);
    this.grid.set(null);
    this.number.set(number);
    try {
      this.grid.set(await records(this.session, this.p, this.current, number));
    } catch (error) {
      this.error.set(errorKey(error));
    }
  }

  protected async logout() {
    try {
      await this.session.logout();
    } catch {
      this.logoutError.set(true);
      return;
    }
    await this.router.navigateByUrl('/sign-in');
  }
}
