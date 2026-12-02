import { Component, computed, inject, input, OnInit, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { AdminService } from '../../core/admin.service';
import { CatalogService } from '../../core/catalog.service';
import { errorMessage } from '../../core/errors';
import { NamedItem, Product } from '../../core/models';
import { ToastService } from '../../core/toast.service';

const PLACEHOLDER = 'images/products/placeholder.svg';

// Create (/admin/products/new) or edit (/admin/products/:id) a product and manage its pictures.
@Component({
  selector: 'app-admin-product-edit',
  imports: [ReactiveFormsModule, FormsModule, RouterLink],
  template: `
    <p><a routerLink="/admin/products">← All products</a></p>
    <h2>{{ isNew() ? 'New product' : 'Edit product' }}</h2>

    <div class="two-column">
      <form class="card form-grid" [formGroup]="form" (ngSubmit)="save()">
        <label class="field span-2"><span>Name</span><input formControlName="name" /></label>
        <label class="field span-2"><span>Description</span><textarea formControlName="description" rows="4"></textarea></label>
        <label class="field"><span>Price (EGP)</span><input type="number" min="0.01" step="0.01" formControlName="price" /></label>
        <label class="field"><span>Stock</span><input type="number" min="0" step="1" formControlName="stockQuantity" /></label>
        <label class="field">
          <span>Brand</span>
          <select formControlName="brandId">
            @for (brand of brands(); track brand.id) { <option [ngValue]="brand.id">{{ brand.name }}</option> }
          </select>
        </label>
        <label class="field">
          <span>Category</span>
          <select formControlName="categoryId">
            @for (category of categories(); track category.id) { <option [ngValue]="category.id">{{ category.name }}</option> }
          </select>
        </label>
        <label class="field span-2">
          <span>Main image URL</span>
          <input formControlName="imageUrl" />
          <small class="muted">Uploading a picture below fills this in for you.</small>
        </label>
        @if (error()) { <p class="alert alert-error span-2">{{ error() }}</p> }
        <div class="form-actions span-2">
          <button type="submit" class="btn btn-primary" [disabled]="saving()">{{ saving() ? 'Saving…' : isNew() ? 'Create product' : 'Save changes' }}</button>
          @if (product(); as p) { <a [routerLink]="['/products', p.id]" class="btn btn-ghost">View in shop</a> }
        </div>
      </form>

      <aside class="card">
        <h2>Pictures</h2>
        @if (product(); as p) {
          <img class="preview" [src]="p.imageUrl" [alt]="p.name" />
          <div class="image-grid">
            @for (image of p.images; track image.id) {
              <figure class="image-tile" [class.main]="image.isMain">
                <img [src]="image.url" [alt]="p.name + ' picture'" />
                <figcaption>
                  @if (image.isMain) { <span class="badge badge-success">Main</span> }
                  @else { <button type="button" class="link-button" (click)="setMain(image.id)">Make main</button> }
                  <button type="button" class="link-button danger" (click)="deleteImage(image.id)">Delete</button>
                </figcaption>
              </figure>
            }
          </div>
          <label class="field">
            <span>Upload a picture (JPEG, PNG, GIF or WebP, up to 5 MB)</span>
            <input type="file" accept="image/jpeg,image/png,image/gif,image/webp" (change)="upload($event)" [disabled]="uploading()" />
          </label>
          <label class="checkbox"><input type="checkbox" [(ngModel)]="uploadAsMain" [ngModelOptions]="{ standalone: true }" /> Make it the main picture</label>
          @if (uploading()) { <p class="muted">Uploading…</p> }
        } @else {
          <p class="muted">Save the product first, then add pictures.</p>
        }
      </aside>
    </div>
  `,
})
export class AdminProductEdit implements OnInit {
  readonly id = input.required<string>();

  private readonly admin = inject(AdminService);
  private readonly catalog = inject(CatalogService);
  private readonly toast = inject(ToastService);
  private readonly router = inject(Router);

  protected readonly brands = toSignal(this.catalog.getBrands(), { initialValue: [] as NamedItem[] });
  protected readonly categories = toSignal(this.catalog.getCategories(), { initialValue: [] as NamedItem[] });
  protected readonly product = signal<Product | null>(null);
  protected readonly isNew = computed(() => this.id() === 'new');
  protected readonly saving = signal(false);
  protected readonly uploading = signal(false);
  protected readonly error = signal<string | null>(null);
  protected uploadAsMain = false;

  protected readonly form = inject(FormBuilder).nonNullable.group({
    name: ['', [Validators.required, Validators.maxLength(200)]],
    description: ['', [Validators.required, Validators.maxLength(2000)]],
    price: [0, [Validators.required, Validators.min(0.01)]],
    stockQuantity: [0, [Validators.required, Validators.min(0)]],
    brandId: [0, Validators.min(1)],
    categoryId: [0, Validators.min(1)],
    imageUrl: [PLACEHOLDER, [Validators.required, Validators.maxLength(500)]],
  });

  ngOnInit(): void {
    if (this.isNew()) {
      this.catalog.getBrands().subscribe((b) => b[0] && this.form.patchValue({ brandId: b[0].id }));
      this.catalog.getCategories().subscribe((c) => c[0] && this.form.patchValue({ categoryId: c[0].id }));
      return;
    }
    this.catalog.getProduct(Number(this.id())).subscribe({
      next: (product) => this.setProduct(product),
      error: (error) => this.error.set(errorMessage(error)),
    });
  }

  private setProduct(product: Product): void {
    this.product.set(product);
    // The API returns absolute URLs; this site's own images are stored as relative paths, so edit them that way.
    const ownOrigin = `${location.origin}/`;
    const imageUrl = product.imageUrl.startsWith(ownOrigin) ? product.imageUrl.slice(ownOrigin.length) : product.imageUrl;
    this.form.patchValue({ ...product, imageUrl });
  }

  save(): void {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      this.error.set('Check the highlighted fields.');
      return;
    }
    this.saving.set(true);
    this.error.set(null);
    const value = this.form.getRawValue();
    const request = this.isNew() ? this.admin.createProduct(value) : this.admin.updateProduct(Number(this.id()), value);
    request.subscribe({
      next: (product) => {
        this.saving.set(false);
        this.toast.success(`Saved ${product.name}.`);
        if (this.isNew()) void this.router.navigate(['/admin/products', product.id]);
        else this.setProduct(product);
      },
      error: (error) => {
        this.saving.set(false);
        this.error.set(errorMessage(error));
      },
    });
  }

  upload(event: Event): void {
    const inputElement = event.target as HTMLInputElement;
    const file = inputElement.files?.[0];
    const product = this.product();
    if (!file || !product) return;
    this.uploading.set(true);
    this.admin.uploadImage(product.id, file, this.uploadAsMain).subscribe({
      next: (updated) => {
        this.uploading.set(false);
        inputElement.value = '';
        this.setProduct(updated);
        this.toast.success('Picture uploaded.');
      },
      error: (error) => {
        this.uploading.set(false);
        inputElement.value = '';
        this.toast.error(errorMessage(error));
      },
    });
  }

  setMain(imageId: number): void {
    this.admin.setMainImage(this.product()!.id, imageId).subscribe({
      next: (updated) => this.setProduct(updated),
      error: (error) => this.toast.error(errorMessage(error)),
    });
  }

  deleteImage(imageId: number): void {
    if (!confirm('Delete this picture?')) return;
    this.admin.deleteImage(this.product()!.id, imageId).subscribe({
      next: (updated) => this.setProduct(updated),
      error: (error) => this.toast.error(errorMessage(error)),
    });
  }
}
