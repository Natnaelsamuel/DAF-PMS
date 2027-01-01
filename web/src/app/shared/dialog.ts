import { Component, ElementRef, inject, input, output, viewChild } from '@angular/core';
import { Preferences } from '../core/preferences';
import { Key } from '../core/messages';

@Component({
  selector: 'app-dialog',
  template: `<dialog #modal [attr.aria-label]="t()[heading()]">
    <h2>{{ t()[heading()] }}</h2>
    <ng-content />
    <div class="row">
      <button class="quiet" (click)="modal.close()">{{ t().cancel }}</button>
      <button class="primary" (click)="modal.close(); accepted.emit()">{{ t()[action()] }}</button>
    </div>
  </dialog>`,
  styles: `dialog{border:0;border-radius:20px;padding:28px;max-width:min(92vw,420px);color:var(--ink)}
    dialog[open]{animation:enter .25s ease-out}dialog::backdrop{background:#12323366;backdrop-filter:blur(3px)}
    .row{margin-top:28px}`,
})
export class Dialog {
  protected t = inject(Preferences).text;
  private modal = viewChild.required<ElementRef<HTMLDialogElement>>('modal');
  readonly heading = input.required<Key>();
  readonly action = input.required<Key>();
  readonly accepted = output<void>();
  open() { this.modal().nativeElement.showModal(); }
}
