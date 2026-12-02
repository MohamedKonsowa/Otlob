import { Component, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed, toObservable, toSignal } from '@angular/core/rxjs-interop';
import { catchError, of, switchMap, tap } from 'rxjs';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Params, Router } from '@angular/router';
import { CatalogService } from '../../core/catalog.service';
import { errorMessage } from '../../core/errors';
import { NamedItem, Pagination, Product, ProductQuery, ProductSort } from '../../core/models';
import { Pager } from '../../shared/pager';
import { ProductCard } from '../../shared/product-card';

const PAGE_SIZE = 12;

// The URL's query string is the source of truth for filters, so results can be bookmarked and shared.
@Component({
  selector: 'app-shop',
  imports: [FormsModule, ProductCard, Pager],
  templateUrl: './shop.html',
})
export class Shop {
  private readonly catalog = inject(CatalogService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);

  protected readonly brands = toSignal(this.catalog.getBrands(), { initialValue: [] as NamedItem[] });
  protected readonly categories = toSignal(this.catalog.getCategories(), { initialValue: [] as NamedItem[] });

  private readonly params = toSignal(this.route.queryParamMap, { requireSync: true });
  protected readonly query = computed<ProductQuery>(() => {
    const p = this.params();
    const num = (key: string) => (p.has(key) && p.get(key) !== '' ? Number(p.get(key)) : undefined);
    return {
      pageIndex: num('pageIndex') ?? 1,
      pageSize: PAGE_SIZE,
      sort: (p.get('sort') as ProductSort | null) ?? 'name',
      brandId: num('brandId'),
      categoryId: num('categoryId'),
      minPrice: num('minPrice'),
      maxPrice: num('maxPrice'),
      inStock: p.get('inStock') === 'true' || undefined,
      search: p.get('search') ?? undefined,
    };
  });

  protected readonly result = signal<Pagination<Product> | null>(null);
  protected readonly loading = signal(true);
  protected readonly error = signal<string | null>(null);

  // Editable copies of the price inputs (applied on submit).
  protected minPrice: number | null = null;
  protected maxPrice: number | null = null;

  protected readonly sortOptions: { value: ProductSort; label: string }[] = [
    { value: 'name', label: 'Name' },
    { value: 'priceAsc', label: 'Price: low to high' },
    { value: 'priceDesc', label: 'Price: high to low' },
    { value: 'rating', label: 'Top rated' },
    { value: 'bestSelling', label: 'Best selling' },
    { value: 'newest', label: 'Newest' },
  ];

  protected readonly activeCategory = computed(() => this.categories().find((c) => c.id === this.query().categoryId)?.name);

  constructor() {
    // switchMap drops a slower, older response if the filters change again.
    toObservable(this.query)
      .pipe(
        tap((query) => {
          this.minPrice = query.minPrice ?? null;
          this.maxPrice = query.maxPrice ?? null;
          this.loading.set(true);
          this.error.set(null);
        }),
        switchMap((query) =>
          this.catalog.getProducts(query).pipe(
            catchError((error) => {
              this.error.set(errorMessage(error));
              return of(null);
            }),
          ),
        ),
        takeUntilDestroyed(),
      )
      .subscribe((result) => {
        if (result) this.result.set(result);
        this.loading.set(false);
      });
  }

  protected update(changes: Params, resetPage = true): void {
    void this.router.navigate([], {
      relativeTo: this.route,
      queryParams: { ...changes, ...(resetPage ? { pageIndex: null } : {}) },
      queryParamsHandling: 'merge',
    });
  }

  protected applyPrice(): void {
    this.update({ minPrice: this.minPrice ?? null, maxPrice: this.maxPrice ?? null });
  }

  protected clearFilters(): void {
    void this.router.navigate([], { relativeTo: this.route, queryParams: {} });
  }

  protected hasFilters(): boolean {
    const q = this.query();
    return !!(q.brandId || q.categoryId || q.minPrice !== undefined || q.maxPrice !== undefined || q.inStock || q.search);
  }
}
