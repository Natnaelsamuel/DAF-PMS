import { Component, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Feedback, fields, Answer, Rules, Screen } from './common';
import { Icon } from '../../shared/icon';
import { Pager } from '../../shared/controls';

import { RegistrationForm, Details, Submission } from './registration-form';
export interface Application extends Details {
  answers: Answer[];
  id: string; version: string; email: string; state: 'Pending' | 'Approved' | 'Rejected';
  verifiedAtSubmission: string; decidedAt?: string; reason?: string;
  subscription?: 'Active' | 'Grace' | 'Suspended'; plan?: string; renewalDate?: string;
}

@Component({
  selector: 'app-applications',
  imports: [FormsModule, Feedback, Icon, Pager, RegistrationForm],
  templateUrl: './applications.html',
  styleUrl: './screen.css',
})
export class Applications extends Screen {
  protected readonly reviewer = this.page.title === 'review';
  protected readonly fields = fields;
  protected rules = signal<Rules | null>(null);
  protected entries = signal<Application[]>([]);
  protected selected = signal<string | null>(null);
  protected mode = signal<'approve' | 'reject' | null>(null);
  protected editing = signal(false);
  protected reason = '';

  constructor() {
    super();
    void this.run(async () => {
      if (this.reviewer) await this.choices();
      else this.rules.set(await this.read<Rules>(this.path + '/form'));
      await this.load(1);
      this.editing.set(!this.reviewer && !this.entries().length);
    });
  }

  private async load(n: number) {
    this.entries.set(await this.read<Application[]>(this.path + '?page=' + n));
    this.number.set(n);
    this.selected.set(null);
  }

  protected move(n: number) { void this.run(() => this.load(n)); }

  protected apply(input: Submission) {
    void this.run(async () => {
      await this.session.save(this.path, input);
      this.editing.set(false);
      await this.load(1);
    }, 'applied');
  }

  protected prepare(item: Application, mode: 'approve' | 'reject') {
    this.selected.set(item.id);
    this.mode.set(mode);
    this.reason = '';
    this.planId = '';
    this.error.set(null);
    this.notice.set(null);
  }

  protected decide(item: Application) {
    const mode = this.mode();
    if (!mode || this.selected() !== item.id) return;
    const input = mode === 'approve' ? { planId: this.planId } : { reason: this.reason.trim() };
    void this.run(async () => {
      await this.session.save(this.path + '/' + item.id + '/' + mode, { version: item.version, ...input });
      await this.load(1);
    }, 'saved');
  }
}
