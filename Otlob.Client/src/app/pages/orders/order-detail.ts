import { DatePipe } from '@angular/common';
import { Component, inject, input, OnInit, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { errorMessage } from '../../core/errors';
import { Order } from '../../core/models';
import { OrderService } from '../../core/order.service';
import { ToastService } from '../../core/toast.service';
import { MoneyPipe } from '../../shared/money.pipe';
import { StatusBadge } from '../../shared/status-badge';

@Component({
  selector: 'app-order-detail',
  imports: [RouterLink, DatePipe, MoneyPipe, StatusBadge],
  template: `
    @if (error()) {
      <p class="alert alert-error">{{ error() }}</p>
      <a routerLink="/orders" class="btn btn-ghost">Back to my orders</a>
    } @else if (order(); as o) {
      @if (placed()) {
        <p class="alert alert-success">Thanks! Your order has been placed. We'll confirm it shortly.</p>
      }
      @if (paid() && o.status === 'PaymentReceived') {
        <p class="alert alert-success">Payment received. Thank you!</p>
      } @else if (paid() && o.awaitingPayment) {
        <p class="alert alert-info">We're still confirming your payment. Refresh in a moment.</p>
      }

      <div class="page-head">
        <div>
          <h1>Order #{{ o.id }}</h1>
          <p class="muted">Placed {{ o.orderDate | date: 'medium' }}</p>
        </div>
        <app-status-badge [status]="o.status" />
      </div>

      <div class="two-column">
        <div class="stack">
          <ul class="card line-items">
            @for (item of o.items; track item.productId) {
              <li class="line-item">
                <img [src]="item.pictureUrl" [alt]="item.productName" />
                <div class="line-item-info">
                  <a [routerLink]="['/products', item.productId]">{{ item.productName }}</a>
                  <span class="muted">{{ item.quantity }} × {{ item.price | money }}</span>
                </div>
                <strong class="line-total">{{ item.price * item.quantity | money }}</strong>
              </li>
            }
          </ul>
          <section class="card">
            <h2>Delivery</h2>
            <p>
              {{ o.shipToAddress.firstName }} {{ o.shipToAddress.lastName }}<br />
              {{ o.shipToAddress.street }}<br />
              {{ o.shipToAddress.city }}, {{ o.shipToAddress.country }}
            </p>
            <p class="muted">{{ o.deliveryMethod }}</p>
          </section>
        </div>

        <aside class="card summary">
          <h2>Summary</h2>
          <div class="summary-row"><span>Subtotal</span><span>{{ o.subtotal | money }}</span></div>
          @if (o.discount) {
            <div class="summary-row discount"><span>Discount ({{ o.couponCode }})</span><span>−{{ o.discount | money }}</span></div>
          }
          <div class="summary-row"><span>Delivery</span><span>{{ o.shippingPrice | money }}</span></div>
          <div class="summary-row total"><span>Total</span><strong>{{ o.total | money }}</strong></div>
          <p class="muted">
            {{ o.paymentMethod === 'Card' ? 'Card' : 'Cash on delivery' }}
            @if (o.paidAt) { · paid {{ o.paidAt | date: 'medium' }} }
          </p>

          @if (o.awaitingPayment) {
            <a [routerLink]="['/orders', o.id, 'pay']" class="btn btn-primary btn-block">Pay now</a>
          }
          @if (o.canCancel) {
            <button type="button" class="btn btn-danger btn-block" [disabled]="cancelling()" (click)="cancel(o)">
              {{ cancelling() ? 'Cancelling…' : 'Cancel order' }}
            </button>
          }
        </aside>
      </div>
    } @else {
      <p class="muted">Loading…</p>
    }
  `,
})
export class OrderDetail implements OnInit {
  readonly id = input.required<string>();
  // Set by checkout (?placed=1) and the payment page (?paid=1).
  readonly placed = input<string | undefined>();
  readonly paid = input<string | undefined>();

  private readonly orders = inject(OrderService);
  private readonly toast = inject(ToastService);
  protected readonly order = signal<Order | null>(null);
  protected readonly error = signal<string | null>(null);
  protected readonly cancelling = signal(false);

  ngOnInit(): void {
    this.orders.getOrder(Number(this.id())).subscribe({
      next: (order) => this.order.set(order),
      error: (error) => this.error.set(errorMessage(error)),
    });
  }

  protected cancel(order: Order): void {
    if (!confirm(`Cancel order #${order.id}?`)) return;
    this.cancelling.set(true);
    this.orders.cancelOrder(order.id).subscribe({
      next: (updated) => {
        this.cancelling.set(false);
        this.order.set(updated);
        this.toast.success(`Order #${order.id} cancelled.`);
      },
      error: (error) => {
        this.cancelling.set(false);
        this.toast.error(errorMessage(error));
      },
    });
  }
}
