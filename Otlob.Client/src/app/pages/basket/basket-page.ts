import { Component, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { BasketService } from '../../core/basket.service';
import { errorMessage } from '../../core/errors';
import { BasketItem } from '../../core/models';
import { ToastService } from '../../core/toast.service';
import { MoneyPipe } from '../../shared/money.pipe';

@Component({
  selector: 'app-basket-page',
  imports: [RouterLink, MoneyPipe],
  template: `
    <h1>Your basket</h1>
    @if (basket.basket(); as b) {
      @if (b.items.length) {
        <div class="two-column">
          <ul class="card line-items">
            @for (item of b.items; track item.productId) {
              <li class="line-item" [class.dimmed]="busy() === item.productId">
                <img [src]="item.pictureUrl" [alt]="item.productName" />
                <div class="line-item-info">
                  <a [routerLink]="['/products', item.productId]">{{ item.productName }}</a>
                  <span class="muted">{{ item.brand }} · {{ item.price | money }} each</span>
                  @if (item.quantity > item.stockQuantity) {
                    <span class="badge badge-warn">Only {{ item.stockQuantity }} left — lower the quantity</span>
                  }
                </div>
                <div class="stepper" role="group" [attr.aria-label]="'Quantity of ' + item.productName">
                  <button type="button" (click)="change(item, item.quantity - 1)" aria-label="One fewer">−</button>
                  <span>{{ item.quantity }}</span>
                  <button type="button" (click)="change(item, item.quantity + 1)" [disabled]="item.quantity >= item.stockQuantity" aria-label="One more">+</button>
                </div>
                <strong class="line-total">{{ item.price * item.quantity | money }}</strong>
                <button type="button" class="link-button danger" (click)="change(item, 0)">Remove</button>
              </li>
            }
          </ul>

          <aside class="card summary">
            <h2>Summary</h2>
            <div class="summary-row"><span>Subtotal</span><strong>{{ basket.subtotal() | money }}</strong></div>
            <p class="muted small">Delivery and discounts are added at checkout.</p>
            <a routerLink="/checkout" class="btn btn-primary btn-block">Checkout</a>
            <a routerLink="/shop" class="btn btn-ghost btn-block">Keep shopping</a>
          </aside>
        </div>
      } @else {
        <div class="empty">
          <p>Your basket is empty.</p>
          <a routerLink="/shop" class="btn btn-primary">Browse products</a>
        </div>
      }
    } @else {
      <p class="muted">Loading…</p>
    }
  `,
})
export class BasketPage {
  protected readonly basket = inject(BasketService);
  private readonly toast = inject(ToastService);
  protected readonly busy = signal<number | null>(null);

  protected change(item: BasketItem, quantity: number): void {
    this.busy.set(item.productId);
    this.basket.setQuantity(item.productId, Math.max(0, quantity)).subscribe({
      next: () => this.busy.set(null),
      error: (error) => {
        this.busy.set(null);
        this.toast.error(errorMessage(error));
      },
    });
  }
}
