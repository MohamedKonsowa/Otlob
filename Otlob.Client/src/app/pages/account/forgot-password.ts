import { Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { AuthService } from '../../core/auth.service';
import { errorMessage } from '../../core/errors';

@Component({
  selector: 'app-forgot-password',
  imports: [ReactiveFormsModule, RouterLink],
  template: `
    <div class="narrow card auth-card">
      <h1>Reset your password</h1>
      @if (sent()) {
        <p class="alert alert-success">If that email is registered, we've sent a link to reset the password. It expires in 24 hours.</p>
        <a routerLink="/account/login" class="btn btn-ghost btn-block">Back to sign in</a>
      } @else {
        <p class="muted">Enter your email and we'll send you a link to choose a new password.</p>
        <form [formGroup]="form" (ngSubmit)="submit()">
          <label class="field">
            <span>Email</span>
            <input type="email" formControlName="email" autocomplete="email" />
          </label>
          @if (error()) { <p class="alert alert-error">{{ error() }}</p> }
          <button type="submit" class="btn btn-primary btn-block" [disabled]="busy() || form.invalid">{{ busy() ? 'Sending…' : 'Send reset link' }}</button>
        </form>
      }
    </div>
  `,
})
export class ForgotPassword {
  private readonly auth = inject(AuthService);
  protected readonly busy = signal(false);
  protected readonly sent = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly form = inject(FormBuilder).nonNullable.group({ email: ['', [Validators.required, Validators.email]] });

  submit(): void {
    this.busy.set(true);
    this.error.set(null);
    this.auth.forgotPassword(this.form.getRawValue().email).subscribe({
      next: () => this.sent.set(true),
      error: (error) => {
        this.busy.set(false);
        this.error.set(errorMessage(error));
      },
    });
  }
}
