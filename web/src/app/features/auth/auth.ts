import { Component, inject, signal } from '@angular/core';
import { FormControl, ValidatorFn, Validators } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';
import { Key } from '../../core/messages';
import { Preferences } from '../../core/preferences';
import { Session, errorKey } from '../../core/session';
import { Brand, Calendar, Field, LanguageSwitch, Pager } from '../../shared/controls';
import { Icon } from '../../shared/icon';
import { Skyline } from '../../shared/skyline';

const steps = {
  signup: ['signup', 'signupHint'], activate: ['activate', 'activateHint'],
  login: ['title', 'subtitle'], verify: ['verify', 'verifyHint'],
  recover: ['recover', 'recoverHint'], reset: ['reset', 'resetHint'],
  change: ['change', 'changeHint'], choose: ['choose', 'company'],
} as const;
type Step = keyof typeof steps;

function field(...validators: ValidatorFn[]) {
  return new FormControl('', { nonNullable: true, validators: [Validators.required, ...validators] });
}

@Component({
  selector: 'app-auth',
  imports: [Brand, Calendar, Field, Icon, LanguageSwitch, Pager, Skyline],
  templateUrl: './auth.html',
  styleUrl: './auth.css',
})
export class Auth {
  protected readonly session = inject(Session);
  private readonly router = inject(Router);
  protected readonly t = inject(Preferences).text;
  protected readonly steps = steps;
  protected readonly year = new Date().getFullYear();
  protected readonly step = signal<Step>(inject(ActivatedRoute).snapshot.routeConfig?.path === 'change-password'
    ? 'change' : this.session.choosing() ? 'choose' : 'login');
  protected readonly restoredChoice = signal(this.step() === 'choose');
  protected readonly email = field(Validators.email, Validators.maxLength(256));
  protected readonly password = field();
  protected readonly code = field(Validators.maxLength(128));
  protected readonly replacement = field(Validators.minLength(12), Validators.maxLength(256),
    Validators.pattern(/^(?=.*[A-Z])(?=.*[a-z])(?=.*[0-9])(?=.*[^A-Za-z0-9]).+$/));
  protected readonly busy = signal(false);
  protected readonly error = signal<Key | null>(this.session.startupError());
  protected readonly notice = signal<Key | null>(this.session.expired() ? 'expired' :
    this.router.currentNavigation()?.extras.state?.['changed'] ? 'changed' : null);
  protected readonly page = signal(1);

  protected go(step: Step, notice: Key | null = null) {
    this.step.set(step);
    this.error.set(null);
    this.notice.set(notice);
    this.code.reset();
    this.replacement.reset();
    if (step !== 'choose') {
      this.password.reset();
      this.restoredChoice.set(false);
    }
    this.email.markAsUntouched();
  }

  private async run(action: () => Promise<void>) {
    if (this.busy()) return;
    this.busy.set(true);
    this.error.set(null);
    this.notice.set(null);
    try {
      await action();
    } catch (error) {
      if (this.step() === 'choose' && !this.session.profile()) this.go('login');
      this.error.set(errorKey(error, this.step() === 'change'));
    } finally {
      this.busy.set(false);
    }
  }

  protected pageTo(page: number) {
    void this.run(async () => {
      await this.session.companies(page);
      this.page.set(page);
    });
  }

  protected cancel() {
    if (this.step() === 'change' && !this.session.forced()) {
      void this.router.navigateByUrl('/overview');
      return;
    }
    void this.run(async () => {
      await this.session.logout();
      this.go('login');
      await this.router.navigateByUrl('/sign-in');
    });
  }

  protected submit(event?: Event, membershipId?: string, resend = false) {
    event?.preventDefault();
    void this.run(async () => {
      const step = this.step();
      const email = step === 'choose' ? this.session.profile()?.email ?? '' : this.email.value.trim();
      this.email.setValue(email);
      const code = this.code.value.trim();
      const password = this.password.value;
      const newPassword = this.replacement.value;
      if (step !== 'change' && this.email.invalid) {
        this.email.markAsTouched();
        return this.error.set('invalidEmail');
      }
      if (step === 'recover' || resend) {
        await this.session.post(resend ? 'request-verification' : 'forgot-password', { email });
        return resend ? this.notice.set('sent') : this.go('reset', 'sent');
      }
      if (step === 'signup') {
        await this.session.post('start-registration', { email });
        return this.go('activate', 'sent');
      }
      if ((step === 'verify' || step === 'reset' || step === 'activate') && (!code || this.code.invalid)) {
        this.code.markAsTouched();
        return this.error.set('required');
      }
      if ((step === 'change' || step === 'login' || step === 'choose') && !password) {
        this.password.markAsTouched();
        return this.error.set('required');
      }
      if ((step === 'change' || step === 'reset' || step === 'activate') && this.replacement.invalid) {
        this.replacement.markAsTouched();
        return this.error.set('rules');
      }
      switch (step) {
        case 'activate':
          await this.session.post('complete-registration', { email, code, newPassword });
          this.go('login', 'verified');
          await this.session.login(email, newPassword);
          await this.router.navigateByUrl('/registrations');
          return;
        case 'login':
        case 'choose': {
          if (step === 'choose' && !membershipId) return;
          const profile = await this.session.login(email, password, membershipId);
          if (profile && !profile.activeCompany && profile.companies.length) {
            this.page.set(1);
            return this.go('choose');
          }
          this.password.reset();
          await this.router.navigateByUrl(!profile ? '/change-password' :
            !profile.activeCompany && this.session.allowed('platform.registrations.submit') ? '/registrations' : '/overview');
          return;
        }
        case 'change':
          await this.session.change(password, newPassword);
          this.go('login', 'changed');
          await this.router.navigateByUrl('/sign-in', { state: { changed: true } });
          return;
        case 'verify':
          await this.session.post('verify-email', { email, code });
          return this.go('login', 'verified');
        case 'reset':
          await this.session.post('reset-password', { email, code, newPassword });
          return this.go('login', 'changed');
      }
    });
  }
}
