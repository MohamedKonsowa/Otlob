import { DatePipe } from '@angular/common';
import { Component, inject, OnInit, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { AuthService } from '../../core/auth.service';
import { errorMessage } from '../../core/errors';
import { CurrentUser } from '../../core/models';
import { ToastService } from '../../core/toast.service';
import { MoneyPipe } from '../../shared/money.pipe';
import { PASSWORD_HINT, passwordsMatch } from './register';

@Component({
  selector: 'app-profile',
  imports: [ReactiveFormsModule, RouterLink, DatePipe, MoneyPipe],
  template: `
    <h1>Your account</h1>
    <div class="stack narrow-wide">
      @if (auth.user(); as user) {
        <section class="card">
          <h2>Details</h2>
          <p><strong>{{ user.displayName }}</strong><br />{{ user.email }}</p>
          @if (user.emailConfirmed) {
            <p class="badge badge-success">Email confirmed</p>
          } @else {
            <p class="alert alert-info">
              Your email isn't confirmed yet.
              <button type="button" class="link-button" [disabled]="resending()" (click)="resend()">Send the confirmation email again</button>
            </p>
          }
          @if (stats(); as s) {
            <p class="muted">
              {{ s.ordersCount }} {{ s.ordersCount === 1 ? 'order' : 'orders' }} · {{ s.totalSpent | money }} spent
              @if (s.lastOrderDate) { · last order {{ s.lastOrderDate | date: 'mediumDate' }} }
            </p>
          }
          <p><a routerLink="/orders">View my orders</a></p>
        </section>
      }

      <section class="card">
        <h2>Address</h2>
        <form class="form-grid" [formGroup]="address" (ngSubmit)="saveAddress()">
          <label class="field"><span>First name</span><input formControlName="firstName" autocomplete="given-name" /></label>
          <label class="field"><span>Last name</span><input formControlName="lastName" autocomplete="family-name" /></label>
          <label class="field span-2"><span>Street</span><input formControlName="street" autocomplete="street-address" /></label>
          <label class="field"><span>City</span><input formControlName="city" autocomplete="address-level2" /></label>
          <label class="field"><span>Country</span><input formControlName="country" autocomplete="country-name" /></label>
          <div class="form-actions span-2">
            <button type="submit" class="btn btn-primary" [disabled]="address.invalid || savingAddress()">{{ savingAddress() ? 'Saving…' : 'Save address' }}</button>
          </div>
        </form>
      </section>

      <section class="card">
        <h2>Change password</h2>
        <form [formGroup]="password" (ngSubmit)="changePassword()">
          <label class="field"><span>Current password</span><input type="password" formControlName="currentPassword" autocomplete="current-password" /></label>
          <label class="field">
            <span>New password</span>
            <input type="password" formControlName="password" autocomplete="new-password" />
            <small class="muted">{{ hint }}</small>
          </label>
          <label class="field"><span>Confirm new password</span><input type="password" formControlName="confirmPassword" autocomplete="new-password" /></label>
          @if (passwordError()) { <p class="alert alert-error">{{ passwordError() }}</p> }
          <button type="submit" class="btn btn-primary" [disabled]="changingPassword()">{{ changingPassword() ? 'Saving…' : 'Change password' }}</button>
          <p class="muted small">Changing your password signs you out on your other devices.</p>
        </form>
      </section>
    </div>
  `,
})
export class Profile implements OnInit {
  protected readonly auth = inject(AuthService);
  private readonly toast = inject(ToastService);
  private readonly fb = inject(FormBuilder).nonNullable;
  protected readonly hint = PASSWORD_HINT;

  protected readonly address = this.fb.group({
    firstName: ['', [Validators.required, Validators.maxLength(100)]],
    lastName: ['', [Validators.required, Validators.maxLength(100)]],
    street: ['', [Validators.required, Validators.maxLength(200)]],
    city: ['', [Validators.required, Validators.maxLength(100)]],
    country: ['', [Validators.required, Validators.maxLength(100)]],
  });

  protected readonly password = this.fb.group(
    { currentPassword: ['', Validators.required], password: ['', Validators.required], confirmPassword: ['', Validators.required] },
    { validators: passwordsMatch },
  );

  protected readonly savingAddress = signal(false);
  protected readonly changingPassword = signal(false);
  protected readonly passwordError = signal<string | null>(null);
  protected readonly resending = signal(false);
  protected readonly stats = signal<CurrentUser | null>(null);

  ngOnInit(): void {
    // Refresh name, roles and confirmation status from the server, and get the order stats.
    this.auth.me().subscribe({ next: (user) => this.stats.set(user), error: () => undefined });
    this.auth.getAddress().subscribe({ next: (a) => this.address.patchValue(a), error: () => undefined });
  }

  saveAddress(): void {
    this.savingAddress.set(true);
    this.auth.saveAddress(this.address.getRawValue()).subscribe({
      next: () => {
        this.savingAddress.set(false);
        this.toast.success('Address saved.');
      },
      error: (error) => {
        this.savingAddress.set(false);
        this.toast.error(errorMessage(error));
      },
    });
  }

  changePassword(): void {
    if (this.password.invalid) {
      this.passwordError.set(this.password.hasError('mismatch') ? "The new passwords don't match." : 'Fill in all three fields.');
      return;
    }
    this.changingPassword.set(true);
    this.passwordError.set(null);
    const { currentPassword, password } = this.password.getRawValue();
    this.auth.changePassword(currentPassword, password).subscribe({
      next: () => {
        this.changingPassword.set(false);
        this.password.reset();
        this.toast.success('Password changed.');
      },
      error: (error) => {
        this.changingPassword.set(false);
        this.passwordError.set(errorMessage(error));
      },
    });
  }

  resend(): void {
    this.resending.set(true);
    this.auth.resendConfirmation().subscribe({
      next: () => this.toast.success('Confirmation email sent.'),
      error: (error) => {
        this.resending.set(false);
        this.toast.error(errorMessage(error));
      },
    });
  }
}
