import { Component, signal } from '@angular/core';
import { Preferences } from '../../core/preferences';
import { Key } from '../../core/messages';
import { Icon } from '../../shared/icon';
import { Pager } from '../../shared/controls';
import { Screen, Feedback } from './common';

export interface Activity {
  id: string; action: string; occurredAt: string; entityId: string; entityType: string;
  actorUserId?: string; actor?: string; target?: string; member?: string; changesJson: string;
}

export function actionName(item: Activity, p: Preferences) {
  return Object.hasOwn(p.text(), item.action) ? p.text()[item.action as Key] : item.action;
}

export function actorName(item: Activity, p: Preferences) {
  return item.actor || (item.actorUserId ? p.text().account + ' · ' + item.actorUserId.slice(0,8) : p.text().system);
}

const labels: Record<string, Key> = {
  displayName: 'name', legalName: 'legalName', defaultCurrency: 'currency', defaultLanguage: 'defaultLanguage',
  timeZone: 'timezone', reason: 'reason', planName: 'plan', renewal: 'renewalDate', oldRenewal: 'oldRenewal',
  status: 'status', oldStatus: 'oldStatus', price: 'price', currency: 'currency', termDays: 'term',
  maxUsers: 'maxUsers', newAccount: 'newAccount', disabled: 'disabled', nameChanged: 'nameChanged',
  taxIdentifierChanged: 'tinChanged', permissions: 'permissions', name: 'name', customFieldCount: 'customFieldCount',
  representative: 'representative', contactMode: 'phone', locationMode: 'address', website: 'website', license: 'license',
  memberId: 'affected', organizationId: 'company', planId: 'planId', oldPlan: 'previousPlan',
};

@Component({
  selector: 'app-activity',
  imports: [Icon, Feedback, Pager],
  styleUrl: './screen.css',
  template: `
    @let text = t();
    <app-feedback [screen]="this" />
    @for (item of items(); track item.id) {
      <details>
        <summary>
          <span class="letter"><app-icon name="activity" /></span>
          <div><strong>{{ action(item,p) }}</strong>
            @if (item.target) { · {{ item.target }} }
            <small>{{ text.actor }} · {{ actor(item,p) }}</small>
          </div>
          <time [attr.datetime]="item.occurredAt">{{ p.date(item.occurredAt,true) }}</time>
          <app-icon name="down" />
        </summary>
        <div class="body">
          <dl>
            <div><dt>{{ text.actor }}</dt><dd>{{ actor(item,p) }}</dd>
              @if (item.actorUserId) { <small>{{ item.actorUserId }}</small> }
            </div>
            <div><dt>{{ text.record }}</dt><dd>{{ item.target || type(item.entityType) }}</dd>
              <small>{{ item.entityId }}</small></div>
            <div><dt>{{ text.timestamp }}</dt><dd>{{ utc(item.occurredAt) }}</dd></div>
          </dl>
          @if (item.changes.length) {
            <hr/>
            <dl>
              @for (change of item.changes; track change.key) {
                <div><dt>{{ text[change.key] }}</dt>
                  <dd>@if (change.before !== undefined) {
                    <small>{{ format(change.before,change.key) }}</small> →
                  } {{ format(change.after,change.key) }}</dd></div>
              }
            </dl>
          }
        </div>
      </details>
    } @empty { @if (!busy() && !error()) { <p>{{ text.empty }}</p> } }
    <app-pager [page]="number()" [more]="items().length === 50" (move)="move($event)" />`,
})
export class ActivityLog extends Screen {
  protected utc(timestamp: string) {
    return new Date(timestamp).toISOString().slice(0, 19).replace('T', ' · ');
  }

  protected action = actionName;
  protected actor = actorName;
  protected items = signal<(Activity & {changes: Change[]})[]>([]);

  constructor() { super(); this.move(1); }

  protected move(page: number) {
    void this.run(async () => {
      const rows = await this.read<Activity[]>(this.path + '?page=' + page);
      this.items.set(rows.map(item => ({ ...item, changes: details(item) })));
      this.number.set(page);
    });
  }

  protected type(type: string) {
    const titles: Record<string, Key> = { Organization: 'company', OrganizationSettings: 'settings',
      Registration: 'originalApplication', RegistrationForm: 'registrationSettings', Account: 'account',
      CompanyRole: 'roles', StaffRole: 'roles', LoginGrant: 'users', SubscriptionPlan: 'plan' };
    return this.t()[titles[type] ?? 'record'];
  }

  protected format(value: unknown, key: Key): string {
    if (value == null) return '—';
    if (typeof value === 'boolean') return this.t()[value ? 'yes' : 'no'];
    if (Array.isArray(value)) return value.join(', ');
    if (typeof value === 'string') {
      if (key === 'renewalDate' || key === 'oldRenewal') return this.p.date(value);
      if (['reason','status','oldStatus','representative','phone','address','website','license'].includes(key)) {
        if (value === 'required') return this.t().fieldRequired;
        if (Object.hasOwn(this.t(), value)) return this.t()[value as Key];
      }
    }
    return String(value);
  }
}

interface Change { key: Key; before?: unknown; after: unknown }
function details(item: Activity): Change[] {
  const data = JSON.parse(item.changesJson || '{}') as Record<string, unknown>;
  return Object.entries(data).flatMap(([name,value]): Change[] => {
    if (!Object.hasOwn(labels, name) || value === '[redacted]') return [];
    const key = labels[name]!;
    if (value && typeof value === 'object' && 'before' in value && 'after' in value) {
      return [{ key, before: value.before, after: value.after }];
    }
    return [{ key, after: name === 'memberId' ? item.member || value : value }];
  });
}
