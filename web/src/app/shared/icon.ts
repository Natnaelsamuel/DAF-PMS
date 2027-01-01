import { Component, input } from '@angular/core';

const paths = {
  rain: 'M6 15a5 5 0 0 1 0-10 7 7 0 0 1 13 2 4 4 0 0 1 0 8M9 14l-2 5m7-4-3 7m7-5-1 3',
  review: 'M8 5H4v17h16V5h-4M8 3h8v4H8ZM8 14l3 3 5-6',
  layers: 'M2 7l10-5 10 5-10 5ZM2 12l10 5 10-5M2 17l10 5 10-5',
  arrow: 'M4 12h16m-7-7 7 7-7 7',
  back: 'M20 12H4m7-7-7 7 7 7',
  mail: 'M4 5h16q2 0 2 2v10q0 2-2 2H4q-2 0-2-2V7q0-2 2-2Zm-2 2 10 7 10-7',
  lock: 'M7 10V7a5 5 0 0 1 10 0v3M6 10h12q2 0 2 2v7q0 2-2 2H6q-2 0-2-2v-7q0-2 2-2Zm6 4v3',
  eye: 'M1.5 12Q12 -4 22.5 12Q12 28 1.5 12Zm7.5 0a3 3 0 1 0 6 0a3 3 0 1 0-6 0',
  hidden: 'M3 3l18 18M9 5q8-2 13 7l-3 4M5 7l-3 5q5 9 14 6M10 10a3 3 0 0 0 4 4',
  world: 'M2 12a10 10 0 1 0 20 0a10 10 0 1 0-20 0M2 12h20M12 2q-9 10 0 20q9-10 0-20',
  calendar: 'M5 5h14q2 0 2 2v12q0 2-2 2H5q-2 0-2-2V7q0-2 2-2M3 10h18M8 3v4m8-4v4',
  pin: 'M12 22Q4 14 4 10a8 8 0 0 1 16 0q0 4-8 12Zm-3-12a3 3 0 1 0 6 0a3 3 0 1 0-6 0',
  sun: 'M7 12a5 5 0 1 0 10 0a5 5 0 1 0-10 0M12 1v2m0 18v2M1 12h2m18 0h2M4 4l1.5 1.5m13 13L20 20M20 4l-1.5 1.5m-13 13L4 20',
  moon: 'M21 14A10 10 0 0 1 10 3 9.5 9.5 0 1 0 21 14Z',
  grid: 'M3 3h7v7H3ZM14 3h7v7h-7ZM3 14h7v7H3Zm11 0h7v7h-7Z',
  building: 'M2 21h20M4 21V3h11v18m0-13h5v13M8 7h3m-3 4h3m-3 4h3',
  users: 'M5 7a4 4 0 1 0 8 0 4 4 0 1 0-8 0M2 21v-2a7 5 0 0 1 14 0v2M17 4q6 3 0 7m1 4q4 1 4 6',
  key: 'M9 11a6.5 6.5 0 1 1 4 4l-2 2H8v3H3v-4l6-5Zm8-4h.1',
  activity: 'M3 12a9 9 0 1 0 3-7L3 8M3 3v5h5m4-1v6l4 2',
  settings: 'M4 6h7m4 0h5M4 12h2m4 0h10M4 18h10m4 0h2M11 4v4h4V4ZM6 10v4h4v-4Zm8 6v4h4v-4Z',
  heart: 'M2 12h5l3-8 4 16 3-8h5',
  menu: 'M3 5h18M3 12h18M3 19h18',
  close: 'M5 5l14 14M19 5 5 19',
  logout: 'M10 3H4v18h6m0-9h12m-5-5 5 5-5 5',
  down: 'M6 9l6 6 6-6',
};

@Component({
  selector: 'app-icon',
  template: `<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.75"
    stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">
    <path [attr.d]="paths[name()]"/></svg>`,
  styles: ':host,svg{display:block;width:1.25em;height:1.25em;flex:none}',
})
export class Icon {
  readonly name = input.required<keyof typeof paths>();
  protected paths = paths;
}
