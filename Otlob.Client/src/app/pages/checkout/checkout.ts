import { Component, computed, inject, OnInit, signal } from '@angular/core';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { AuthService } from '../../core/auth.service';
import { BasketService } from '../../core/basket.service';
import { errorMessage } from '../../core/errors';
import { CouponQuote, DeliveryMethod, PaymentMethod } from '../../core/models';
import { OrderService } from '../../core/order.service';
import { ToastService } from '../../core/toast.service';
import { MoneyPipe } from '../../shared/money.pipe';

@Component({
  selector: 'app-checkout',
  imports: [ReactiveFormsModule, FormsModule, RouterLink, MoneyPipe],
  templateUrl: './checkout.html',
})
export class Checkout implements OnInit {
  protected readonly basket = inject(BasketService);
  private readonly orders = inject(OrderService);
  private readonly auth = inject(AuthService);
  private readonly toast = inject(ToastService);
  private readonly router = inject(Router);

  protected readonly form = inject(FormBuilder).nonNullable.group({
    firstName: ['', [Validators.required, Validators.maxLength(100)]],
    lastName: ['', [Validators.required, Validators.maxLength(100)]],
    street: ['', [Validators.required, Validators.maxLength(200)]],
    city: ['', [Validators.required, Validators.maxLength(100)]],
    country: ['Egypt', [Validators.required, Validators.maxLength(100)]],
    saveAddress: [true],
  });

  protected readonly deliveryMethods = signal<DeliveryMethod[]>([]);
  protected readonly deliveryMethodId = signal<number | null>(null);
  protected readonly paymentMethod = signal<PaymentMethod>('CashOnDelivery');
  protected readonly cardEnabled = signal(false);

  protected couponCode = '';
  protected readonly coupon = signal<CouponQuote | null>(null);
  protected readonly couponError = signal<string | null>(null);

  protected readonly placing = signal(false);
  protected readonly error = signal<string | null>(null);

  protected readonly shipping = computed(() => this.deliveryMethods().find((d) => d.id === this.deliveryMethodId())?.cost ?? 0);
  protected readonly discount = computed(() => this.coupon()?.discount ?? 0);
  protected readonly total = computed(() => this.basket.subtotal() - this.discount() + this.shipping());

  ngOnInit(): void {
    this.orders.getDeliveryMethods().subscribe((methods) => {
      this.deliveryMethods.set(methods);
      this.deliveryMethodId.set((methods.find((m) => m.shortName === 'Standard') ?? methods[0])?.id ?? null);
    });
    this.orders.getPaymentConfig().subscribe((config) => this.cardEnabled.set(config.cardPaymentsEnabled));
    this.auth.getAddress().subscribe({
      next: (address) => this.form.patchValue({ ...address, saveAddress: false }),
      error: () => undefined, // No saved address yet.
    });
  }

  protected applyCoupon(): void {
    const code = this.couponCode.trim();
    if (!code) return;
    this.couponError.set(null);
    this.orders.quoteCoupon(code, this.basket.id).subscribe({
      next: (quote) => this.coupon.set(quote),
      error: (error) => {
        this.coupon.set(null);
        this.couponError.set(errorMessage(error));
      },
    });
  }

  protected removeCoupon(): void {
    this.coupon.set(null);
    this.couponCode = '';
  }

  protected placeOrder(): void {
    this.error.set(null);
    if (this.form.invalid || !this.deliveryMethodId()) {
      this.form.markAllAsTouched();
      this.error.set('Fill in your delivery address and choose a delivery method.');
      return;
    }

    const { saveAddress, ...address } = this.form.getRawValue();
    if (saveAddress) this.auth.saveAddress(address).subscribe({ error: () => undefined });

    this.placing.set(true);
    this.orders
      .createOrder({
        basketId: this.basket.id,
        deliveryMethodId: this.deliveryMethodId()!,
        shipToAddress: address,
        paymentMethod: this.paymentMethod(),
        couponCode: this.coupon()?.code ?? null,
      })
      .subscribe({
        next: (order) => {
          this.basket.reset();
          if (order.paymentMethod === 'Card') {
            void this.router.navigate(['/orders', order.id, 'pay']);
          } else {
            this.toast.success(`Order #${order.id} placed.`);
            void this.router.navigate(['/orders', order.id], { queryParams: { placed: 1 } });
          }
        },
        error: (error) => {
          this.placing.set(false);
          this.error.set(errorMessage(error));
          // Stock may have changed: show the basket as it is now.
          this.basket.load();
        },
      });
  }

  protected invalid(control: keyof typeof this.form.controls): boolean {
    const c = this.form.controls[control];
    return c.invalid && c.touched;
  }
}
