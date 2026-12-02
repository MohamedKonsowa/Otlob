import { Component, computed, input, output } from '@angular/core';

@Component({
  selector: 'app-pager',
  template: `
    @if (pageCount() > 1) {
      <nav class="pager" aria-label="Pages">
        <button type="button" class="btn btn-ghost" [disabled]="pageIndex() <= 1" (click)="pageChange.emit(pageIndex() - 1)">Previous</button>
        <span class="muted">Page {{ pageIndex() }} of {{ pageCount() }}</span>
        <button type="button" class="btn btn-ghost" [disabled]="pageIndex() >= pageCount()" (click)="pageChange.emit(pageIndex() + 1)">Next</button>
      </nav>
    }
  `,
})
export class Pager {
  readonly pageIndex = input.required<number>();
  readonly pageSize = input.required<number>();
  readonly count = input.required<number>();
  readonly pageChange = output<number>();

  protected readonly pageCount = computed(() => Math.max(1, Math.ceil(this.count() / this.pageSize())));
}
