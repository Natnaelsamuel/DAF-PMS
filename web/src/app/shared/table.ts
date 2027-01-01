import { Component, inject, input } from '@angular/core';
import { Key } from '../core/messages';
import { Preferences } from '../core/preferences';

export interface Grid {
  headers: Key[];
  rows: (string | number)[][];
}

@Component({
  selector: 'app-table',
  template: `<table [attr.aria-label]="t()[label()]">
    <thead><tr>@for (key of data().headers; track key) {<th scope="col">{{ t()[key] }}</th>}</tr></thead>
    <tbody>
      @for (row of data().rows; track $index) {
        <tr>@for (value of row; track $index) {
          <td><span aria-hidden="true">{{ t()[data().headers[$index]!] }}</span>{{ value }}</td>
        }</tr>
      } @empty { <tr><td [attr.colspan]="data().headers.length">{{ t().empty }}</td></tr> }
    </tbody>
  </table>`,
  styles: `table{width:100%;border-collapse:collapse;font-size:14px;text-align:left}
    td,th{padding:16px;overflow-wrap:anywhere}
    td{border-top:1px solid var(--line)}td:first-child{font-weight:750}
    th{font-size:12px;background:#f6f9f8;color:var(--muted)}
    span{display:none}tr:hover{background:#fafcf9}
    @media(max-width:680px){
      table,tbody,tr{display:block}thead{position:absolute;clip-path:inset(100%);width:1px;overflow:hidden}
      tr{padding:10px 0;border-top:1px solid var(--line)}
      td{display:flex;justify-content:space-between;gap:18px;border:none;padding:6px 16px;text-align:right}
      span{display:block;font-size:12px;color:var(--muted);flex:none}
    }`,
})
export class Table {
  protected t = inject(Preferences).text;
  readonly label = input.required<Key>();
  readonly data = input.required<Grid>();
}
