import { Component, inject, input, OnInit, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { AuthService } from '../../core/auth.service';
import { errorMessage } from '../../core/errors';

// Opened from the link in the confirmation email: /account/confirm-email?userId=...&token=...
@Component({
  selector: 'app-confirm-email',
  imports: [RouterLink],
  template: `
    <div class="narrow card auth-card">
      <h1>Confirm your email</h1>
      @switch (state()) {
        @case ('working') { <p class="muted">Confirming…</p> }
        @case ('done') {
          <p class="alert alert-success">Thanks, your email address is confirmed.</p>
          <a routerLink="/shop" class="btn btn-primary btn-block">Continue shopping</a>
        }
        @case ('failed') {
          <p class="alert alert-error">{{ error() }}</p>
          <a routerLink="/account" class="btn btn-ghost btn-block">Send a new link from your account</a>
        }
      }
    </div>
  `,
})
export class ConfirmEmail implements OnInit {
  readonly userId = input<string>();
  readonly token = input<string>();

  private readonly auth = inject(AuthService);
  protected readonly state = signal<'working' | 'done' | 'failed'>('working');
  protected readonly error = signal<string>('This link is incomplete.');

  ngOnInit(): void {
    const userId = this.userId();
    const token = this.token();
    if (!userId || !token) {
      this.state.set('failed');
      return;
    }
    this.auth.confirmEmail(userId, token).subscribe({
      next: () => this.state.set('done'),
      error: (error) => {
        this.error.set(errorMessage(error));
        this.state.set('failed');
      },
    });
  }
}
