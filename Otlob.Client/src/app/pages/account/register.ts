import { Component, inject, input, signal } from '@angular/core';
import { AbstractControl, FormBuilder, ReactiveFormsModule, ValidationErrors, Validators } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { switchMap } from 'rxjs';
import { AccountFlowService } from '../../core/account-flow.service';
import { AuthService } from '../../core/auth.service';
import { errorMessage } from '../../core/errors';
import { ToastService } from '../../core/toast.service';
import { safeReturnUrl } from './login';

export function passwordsMatch(group: AbstractControl): ValidationErrors | null {
  return group.get('password')?.value === group.get('confirmPassword')?.value ? null : { mismatch: true };
}

export const PASSWORD_HINT = 'At least 6 characters, with upper- and lower-case letters, a digit and a symbol.';

@Component({
  selector: 'app-register',
  imports: [ReactiveFormsModule, RouterLink],
  template: `
    <div class="narrow card auth-card">
      <h1>Create your account</h1>
      <form [formGroup]="form" (ngSubmit)="submit()">
        <label class="field">
          <span>Name</span>
          <input formControlName="displayName" autocomplete="name" />
        </label>
        <label class="field">
          <span>Email</span>
          <input type="email" formControlName="email" autocomplete="email" />
        </label>
        <label class="field">
          <span>Password</span>
          <input type="password" formControlName="password" autocomplete="new-password" />
          <small class="muted">{{ hint }}</small>
        </label>
        <label class="field">
          <span>Confirm password</span>
          <input type="password" formControlName="confirmPassword" autocomplete="new-password" />
          @if (form.hasError('mismatch') && form.controls.confirmPassword.touched) {
            <small class="field-error">The passwords don't match.</small>
          }
        </label>
        @if (error()) { <p class="alert alert-error">{{ error() }}</p> }
        <button type="submit" class="btn btn-primary btn-block" [disabled]="busy()">{{ busy() ? 'Creating account…' : 'Create account' }}</button>
      </form>
      <p class="auth-links">
        <span>Already have an account? <a routerLink="/account/login" [queryParams]="{ returnUrl: returnUrl() }">Sign in</a></span>
      </p>
    </div>
  `,
})
export class Register {
  readonly returnUrl = input<string>();

  private readonly auth = inject(AuthService);
  private readonly accountFlow = inject(AccountFlowService);
  private readonly toast = inject(ToastService);
  private readonly router = inject(Router);
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly hint = PASSWORD_HINT;

  protected readonly form = inject(FormBuilder).nonNullable.group(
    {
      displayName: ['', [Validators.required, Validators.minLength(2), Validators.maxLength(100)]],
      email: ['', [Validators.required, Validators.email]],
      password: ['', Validators.required],
      confirmPassword: ['', Validators.required],
    },
    { validators: passwordsMatch },
  );

  submit(): void {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      this.error.set(this.form.hasError('mismatch') ? "The passwords don't match." : 'Fill in every field.');
      return;
    }
    this.busy.set(true);
    this.error.set(null);
    const { displayName, email, password } = this.form.getRawValue();
    this.auth
      .register(displayName, email, password)
      .pipe(switchMap(() => this.accountFlow.afterSignIn()))
      .subscribe({
        next: () => {
          this.toast.success('Welcome to Otlob! We sent you an email to confirm your address.');
          void this.router.navigateByUrl(safeReturnUrl(this.returnUrl()));
        },
        error: (error) => {
          this.busy.set(false);
          this.error.set(errorMessage(error));
        },
      });
  }
}
