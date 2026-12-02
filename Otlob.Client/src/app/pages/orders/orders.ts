import { DatePipe } from '@angular/common';
import { Component, inject, OnInit, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { errorMessage } from '../../core/errors';
import { Order } from '../../core/models';
import { OrderService } from '../../core/order.service';
import { MoneyPipe } from '../../shared/money.pipe';
import { StatusBadge } from '../../shared/status-badge';

@Component({
  selector: 'app-orders',
  imports: [RouterLink, DatePipe, MoneyPipe, StatusBadge],
  template: `
    <h1>My orders</h1>
    @if (error()) {
      <p class="alert alert-error">{{ error() }}</p>
    } @else if (orders(); as list) {
      @if (list.length) {
        <div class="card table-wrap">
          <table class="table">
            <thead>
              <tr><th>Order</th><th>Date</th><th>Items</th><th>Total</th><th>Status</th><th></th></tr>
            </thead>
            <tbody>
              @for (order of list; track order.id) {
                <tr>
                  <td><a [routerLink]="['/orders', order.id]">#{{ order.id }}</a></td>
                  <td>{{ order.orderDate | date: 'medium' }}</td>
                  <td>{{ itemCount(order) }}</td>
                  <td>{{ order.total | money }}</td>
                  <td><app-status-badge [status]="order.status" /></td>
                  <td class="actions">
                    @if (order.awaitingPayment) {
                      <a [routerLink]="['/orders', order.id, 'pay']" class="btn btn-primary btn-sm">Pay</a>
                    }
                    <a [routerLink]="['/orders', order.id]" class="btn btn-ghost btn-sm">View</a>
                  </td>
                </tr>
              }
            </tbody>
          </table>
        </div>
      } @else {
        <div class="empty">
          <p>You haven't ordered anything yet.</p>
          <a routerLink="/shop" class="btn btn-primary">Start shopping</a>
        </div>
      }
    } @else {
      <p class="muted">Loading…</p>
    }
  `,
})
export class Orders implements OnInit {
  private readonly orderService = inject(OrderService);
  protected readonly orders = signal<Order[] | null>(null);
  protected readonly error = signal<string | null>(null);

  ngOnInit(): void {
    this.orderService.getOrders().subscribe({
      next: (orders) => this.orders.set(orders),
      error: (error) => this.error.set(errorMessage(error)),
    });
  }

  protected itemCount(order: Order): number {
    return order.items.reduce((n, i) => n + i.quantity, 0);
  }
}
