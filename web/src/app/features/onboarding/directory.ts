import { Component, signal } from '@angular/core';
import { Feedback, fields, Screen } from './common';
import { Application } from './applications';
import { Subscription } from './subscriptions';
import { Icon } from '../../shared/icon';
import { Pager } from '../../shared/controls';

interface Organization {
  id: string; name: string; tin: string; status: string; createdAt: string; updatedAt: string;
  application?: Application; subscription?: Subscription;
}

@Component({
  selector: 'app-directory',
  imports: [Feedback, Icon, Pager],
  styleUrl: './screen.css',
  template: `
    @let text = t();
    <app-feedback [screen]="this" />
    @for (org of list(); track org.id) {
      <details (toggle)="open($event, org.id)">
        <summary>
          <span class="letter">{{ org.name.slice(0,1).toUpperCase() }}</span>
          <div><strong>{{ org.name }}</strong><small>{{ text.tin }} · {{ org.tin }}</small></div>
          <span class="badge" [attr.data-state]="org.status === 'Active' ? 'Active' : 'Suspended'">
            {{ org.status === 'Active' ? text.active : text.inactive }}
          </span>
          <app-icon name="down" />
        </summary>
        @if (details()[org.id]; as item) {
          <div class="body">
            <dl>
              <div><dt>{{ text.legalName }}</dt><dd>{{ item.name }}</dd></div>
              <div><dt>{{ text.created }}</dt><dd>{{ p.date(item.createdAt,true) }}</dd></div>
              <div><dt>{{ text.updated }}</dt><dd>{{ p.date(item.updatedAt,true) }}</dd></div>
            </dl>
            @if (item.subscription; as sub) {
              <hr/><h3>{{ text.subscriptions }}</h3>
              <dl>
                <div><dt>{{ text.plan }}</dt><dd>{{ sub.plan || text[sub.status] }}</dd></div>
                <div><dt>{{ text.status }}</dt><dd>{{ text[sub.status] }}</dd></div>
                <div><dt>{{ text.users }}</dt><dd>{{ sub.activeUsers }} @if (sub.maxUsers) { / {{ sub.maxUsers }} }</dd></div>
                @if (sub.renewalDate) {
                  <div><dt>{{ text.renewalDate }}</dt><dd>{{ p.date(sub.renewalDate) }}</dd></div>
                }
              </dl>
            }
            @if (item.application; as form) {
              <hr/><h3>{{ text.originalApplication }}</h3>
              <dl>
                <div><dt>{{ text.legalName }}</dt><dd>{{ form.name }}</dd></div>
                <div><dt>{{ text.tin }}</dt><dd>{{ form.tin }}</dd></div>
                <div><dt>{{ text.email }}</dt><dd>{{ form.email }}</dd></div>
                @for (key of fields; track key) {
                  @if (form[key]) { <div><dt>{{ text[key] }}</dt><dd>{{ form[key] }}</dd></div> }
                }
                @for (answer of form.answers; track answer.id) {
                  <div><dt>{{ answer.label[p.language()] }}</dt><dd>{{ answer.choice?.[p.language()] ?? answer.value }}</dd></div>
                }
                <div><dt>{{ text.submitted }}</dt><dd>{{ p.date(form.verifiedAtSubmission,true) }}</dd></div>
                @if (form.decidedAt) { <div><dt>{{ text.decided }}</dt><dd>{{ p.date(form.decidedAt,true) }}</dd></div> }
              </dl>
            } @else if (session.allowed('platform.registrations.review')) {
              <p class="inset">{{ text.directEntry }}</p>
            }
          </div>
        } @else if (failures().has(org.id)) {
          <button class="quiet" (click)="load(org.id)">{{ text.retry }}</button>
        } @else { <p class="body">{{ text.loading }}</p> }
      </details>
    } @empty { @if (!busy() && !error()) { <p>{{ text.empty }}</p> } }
    <app-pager [page]="number()" [more]="list().length === 50" (move)="move($event)" />`,
})
export class Directory extends Screen {
  protected fields = fields;
  protected list = signal<Organization[]>([]);
  protected details = signal<Record<string, Organization>>({});
  protected failures = signal(new Set<string>());

  constructor() { super(); this.move(1); }

  protected move(page: number) {
    void this.run(async () => {
      this.list.set(await this.read<Organization[]>(this.path + '?page=' + page));
      this.details.set({});
      this.number.set(page);
    });
  }

  protected open(event: Event, id: string) {
    if ((event.target as HTMLDetailsElement).open) void this.load(id);
  }

  protected async load(id: string) {
    this.failures.update(set => { const next = new Set(set); next.delete(id); return next; });
    try {
      const detail = await this.read<Organization>(this.path + '/' + id);
      this.details.update(items => ({ ...items, [id]: detail }));
      this.list.update(items => items.map(item => item.id === id ? detail : item));
    } catch {
      this.failures.update(set => new Set(set).add(id));
    }
  }
}
