import { DatePipe } from '@angular/common';
import { Component, inject, OnInit, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { AdminService } from '../../core/admin.service';
import { errorMessage } from '../../core/errors';
import { ORDER_STATUS_LABELS, Order, OrderStatus, Pagination } from '../../core/models';
import { ToastService } from '../../core/toast.service';
import { MoneyPipe } from '../../shared/money.pipe';
import { Pager } from '../../shared/pager';
import { StatusBadge } from '../../shared/status-badge';

interface StatusAction {
  status: OrderStatus;
  label: string;
  danger?: boolean;
}

// Mirrors the API's rules (OrderStatusRules) so only valid next steps are offered.
function nextActions(order: Order): StatusAction[] {
  const actions: StatusAction[] = [];
  if ((order.status === 'Pending' && order.paymentMethod === 'CashOnDelivery') || order.status === 'PaymentReceived') {
    actions.push({ status: 'Confirmed', label: 'Confirm' });
  }
  if (order.status === 'Confirmed' || order.status === 'PaymentReceived') actions.push({ status: 'Shipped', label: 'Mark shipped' });
  if (order.status === 'Shipped') actions.push({ status: 'Delivered', label: 'Mark delivered' });
  if (order.canCancel) actions.push({ status: 'Cancelled', label: order.paidAt ? 'Cancel and refund' : 'Cancel', danger: true });
  return actions;
}

@Component({
  selector: 'app-admin-orders',
  imports: [FormsModule, DatePipe, MoneyPipe, Pager, StatusBadge],
  template: `
    <form class="toolbar-group" (ngSubmit)="load(1)">
      <select name="status" [(ngModel)]="status" (change)="load(1)" aria-label="Filter by status">
        <option value="">All statuses</option>
        @for (s of statuses; track s) {
          <option [value]="s">{{ labels[s] }}</option>
        }
      </select>
      <input type="search" name="search" [(ngModel)]="search" placeholder="Buyer email or #order" aria-label="Search orders" />
      <button type="submit" class="btn btn-ghost btn-sm">Search</button>
    </form>

    @if (page(); as p) {
      <p class="muted">{{ p.count }} {{ p.count === 1 ? 'order' : 'orders' }}</p>
      <div class="card table-wrap">
        <table class="table">
          <thead>
            <tr><th>Order</th><th>Date</th><th>Buyer</th><th>Total</th><th>Payment</th><th>Status</th><th></th></tr>
          </thead>
          <tbody>
            @for (order of p.data; track order.id) {
              <tr [class.selected]="expanded() === order.id">
                <td><button type="button" class="link-button" (click)="toggle(order.id)">#{{ order.id }}</button></td>
                <td>{{ order.orderDate | date: 'short' }}</td>
                <td>{{ order.buyerEmail }}</td>
                <td>{{ order.total | money }}</td>
                <td>{{ order.paymentMethod === 'Card' ? 'Card' : 'Cash' }}</td>
                <td><app-status-badge [status]="order.status" /></td>
                <td class="actions">
                  @for (action of actions(order); track action.status) {
                    <button type="button" class="btn btn-sm" [class.btn-danger]="action.danger" [class.btn-ghost]="!action.danger"
                            [disabled]="busy() === order.id" (click)="setStatus(order, action)">{{ action.label }}</button>
                  }
                </td>
              </tr>
              @if (expanded() === order.id) {
                <tr class="details-row">
                  <td colspan="7">
                    <div class="order-details">
                      <ul>
                        @for (item of order.items; track item.productId) {
                          <li>{{ item.quantity }} × {{ item.productName }} — {{ item.price * item.quantity | money }}</li>
                        }
                      </ul>
                      <p>
                        {{ order.shipToAddress.firstName }} {{ order.shipToAddress.lastName }}, {{ order.shipToAddress.street }},
                        {{ order.shipToAddress.city }}, {{ order.shipToAddress.country }} · {{ order.deliveryMethod }}
                      </p>
                      @if (order.couponCode) { <p>Coupon {{ order.couponCode }}: −{{ order.discount | money }}</p> }
                    </div>
                  </td>
                </tr>
              }
            } @empty {
              <tr><td colspan="7" class="muted">No orders found.</td></tr>
            }
          </tbody>
        </table>
      </div>
      <app-pager [pageIndex]="p.pageIndex" [pageSize]="p.pageSize" [count]="p.count" (pageChange)="load($event)" />
    } @else {
      <p class="muted">Loading…</p>
    }
  `,
})
export class AdminOrders implements OnInit {
  private readonly admin = inject(AdminService);
  private readonly toast = inject(ToastService);

  protected readonly statuses = Object.keys(ORDER_STATUS_LABELS) as OrderStatus[];
  protected readonly labels = ORDER_STATUS_LABELS;
  protected status: OrderStatus | '' = '';
  protected search = '';
  protected readonly page = signal<Pagination<Order> | null>(null);
  protected readonly expanded = signal<number | null>(null);
  protected readonly busy = signal<number | null>(null);
  protected readonly actions = nextActions;

  ngOnInit(): void {
    this.load(1);
  }

  load(pageIndex: number): void {
    this.admin.getOrders({ pageIndex, pageSize: 20, status: this.status, search: this.search.trim() }).subscribe({
      next: (page) => this.page.set(page),
      error: (error) => this.toast.error(errorMessage(error)),
    });
  }

  toggle(id: number): void {
    this.expanded.set(this.expanded() === id ? null : id);
  }

  setStatus(order: Order, action: StatusAction): void {
    if (action.danger && !confirm(`${action.label} order #${order.id}?`)) return;
    this.busy.set(order.id);
    this.admin.setOrderStatus(order.id, action.status).subscribe({
      next: (updated) => {
        this.busy.set(null);
        this.page.update((p) => (p ? { ...p, data: p.data.map((o) => (o.id === updated.id ? updated : o)) } : p));
        this.toast.success(`Order #${order.id} is now ${ORDER_STATUS_LABELS[updated.status].toLowerCase()}.`);
      },
      error: (error) => {
        this.busy.set(null);
        this.toast.error(errorMessage(error));
      },
    });
  }
}
