import { Component, input, output, computed, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { MatTableModule } from '@angular/material/table';
import { MatPaginatorModule, PageEvent } from '@angular/material/paginator';
import { MatButtonModule } from '@angular/material/button';
import { MatButtonToggleModule } from '@angular/material/button-toggle';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatIconModule } from '@angular/material/icon';
import { FormsModule } from '@angular/forms';
import { DataPoint } from '../../models/datapoint.model';

export type PaginationMode = 'cursor' | 'offset';

@Component({
  selector: 'app-results-table',
  standalone: true,
  imports: [
    CommonModule,
    FormsModule,
    MatTableModule,
    MatPaginatorModule,
    MatButtonModule,
    MatButtonToggleModule,
    MatProgressBarModule,
    MatIconModule,
  ],
  templateUrl: './results-table.component.html',
  styleUrl: './results-table.component.scss',
})
export class ResultsTableComponent {
  readonly dataPoints = input<DataPoint[]>([]);
  readonly loading = input(false);
  readonly hasMore = input(false);
  readonly totalCount = input(0);
  readonly currentPage = input(1);
  readonly pageSize = input(100);
  readonly paginationMode = signal<PaginationMode>('cursor');

  readonly loadMore = output<void>();
  readonly pageChange = output<PageEvent>();
  readonly modeChange = output<PaginationMode>();

  readonly displayedColumns = ['uniqueIdentifier', 'value', 'ust'];

  readonly dataSource = computed(() => this.dataPoints());

  onModeToggle(mode: PaginationMode): void {
    this.paginationMode.set(mode);
    this.modeChange.emit(mode);
  }

  onLoadMore(): void {
    this.loadMore.emit();
  }

  onPageEvent(event: PageEvent): void {
    this.pageChange.emit(event);
  }

  formatUst(ust: string): string {
    try {
      const d = new Date(ust);
      return d.toISOString().replace('T', ' ').replace('Z', '') + ' UTC';
    } catch {
      return ust;
    }
  }
}
