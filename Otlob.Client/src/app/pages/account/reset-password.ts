import { Component, inject, input, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { AuthService } from '../../core/auth.service';
import { errorMessage } from '../../core/errors';
import { PASSWORD_HINT, passwordsMatch } from './register';

// Opened from the link in the reset email: /account/reset-password?email=...&token=...
@Component({
  selector: 'app-reset-password',
  imports: [ReactiveFormsModule, RouterLink],
  template: `
    <div class="narrow card auth-card">
      <h1>Choose a new password</h1>
      @if (!email() || !token()) {
        <p class="alert alert-error">This link is incomplete. Open the link from the email again, or ask for a new one.</p>
        <a routerLink="/account/forgot-password" class="btn btn-ghost btn-block">Ask for a new link</a>
      } @else if (done()) {
        <p class="alert alert-success">Your password has been changed. You've been signed out on all devices.</p>
        <a routerLink="/account/login" class="btn btn-primary btn-block">Sign in</a>
      } @else {
        <p class="muted">For {{ email() }}</p>
        <form [formGroup]="form" (ngSubmit)="submit()">
          <label class="field">
            <span>New password</span>
            <input type="password" formControlName="password" autocomplete="new-password" />
            <small class="muted">{{ hint }}</small>
          </label>
          <label class="field">
            <span>Confirm new password</span>
            <input type="password" formControlName="confirmPassword" autocomplete="new-password" />
          </label>
          @if (error()) { <p class="alert alert-error">{{ error() }}</p> }
          <button type="submit" class="btn btn-primary btn-block" [disabled]="busy()">{{ busy() ? 'Saving…' : 'Change password' }}</button>
        </form>
      }
    </div>
  `,
})
export class ResetPassword {
  readonly email = input<string>();
  readonly token = input<string>();

  private readonly auth = inject(AuthService);
  protected readonly busy = signal(false);
  protected readonly done = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly hint = PASSWORD_HINT;

  protected readonly form = inject(FormBuilder).nonNullable.group(
    { password: ['', Validators.required], confirmPassword: ['', Validators.required] },
    { validators: passwordsMatch },
  );

  submit(): void {
    if (this.form.invalid) {
      this.error.set(this.form.hasError('mismatch') ? "The passwords don't match." : 'Enter your new password twice.');
      return;
    }
    this.busy.set(true);
    this.error.set(null);
    this.auth.resetPassword(this.email()!, this.token()!, this.form.getRawValue().password).subscribe({
      next: () => this.done.set(true),
      error: (error) => {
        this.busy.set(false);
        this.error.set(errorMessage(error));
      },
    });
  }
}
