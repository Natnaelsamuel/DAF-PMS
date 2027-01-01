import { Component, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Feedback, Plan, Screen } from './common';
import { Icon } from '../../shared/icon';
import { Pager } from '../../shared/controls';

export interface Subscription {
  id: string; name: string; plan: string | null; planId: string | null;
  status: 'Suspended' | 'Grace' | 'Active' | 'Legacy' | 'Unassigned';
  renewalDate: string | null; activeUsers: number; maxUsers: number | null;
  version: string; manuallySuspended: boolean;
}
type Operation = 'assign' | 'renew' | 'suspend' | 'restore';

@Component({
  selector: 'app-subscriptions',
  imports: [FormsModule, Feedback, Icon, Pager],
  templateUrl: './subscriptions.html',
  styleUrls: ['./screen.css', './subscriptions.css'],
})
export class Subscriptions extends Screen {
  protected readonly catalog = this.page.title === 'plans';
  protected readonly reasons = ['initial','renewal','correction','request','policy','upgrade'] as const;
  protected list = signal<Subscription[]>([]);
  protected draft: { name: string; price?: number; maxUsers?: number; termDays?: number } = { name: '' };
  protected selected = signal<string | null>(null);
  protected action: Operation = 'assign';
  protected reason = '';
  protected renewalDate = '';

  constructor() {
    super();
    void this.run(async () => {
      if (!this.catalog) await this.choices();
      await this.load(1);
    });
  }

  private async load(page: number) {
    const path = this.path + '?page=' + page;
    if (this.catalog) this.plans.set(await this.read<Plan[]>(path));
    else this.list.set(await this.read<Subscription[]>(path));
    this.number.set(page);
    this.selected.set(null);
  }

  protected move(page: number) { void this.run(() => this.load(page)); }

  protected publish() {
    void this.run(async () => {
      await this.session.save('plans', this.draft);
      this.draft = { name: '' };
      await this.load(1);
    }, 'saved');
  }

  protected toggle(plan: Plan) {
    void this.run(async () => {
      await this.session.save('plans/' + plan.id, { available: !plan.available, version: plan.version }, 'PUT');
      await this.load(this.number());
    }, 'saved');
  }

  protected edit(row: Subscription, action: Operation) {
    this.action = action;
    this.selected.set(row.id);
    this.reason = '';
    this.renewalDate = row.renewalDate ?? '';
    this.planId = '';
    this.error.set(null);
    this.notice.set(null);
  }

  protected save(row: Subscription) {
    if (this.selected() !== row.id) return;
    void this.run(async () => {
      await this.session.save(this.path + '/' + row.id, {
        action: this.action, version: row.version, reason: this.reason,
        renewalDate: this.action === 'renew' ? this.renewalDate : null,
        planId: this.action === 'assign' ? this.planId : null,
      }, 'PUT');
      await this.load(this.number());
    }, 'saved');
  }
}
