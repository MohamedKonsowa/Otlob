import { DatePipe } from '@angular/common';
import { Component, computed, inject, input, signal } from '@angular/core';
import { takeUntilDestroyed, toObservable } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { catchError, map, of, switchMap, tap } from 'rxjs';
import { Router, RouterLink } from '@angular/router';
import { AdminService } from '../../core/admin.service';
import { AuthService } from '../../core/auth.service';
import { BasketService } from '../../core/basket.service';
import { CatalogService } from '../../core/catalog.service';
import { errorMessage } from '../../core/errors';
import { Product, Review } from '../../core/models';
import { ToastService } from '../../core/toast.service';
import { WishlistService } from '../../core/wishlist.service';
import { MoneyPipe } from '../../shared/money.pipe';
import { RatingStars } from '../../shared/rating-stars';

const REVIEW_PAGE_SIZE = 5;

@Component({
  selector: 'app-product-detail',
  imports: [FormsModule, RouterLink, MoneyPipe, RatingStars, DatePipe],
  templateUrl: './product-detail.html',
})
export class ProductDetail {
  // Bound from the :id route parameter.
  readonly id = input.required<string>();

  protected readonly auth = inject(AuthService);
  protected readonly wishlist = inject(WishlistService);
  private readonly catalog = inject(CatalogService);
  private readonly basket = inject(BasketService);
  private readonly admin = inject(AdminService);
  private readonly toast = inject(ToastService);
  private readonly router = inject(Router);

  protected readonly product = signal<Product | null>(null);
  protected readonly notFound = signal(false);
  protected readonly selectedImage = signal<string | null>(null);
  protected quantity = 1;
  protected readonly adding = signal(false);

  protected readonly gallery = computed(() => {
    const p = this.product();
    if (!p) return [];
    return [p.imageUrl, ...p.images.map((i) => i.url).filter((url) => url !== p.imageUrl)];
  });
  protected readonly quantityOptions = computed(() => {
    const max = Math.min(this.product()?.stockQuantity ?? 0, 100);
    return Array.from({ length: Math.max(max, 1) }, (_, i) => i + 1);
  });
  protected readonly inBasket = computed(() => {
    const p = this.product();
    return p ? (this.basket.basket()?.items.find((i) => i.productId === p.id)?.quantity ?? 0) : 0;
  });

  protected readonly reviews = signal<Review[]>([]);
  protected readonly reviewCount = signal(0);
  private reviewPage = 1;
  protected readonly myReview = computed(() => this.reviews().find((r) => r.isMine) ?? null);
  protected reviewRating = 5;
  protected reviewComment = '';
  protected readonly reviewError = signal<string | null>(null);
  protected readonly savingReview = signal(false);
  protected readonly editingReview = signal(false);

  constructor() {
    toObservable(this.id)
      .pipe(
        map(Number),
        tap((id) => {
          this.product.set(null);
          this.notFound.set(false);
          this.selectedImage.set(null);
          this.editingReview.set(false);
          this.quantity = 1;
          this.loadReviews(id, true);
        }),
        switchMap((id) =>
          this.catalog.getProduct(id).pipe(
            catchError(() => {
              this.notFound.set(true);
              return of(null);
            }),
          ),
        ),
        takeUntilDestroyed(),
      )
      .subscribe((product) => this.product.set(product));
  }

  private loadReviews(productId: number, reset: boolean): void {
    this.reviewPage = reset ? 1 : this.reviewPage + 1;
    this.catalog.getReviews(productId, this.reviewPage, REVIEW_PAGE_SIZE).subscribe((page) => {
      this.reviewCount.set(page.count);
      this.reviews.update((existing) => (reset ? page.data : [...existing, ...page.data]));
    });
  }

  protected moreReviews(): void {
    const p = this.product();
    if (p) this.loadReviews(p.id, false);
  }

  protected addToBasket(): void {
    const p = this.product();
    if (!p) return;
    this.adding.set(true);
    this.basket.add(p.id, this.quantity).subscribe({
      next: () => {
        this.adding.set(false);
        this.toast.success(`Added ${this.quantity} × ${p.name} to your basket.`);
      },
      error: (error) => {
        this.adding.set(false);
        this.toast.error(errorMessage(error));
      },
    });
  }

  protected toggleWishlist(): void {
    const p = this.product();
    if (!p) return;
    if (!this.auth.isLoggedIn()) {
      void this.router.navigate(['/account/login'], { queryParams: { returnUrl: this.router.url } });
      return;
    }
    this.wishlist.toggle(p).subscribe({ error: (error) => this.toast.error(errorMessage(error)) });
  }

  protected startEditing(): void {
    const mine = this.myReview();
    this.reviewRating = mine?.rating ?? 5;
    this.reviewComment = mine?.comment ?? '';
    this.reviewError.set(null);
    this.editingReview.set(true);
  }

  protected saveReview(): void {
    const p = this.product();
    if (!p) return;
    this.savingReview.set(true);
    this.reviewError.set(null);
    this.catalog.saveReview(p.id, this.reviewRating, this.reviewComment).subscribe({
      next: () => {
        this.savingReview.set(false);
        this.editingReview.set(false);
        this.toast.success('Thanks for your review!');
        this.refreshAfterReviewChange(p.id);
      },
      error: (error) => {
        this.savingReview.set(false);
        this.reviewError.set(errorMessage(error));
      },
    });
  }

  protected deleteMyReview(): void {
    const p = this.product();
    if (!p || !confirm('Delete your review?')) return;
    this.catalog.deleteMyReview(p.id).subscribe({
      next: () => this.refreshAfterReviewChange(p.id),
      error: (error) => this.toast.error(errorMessage(error)),
    });
  }

  protected deleteReview(review: Review): void {
    if (!confirm(`Delete the review by ${review.displayName}?`)) return;
    this.admin.deleteReview(review.productId, review.id).subscribe({
      next: () => this.refreshAfterReviewChange(review.productId),
      error: (error) => this.toast.error(errorMessage(error)),
    });
  }

  private refreshAfterReviewChange(productId: number): void {
    this.catalog.getProduct(productId).subscribe((product) => this.product.set(product));
    this.loadReviews(productId, true);
  }
}
