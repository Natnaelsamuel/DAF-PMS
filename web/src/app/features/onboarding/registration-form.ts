import { Component, inject, input, output } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Preferences } from '../../core/preferences';
import { Icon } from '../../shared/icon';
import { fields, FieldName, Rules } from './common';

export type Details = { name: string; tin: string } & Partial<Record<FieldName, string>>;
export type Submission = Details & { formVersion: string; answers: Record<string, string> };

@Component({
  selector: 'app-registration-form',
  imports: [FormsModule, Icon],
  templateUrl: './registration-form.html',
  styleUrl: './screen.css',
})
export class RegistrationForm {
  readonly rules = input.required<Rules>();
  readonly email = input<string>();
  readonly preview = input(false);
  readonly busy = input(false);
  readonly cancelable = input(false);
  readonly submitted = output<Submission>();
  readonly cancelled = output<void>();
  protected p = inject(Preferences);
  protected t = this.p.text;
  protected readonly fields = fields;
  protected readonly phonePattern = /^(?=(?:[^0-9]*[0-9]){7,15}[^0-9]*$)[0-9+() -]+$/;
  protected readonly limits = { representative: 120, address: 300, phone: 30, license: 100, website: 250 };
  protected details: Details = { name: '', tin: '' };
  protected answers: Record<string, string> = {};

  protected submit() {
    this.submitted.emit({ ...this.details, formVersion: this.rules().version, answers: this.answers });
  }
}
