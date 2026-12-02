import { DatePipe } from '@angular/common';
import { Component, inject, OnInit, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { AdminService } from '../../core/admin.service';
import { errorMessage } from '../../core/errors';
import { Coupon, CouponUpsert, DiscountType } from '../../core/models';
import { ToastService } from '../../core/toast.service';
import { MoneyPipe } from '../../shared/money.pipe';

// <input type="datetime-local"> works in local time without a zone; the API stores offsets.
function toLocalInput(value?: string | null): string {
  if (!value) return '';
  const date = new Date(value);
  return new Date(date.getTime() - date.getTimezoneOffset() * 60_000).toISOString().slice(0, 16);
}

function fromLocalInput(value: string): string | null {
  return value ? new Date(value).toISOString() : null;
}

@Component({
  selector: 'app-admin-coupons',
  imports: [ReactiveFormsModule, DatePipe, MoneyPipe],
  template: `
    <div class="two-column">
      <div class="card table-wrap">
        <table class="table">
          <thead>
            <tr><th>Code</th><th>Discount</th><th>Minimum</th><th>Expires</th><th>Used</th><th>Active</th><th></th></tr>
          </thead>
          <tbody>
            @for (coupon of coupons(); track coupon.id) {
              <tr [class.selected]="editingId() === coupon.id">
                <td><strong>{{ coupon.code }}</strong><br /><span class="muted small">{{ coupon.description }}</span></td>
                <td>{{ coupon.discountType === 'Percentage' ? coupon.value + '%' : (coupon.value | money) }}</td>
                <td>{{ coupon.minimumSubtotal ? (coupon.minimumSubtotal | money) : '—' }}</td>
                <td>{{ coupon.expiresAt ? (coupon.expiresAt | date: 'mediumDate') : '—' }}</td>
                <td>{{ coupon.timesUsed }}{{ coupon.maxUses ? ' / ' + coupon.maxUses : '' }}</td>
                <td>{{ coupon.isActive ? 'Yes' : 'No' }}</td>
                <td class="actions">
                  <button type="button" class="btn btn-ghost btn-sm" (click)="edit(coupon)">Edit</button>
                  <button type="button" class="btn btn-danger btn-sm" (click)="remove(coupon)">Delete</button>
                </td>
              </tr>
            } @empty {
              <tr><td colspan="7" class="muted">No coupons yet.</td></tr>
            }
          </tbody>
        </table>
      </div>

      <form class="card" [formGroup]="form" (ngSubmit)="save()">
        <h2>{{ editingId() ? 'Edit coupon' : 'New coupon' }}</h2>
        <label class="field"><span>Code</span><input formControlName="code" placeholder="SUMMER25" /></label>
        <label class="field"><span>Description</span><input formControlName="description" /></label>
        <div class="form-grid">
          <label class="field">
            <span>Type</span>
            <select formControlName="discountType">
              <option value="Percentage">Percentage</option>
              <option value="FixedAmount">Fixed amount</option>
            </select>
          </label>
          <label class="field"><span>Value</span><input type="number" min="0.01" step="0.01" formControlName="value" /></label>
          <label class="field"><span>Minimum subtotal</span><input type="number" min="0" step="0.01" formControlName="minimumSubtotal" /></label>
          <label class="field"><span>Max uses</span><input type="number" min="1" step="1" formControlName="maxUses" /></label>
          <label class="field"><span>Starts</span><input type="datetime-local" formControlName="startsAt" /></label>
          <label class="field"><span>Expires</span><input type="datetime-local" formControlName="expiresAt" /></label>
        </div>
        <label class="checkbox"><input type="checkbox" formControlName="isActive" /> Active</label>
        @if (error()) { <p class="alert alert-error">{{ error() }}</p> }
        <div class="form-actions">
          <button type="submit" class="btn btn-primary" [disabled]="saving()">{{ editingId() ? 'Save coupon' : 'Create coupon' }}</button>
          @if (editingId()) { <button type="button" class="btn btn-ghost" (click)="reset()">Cancel</button> }
        </div>
      </form>
    </div>
  `,
})
export class AdminCoupons implements OnInit {
  private readonly admin = inject(AdminService);
  private readonly toast = inject(ToastService);

  protected readonly coupons = signal<Coupon[]>([]);
  protected readonly editingId = signal<number | null>(null);
  protected readonly saving = signal(false);
  protected readonly error = signal<string | null>(null);

  protected readonly form = inject(FormBuilder).group({
    code: ['', [Validators.required, Validators.pattern(/^[A-Za-z0-9_-]{3,50}$/)]],
    description: [''],
    discountType: ['Percentage' as DiscountType, Validators.required],
    value: [10 as number | null, [Validators.required, Validators.min(0.01)]],
    minimumSubtotal: [null as number | null],
    maxUses: [null as number | null],
    startsAt: [''],
    expiresAt: [''],
    isActive: [true],
  });

  ngOnInit(): void {
    this.load();
  }

  private load(): void {
    this.admin.getCoupons().subscribe({ next: (c) => this.coupons.set(c), error: (e) => this.toast.error(errorMessage(e)) });
  }

  edit(coupon: Coupon): void {
    this.editingId.set(coupon.id);
    this.error.set(null);
    this.form.setValue({
      code: coupon.code,
      description: coupon.description,
      discountType: coupon.discountType,
      value: coupon.value,
      minimumSubtotal: coupon.minimumSubtotal ?? null,
      maxUses: coupon.maxUses ?? null,
      startsAt: toLocalInput(coupon.startsAt),
      expiresAt: toLocalInput(coupon.expiresAt),
      isActive: coupon.isActive,
    });
  }

  reset(): void {
    this.editingId.set(null);
    this.error.set(null);
    this.form.reset({ discountType: 'Percentage', value: 10, isActive: true, code: '', description: '', startsAt: '', expiresAt: '' });
  }

  save(): void {
    if (this.form.invalid) {
      this.error.set('Use a 3–50 character code (letters, digits, - or _) and a value above zero.');
      return;
    }
    const v = this.form.getRawValue();
    const coupon: CouponUpsert = {
      code: v.code!,
      description: v.description ?? '',
      discountType: v.discountType!,
      value: Number(v.value),
      minimumSubtotal: v.minimumSubtotal || null,
      maxUses: v.maxUses || null,
      startsAt: fromLocalInput(v.startsAt ?? ''),
      expiresAt: fromLocalInput(v.expiresAt ?? ''),
      isActive: !!v.isActive,
    };
    const id = this.editingId();
    this.saving.set(true);
    this.error.set(null);
    (id ? this.admin.updateCoupon(id, coupon) : this.admin.createCoupon(coupon)).subscribe({
      next: (saved) => {
        this.saving.set(false);
        this.toast.success(`Saved coupon ${saved.code}.`);
        this.reset();
        this.load();
      },
      error: (error) => {
        this.saving.set(false);
        this.error.set(errorMessage(error));
      },
    });
  }

  remove(coupon: Coupon): void {
    if (!confirm(`Delete coupon ${coupon.code}? Orders that used it keep their discount.`)) return;
    this.admin.deleteCoupon(coupon.id).subscribe({
      next: () => {
        if (this.editingId() === coupon.id) this.reset();
        this.load();
      },
      error: (error) => this.toast.error(errorMessage(error)),
    });
  }
}
