import { Component, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { MatToolbarModule } from '@angular/material/toolbar';
import { MatCardModule } from '@angular/material/card';
import { MatSnackBar, MatSnackBarModule } from '@angular/material/snack-bar';
import { MatIconModule } from '@angular/material/icon';
import { PageEvent } from '@angular/material/paginator';
import { QueryFormComponent, QueryFormValue } from '../query-form/query-form.component';
import { ResultsTableComponent, PaginationMode } from '../results-table/results-table.component';
import { TimeChartComponent } from '../time-chart/time-chart.component';
import { DataPointService } from '../../services/datapoint.service';
import { DataPoint } from '../../models/datapoint.model';

@Component({
  selector: 'app-dashboard',
  standalone: true,
  imports: [
    CommonModule,
    MatToolbarModule,
    MatCardModule,
    MatSnackBarModule,
    MatIconModule,
    QueryFormComponent,
    ResultsTableComponent,
    TimeChartComponent,
  ],
  templateUrl: './dashboard.component.html',
  styleUrl: './dashboard.component.scss',
})
export class DashboardComponent {
  readonly dataPoints = signal<DataPoint[]>([]);
  readonly loading = signal(false);
  readonly hasMore = signal(false);
  readonly totalCount = signal(0);
  readonly currentPage = signal(1);
  readonly pageSize = signal(100);

  private currentQuery: QueryFormValue | null = null;
  private nextCursor: string | null = null;
  private paginationMode: PaginationMode = 'cursor';

  constructor(
    private readonly dataPointService: DataPointService,
    private readonly snackBar: MatSnackBar
  ) {}

  onQuerySubmit(query: QueryFormValue): void {
    this.currentQuery = query;
    this.nextCursor = null;
    this.currentPage.set(1);
    this.dataPoints.set([]);

    if (this.paginationMode === 'cursor') {
      this.loadCursorPage(false);
    } else {
      this.loadOffsetPage(1);
    }
  }

  onModeChange(mode: PaginationMode): void {
    this.paginationMode = mode;
    if (this.currentQuery) {
      this.dataPoints.set([]);
      this.nextCursor = null;
      this.currentPage.set(1);

      if (mode === 'cursor') {
        this.loadCursorPage(false);
      } else {
        this.loadOffsetPage(1);
      }
    }
  }

  onLoadMore(): void {
    this.loadCursorPage(true);
  }

  onPageChange(event: PageEvent): void {
    this.pageSize.set(event.pageSize);
    this.loadOffsetPage(event.pageIndex + 1);
  }

  private loadCursorPage(append: boolean): void {
    if (!this.currentQuery) return;

    this.loading.set(true);

    this.dataPointService
      .queryCursor({
        uniqueIdentifiers: this.currentQuery.uniqueIdentifiers,
        startUst: this.currentQuery.startUst,
        endUst: this.currentQuery.endUst,
        pageSize: this.pageSize(),
        cursor: append ? (this.nextCursor ?? undefined) : undefined,
      })
      .subscribe({
        next: (result) => {
          if (append) {
            this.dataPoints.set([...this.dataPoints(), ...result.items]);
          } else {
            this.dataPoints.set(result.items);
          }
          this.nextCursor = result.nextCursor;
          this.hasMore.set(result.hasMore);
          this.loading.set(false);
        },
        error: (err) => {
          this.loading.set(false);
          this.snackBar.open(
            `Query failed: ${err.message || 'Unknown error'}`,
            'Dismiss',
            { duration: 5000 }
          );
        },
      });
  }

  private loadOffsetPage(page: number): void {
    if (!this.currentQuery) return;

    this.loading.set(true);
    this.currentPage.set(page);

    this.dataPointService
      .queryPaged({
        uniqueIdentifiers: this.currentQuery.uniqueIdentifiers,
        startUst: this.currentQuery.startUst,
        endUst: this.currentQuery.endUst,
        page,
        pageSize: this.pageSize(),
      })
      .subscribe({
        next: (result) => {
          this.dataPoints.set(result.items);
          this.totalCount.set(result.totalCount);
          this.currentPage.set(result.page);
          this.loading.set(false);
        },
        error: (err) => {
          this.loading.set(false);
          this.snackBar.open(
            `Query failed: ${err.message || 'Unknown error'}`,
            'Dismiss',
            { duration: 5000 }
          );
        },
      });
  }
}
