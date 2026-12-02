import { Component, inject, OnInit, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { forkJoin } from 'rxjs';
import { AdminService } from '../../core/admin.service';
import { CatalogService } from '../../core/catalog.service';
import { errorMessage } from '../../core/errors';
import { NamedItem } from '../../core/models';
import { ToastService } from '../../core/toast.service';

type Kind = 'brands' | 'categories';

@Component({
  selector: 'app-admin-catalog',
  imports: [FormsModule],
  template: `
    <div class="two-column even">
      @for (kind of kinds; track kind) {
        <section class="card">
          <h2>{{ kind === 'brands' ? 'Brands' : 'Categories' }}</h2>
          <form class="toolbar-group" (ngSubmit)="add(kind)">
            <input [name]="kind + '-new'" [(ngModel)]="newName[kind]" placeholder="New name" [attr.aria-label]="'New ' + kind" maxlength="100" />
            <button type="submit" class="btn btn-primary btn-sm" [disabled]="!newName[kind].trim()">Add</button>
          </form>
          <ul class="name-list">
            @for (item of items()[kind]; track item.id) {
              <li>
                @if (editing() === kind + item.id) {
                  <input [(ngModel)]="editName" [ngModelOptions]="{ standalone: true }" [attr.aria-label]="'Rename ' + item.name" />
                  <button type="button" class="btn btn-primary btn-sm" (click)="rename(kind, item)">Save</button>
                  <button type="button" class="btn btn-ghost btn-sm" (click)="editing.set(null)">Cancel</button>
                } @else {
                  <span>{{ item.name }}</span>
                  <button type="button" class="link-button" (click)="startRename(kind, item)">Rename</button>
                  <button type="button" class="link-button danger" (click)="remove(kind, item)">Delete</button>
                }
              </li>
            }
          </ul>
        </section>
      }
    </div>
  `,
})
export class AdminCatalog implements OnInit {
  private readonly admin = inject(AdminService);
  private readonly catalog = inject(CatalogService);
  private readonly toast = inject(ToastService);

  protected readonly kinds: Kind[] = ['brands', 'categories'];
  protected readonly items = signal<Record<Kind, NamedItem[]>>({ brands: [], categories: [] });
  protected readonly newName: Record<Kind, string> = { brands: '', categories: '' };
  protected readonly editing = signal<string | null>(null);
  protected editName = '';

  ngOnInit(): void {
    this.reload();
  }

  private reload(): void {
    this.catalog.refreshLookups();
    forkJoin({ brands: this.catalog.getBrands(), categories: this.catalog.getCategories() }).subscribe((items) => this.items.set(items));
  }

  add(kind: Kind): void {
    const name = this.newName[kind].trim();
    if (!name) return;
    this.admin.createLookup(kind, name).subscribe({
      next: () => {
        this.newName[kind] = '';
        this.reload();
      },
      error: (error) => this.toast.error(errorMessage(error)),
    });
  }

  startRename(kind: Kind, item: NamedItem): void {
    this.editName = item.name;
    this.editing.set(kind + item.id);
  }

  rename(kind: Kind, item: NamedItem): void {
    this.admin.renameLookup(kind, item.id, this.editName.trim()).subscribe({
      next: () => {
        this.editing.set(null);
        this.reload();
      },
      error: (error) => this.toast.error(errorMessage(error)),
    });
  }

  remove(kind: Kind, item: NamedItem): void {
    if (!confirm(`Delete "${item.name}"?`)) return;
    this.admin.deleteLookup(kind, item.id).subscribe({
      next: () => this.reload(),
      error: (error) => this.toast.error(errorMessage(error)),
    });
  }
}
