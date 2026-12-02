import { Component, ElementRef, inject, input, OnInit, signal, viewChild } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { loadStripe, Stripe, StripeElements } from '@stripe/stripe-js';
import { firstValueFrom } from 'rxjs';
import { errorMessage } from '../../core/errors';
import { Order } from '../../core/models';
import { OrderService } from '../../core/order.service';
import { MoneyPipe } from '../../shared/money.pipe';

type PayState = 'loading' | 'ready' | 'paying' | 'confirming' | 'unavailable';

// Collects the card payment for an order with Stripe's Payment Element.
// The order is marked paid by the API when Stripe's webhook arrives; this page waits for that.
@Component({
  selector: 'app-pay',
  imports: [RouterLink, MoneyPipe],
  template: `
    <div class="narrow">
      <h1>Pay for order #{{ id() }}</h1>
      @if (order(); as o) {
        <p class="muted">Total to pay: <strong>{{ o.total | money }}</strong></p>
      }

      @if (state() === 'unavailable') {
        <p class="alert alert-error">{{ error() ?? 'Card payments are not available.' }}</p>
        <a [routerLink]="['/orders', id()]" class="btn btn-ghost">Back to the order</a>
      } @else {
        <div class="card">
          @if (state() === 'loading') { <p class="muted">Loading the payment form…</p> }
          <div #paymentElement class="payment-element"></div>
          @if (error()) { <p class="alert alert-error">{{ error() }}</p> }
          @if (state() === 'confirming') {
            <p class="alert alert-info">Payment sent. Waiting for confirmation…</p>
          } @else {
            <button type="button" class="btn btn-primary btn-block btn-lg" [disabled]="state() !== 'ready'" (click)="pay()">
              {{ state() === 'paying' ? 'Paying…' : 'Pay now' }}
            </button>
          }
        </div>
        <p class="muted small">Unpaid card orders are cancelled after an hour. You can come back to this page from your orders.</p>
      }
    </div>
  `,
})
export class Pay implements OnInit {
  readonly id = input.required<string>();

  private readonly orders = inject(OrderService);
  private readonly router = inject(Router);
  private readonly host = viewChild<ElementRef<HTMLElement>>('paymentElement');

  protected readonly order = signal<Order | null>(null);
  protected readonly state = signal<PayState>('loading');
  protected readonly error = signal<string | null>(null);

  private stripe: Stripe | null = null;
  private elements: StripeElements | null = null;

  async ngOnInit(): Promise<void> {
    const id = Number(this.id());
    try {
      const order = await firstValueFrom(this.orders.getOrder(id));
      this.order.set(order);
      if (!order.awaitingPayment) {
        void this.router.navigate(['/orders', id]);
        return;
      }

      const config = await firstValueFrom(this.orders.getPaymentConfig());
      if (!config.cardPaymentsEnabled || !config.publishableKey) {
        this.state.set('unavailable');
        return;
      }

      const payment = await firstValueFrom(this.orders.startPayment(id));
      this.stripe = await loadStripe(config.publishableKey);
      if (!this.stripe) throw new Error('Stripe failed to load');

      this.elements = this.stripe.elements({
        clientSecret: payment.clientSecret,
        appearance: { theme: 'stripe', variables: { colorPrimary: '#d9480f', borderRadius: '10px' } },
      });
      this.elements.create('payment').mount(this.host()!.nativeElement);
      this.state.set('ready');
    } catch (error) {
      this.error.set(errorMessage(error, "Couldn't start the payment. Try again in a moment."));
      this.state.set('unavailable');
    }
  }

  async pay(): Promise<void> {
    if (!this.stripe || !this.elements) return;
    this.state.set('paying');
    this.error.set(null);

    const { error } = await this.stripe.confirmPayment({
      elements: this.elements,
      // Used only by payment methods that leave the page (e.g. bank redirects).
      confirmParams: { return_url: `${location.origin}/orders/${this.id()}?paid=1` },
      redirect: 'if_required',
    });

    if (error) {
      this.error.set(error.message ?? 'The payment failed. Check your details and try again.');
      this.state.set('ready');
      return;
    }

    this.state.set('confirming');
    await this.waitForConfirmation();
  }

  private async waitForConfirmation(): Promise<void> {
    const id = Number(this.id());
    for (let attempt = 0; attempt < 10; attempt++) {
      await new Promise((resolve) => setTimeout(resolve, 2000));
      const order = await firstValueFrom(this.orders.getOrder(id));
      if (order.status !== 'Pending' && order.status !== 'PaymentFailed') break;
    }
    void this.router.navigate(['/orders', id], { queryParams: { paid: 1 } });
  }
}
