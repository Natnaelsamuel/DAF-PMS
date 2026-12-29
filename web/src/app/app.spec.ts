import { TestBed } from '@angular/core/testing';
import { App } from './app';
import { messages } from './core/messages';

describe('App', () => {
  it('switches the page heading and document language in both directions', async () => {
    const fixture = TestBed.createComponent(App);
    const root: HTMLElement = fixture.nativeElement;
    await fixture.whenStable();

    expect(root.querySelector('h1')?.textContent).toBe(messages.en.title);
    const button = root.querySelector('button')!;
    button.click();
    await fixture.whenStable();
    expect(root.querySelector('h1')?.textContent).toBe(messages.am.title);
    expect(document.documentElement.lang).toBe('am');

    button.click();
    await fixture.whenStable();
    expect(root.querySelector('h1')?.textContent).toBe(messages.en.title);
    expect(document.documentElement.lang).toBe('en');
  });
});
