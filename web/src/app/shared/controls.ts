import { Component, inject, input, output, signal } from '@angular/core';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { Preferences } from '../core/preferences';
import { Key } from '../core/messages';
import { Icon } from './icon';

@Component({
  selector: 'app-brand',
  template: `<svg viewBox="0 0 42 42" aria-hidden="true">
    <path fill="#105b50" d="M1 38V14L17 5v33h-6V16l-4 2v20zm20 0V1l16 9v28h-6V14l-4-2v26z"/>
    <path fill="#d97847" d="M21 25l16-8v7l-16 8z"/>
  </svg><span>{{ t().brand }}<small>{{ t().product }}</small></span>`,
  styles: `:host{display:flex;align-items:center;gap:10px;font-weight:850;font-size:21px;letter-spacing:-.05em;line-height:1.2}
    svg{width:40px}small{display:block;font-weight:600;font-size:11px;letter-spacing:0;color:var(--muted)}`,
})
export class Brand { protected t = inject(Preferences).text; }

@Component({
  selector: 'app-language',
  imports: [Icon],
  template: `<button class="quiet" type="button" [lang]="p.language() === 'en' ? 'am' : 'en'"
    (click)="p.language.set(p.language() === 'en' ? 'am' : 'en')">
    <app-icon name="world" />{{ p.text().language }}</button>`,
})
export class LanguageSwitch { protected p = inject(Preferences); }

@Component({
  selector: 'app-calendar',
  imports: [Icon],
  template: `<label><app-icon name="calendar" />{{ p.date(today) }}
    <app-icon name="down" />
    <select [attr.aria-label]="p.text().calendar" [value]="p.calendar()" #choice
      (change)="p.calendar.set(choice.value)">
      <option value="gregory">{{ p.text().gregory }}</option>
      <option value="ethiopic">{{ p.text().ethiopic }}</option>
    </select></label>`,
  styles: `label{position:relative;display:inline-flex;align-items:center;gap:8px;min-height:40px;
      color:var(--muted);font-size:13px;font-weight:650}
    select{opacity:0;position:absolute;inset:0;width:100%;cursor:pointer}
    label:focus-within{outline:2px solid var(--accent);outline-offset:4px}`,
})
export class Calendar {
  protected p = inject(Preferences);
  protected today = new Date();
}

@Component({
  selector: 'app-field',
  imports: [Icon, ReactiveFormsModule],
  template: `<div class="row"><label [for]="label()">{{ t()[label()] }}</label><ng-content /></div>
    <div class="field" [class.invalid]="control().invalid && control().touched">
      <app-icon [name]="type() === 'email' ? 'mail' : type() === 'password' ? 'lock' : 'key'" />
      <input [formControl]="control()" [id]="label()" [type]="visible() ? 'text' : type()"
        [autocomplete]="autocomplete()" [placeholder]="placeholder() ? t()[placeholder()!] : ''"
        [attr.aria-invalid]="control().invalid && control().touched" required maxlength="256" />
      @if (type() === 'password') {
        <button class="icon" type="button" [attr.aria-label]="visible() ? t().hide : t().show"
          (click)="visible.set(!visible())"><app-icon [name]="visible() ? 'hidden' : 'eye'" /></button>
      }
    </div>`,
})
export class Field {
  protected t = inject(Preferences).text;
  protected visible = signal(false);
  readonly label = input.required<Key>();
  readonly control = input.required<FormControl<string>>();
  readonly placeholder = input<Key>();
  readonly type = input<'text' | 'password' | 'email'>('text');
  readonly autocomplete = input.required<string>();
}

@Component({
  selector: 'app-pager',
  template: `@if (page() > 1 || more()) {
    <div class="row pager">
      <button type="button" class="quiet" [disabled]="page() === 1" (click)="move.emit(page()-1)">{{ t().previous }}</button>
      <span>{{ t().page }} {{ page() }}</span>
      <button type="button" class="quiet" [disabled]="!more()" (click)="move.emit(page()+1)">{{ t().next }}</button>
    </div>
  }`,
})
export class Pager {
  protected t = inject(Preferences).text;
  readonly page = input.required<number>();
  readonly more = input.required<boolean>();
  readonly move = output<number>();
}
