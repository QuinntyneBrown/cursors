/**
 * Page Object Model for the TelemetryPlatform Dashboard.
 *
 * Requirement trace: L2-5.2 — Page Object Model — Dashboard Page
 * Traces to: L1-5 (End-to-End Playwright Tests)
 *
 * Encapsulates selectors and interactions for the query form,
 * results table, and pagination controls. All test specs use this
 * page object — no raw selectors appear in test files.
 */
import { type Locator, type Page, expect } from '@playwright/test';

export interface TableRow {
  identifier: string;
  value: string;
  ust: string;
}

export interface PaginationInfo {
  page: number;
  totalPages: number;
  totalCount: number;
}

export class DashboardPage {
  readonly page: Page;

  /* ── Query form locators ── */
  private readonly startDateTimeInput: Locator;
  private readonly endDateTimeInput: Locator;
  private readonly identifierSelect: Locator;
  private readonly submitButton: Locator;

  /* ── Results table locators ── */
  private readonly tableRows: Locator;
  private readonly table: Locator;

  /* ── Pagination locators ── */
  private readonly loadMoreButton: Locator;
  private readonly cursorModeRadio: Locator;
  private readonly offsetModeRadio: Locator;
  private readonly paginator: Locator;

  constructor(page: Page) {
    this.page = page;

    // Query form
    this.startDateTimeInput = page.locator('[data-testid="start-datetime"]');
    this.endDateTimeInput = page.locator('[data-testid="end-datetime"]');
    this.identifierSelect = page.locator('[data-testid="identifier-select"]');
    this.submitButton = page.locator('[data-testid="submit-query"]');

    // Results table
    this.table = page.locator('[data-testid="results-table"]');
    this.tableRows = page.locator('[data-testid="results-table"] tbody tr, mat-table mat-row, [data-testid="results-table"] mat-row');

    // Pagination
    this.loadMoreButton = page.locator('[data-testid="load-more"]');
    this.cursorModeRadio = page.locator('[data-testid="cursor-mode"]');
    this.offsetModeRadio = page.locator('[data-testid="offset-mode"]');
    this.paginator = page.locator('mat-paginator, [data-testid="paginator"]');
  }

  /* ── Navigation ── */

  /** Navigate to the dashboard root. */
  async navigateTo(): Promise<void> {
    await this.page.goto('/');
    await this.page.waitForLoadState('networkidle');
  }

  /* ── Query form interactions ── */

  /** Fill the start datetime input with an ISO-formatted string. */
  async fillStartDateTime(dateStr: string): Promise<void> {
    await this.startDateTimeInput.click();
    await this.startDateTimeInput.fill(dateStr);
  }

  /** Fill the end datetime input with an ISO-formatted string. */
  async fillEndDateTime(dateStr: string): Promise<void> {
    await this.endDateTimeInput.click();
    await this.endDateTimeInput.fill(dateStr);
  }

  /**
   * Select one or more identifiers from the multi-select dropdown.
   *
   * Opens the mat-select panel, then clicks each option whose text
   * matches an entry in `ids`. Closes the panel by pressing Escape.
   */
  async selectIdentifiers(ids: string[]): Promise<void> {
    await this.identifierSelect.click();

    const panel = this.page.locator('.mat-mdc-select-panel, mat-option, .cdk-overlay-pane');
    await panel.first().waitFor({ state: 'visible', timeout: 5_000 });

    for (const id of ids) {
      const option = this.page.locator(`mat-option`).filter({ hasText: id });
      await option.click();
    }

    // Close the dropdown overlay
    await this.page.keyboard.press('Escape');
  }

  /** Click the Submit / Query button. */
  async submitQuery(): Promise<void> {
    await this.submitButton.click();
  }

  /**
   * Convenience: fill the entire query form and submit in one call.
   */
  async fillQueryForm(
    startDateTime: string,
    endDateTime: string,
    identifiers: string[],
  ): Promise<void> {
    await this.fillStartDateTime(startDateTime);
    await this.fillEndDateTime(endDateTime);
    await this.selectIdentifiers(identifiers);
    await this.submitQuery();
  }

  /* ── Results table interactions ── */

  /** Return the number of visible rows in the results table. */
  async getTableRows(): Promise<number> {
    await this.tableRows.first().waitFor({ state: 'visible', timeout: 15_000 }).catch(() => {
      // Table may legitimately be empty — return 0 in that case.
    });
    return this.tableRows.count();
  }

  /**
   * Return structured data from every visible row.
   *
   * Reads cell text from each row; assumes column order:
   * Identifier | Value | UST.
   */
  async getTableData(): Promise<TableRow[]> {
    const rows: TableRow[] = [];
    const rowCount = await this.getTableRows();

    for (let i = 0; i < rowCount; i++) {
      const row = this.tableRows.nth(i);
      const cells = row.locator('td, mat-cell');
      const cellTexts: string[] = [];

      const cellCount = await cells.count();
      for (let c = 0; c < cellCount; c++) {
        const text = await cells.nth(c).innerText();
        cellTexts.push(text.trim());
      }

      if (cellTexts.length >= 3) {
        rows.push({
          identifier: cellTexts[0],
          value: cellTexts[1],
          ust: cellTexts[2],
        });
      }
    }

    return rows;
  }

  /** Wait until the results table contains at least one row. */
  async waitForResults(): Promise<void> {
    await this.tableRows.first().waitFor({ state: 'visible', timeout: 30_000 });
  }

  /* ── Pagination mode switching ── */

  /** Switch to cursor-based (Load More) pagination mode. */
  async selectCursorMode(): Promise<void> {
    await this.cursorModeRadio.click();
  }

  /** Switch to offset-based (mat-paginator) pagination mode. */
  async selectOffsetMode(): Promise<void> {
    await this.offsetModeRadio.click();
  }

  /* ── Cursor pagination ── */

  /** Click the "Load More" button (cursor mode). */
  async clickLoadMore(): Promise<void> {
    await this.loadMoreButton.waitFor({ state: 'visible', timeout: 10_000 });
    await this.loadMoreButton.click();
  }

  /* ── Offset pagination ── */

  /**
   * Navigate to a specific 1-based page number using the mat-paginator.
   *
   * Angular Material's paginator exposes "next page" and "previous page"
   * buttons. This method calculates the direction and number of clicks
   * needed to reach the target page.
   */
  async navigateToPage(targetPage: number): Promise<void> {
    const info = await this.getPaginationInfo();
    const currentPage = info.page;

    if (targetPage === currentPage) {
      return;
    }

    const nextButton = this.paginator.locator('button.mat-mdc-paginator-navigation-next, [aria-label="Next page"]');
    const prevButton = this.paginator.locator('button.mat-mdc-paginator-navigation-previous, [aria-label="Previous page"]');

    if (targetPage > currentPage) {
      for (let i = currentPage; i < targetPage; i++) {
        await nextButton.click();
        await this.page.waitForTimeout(300);
      }
    } else {
      for (let i = currentPage; i > targetPage; i--) {
        await prevButton.click();
        await this.page.waitForTimeout(300);
      }
    }
  }

  /**
   * Extract pagination metadata from the paginator or a data-attribute
   * container that surfaces page / totalPages / totalCount.
   */
  async getPaginationInfo(): Promise<PaginationInfo> {
    // Attempt to read from data-testid attributes first (app-level).
    const paginationContainer = this.page.locator('[data-testid="pagination-info"]');
    const containerVisible = await paginationContainer.isVisible().catch(() => false);

    if (containerVisible) {
      const pageText = await paginationContainer.getAttribute('data-page') ?? '1';
      const totalPagesText = await paginationContainer.getAttribute('data-total-pages') ?? '1';
      const totalCountText = await paginationContainer.getAttribute('data-total-count') ?? '0';

      return {
        page: parseInt(pageText, 10),
        totalPages: parseInt(totalPagesText, 10),
        totalCount: parseInt(totalCountText, 10),
      };
    }

    // Fallback: parse the mat-paginator range label, e.g. "1 – 50 of 250"
    const rangeLabel = this.paginator.locator('.mat-mdc-paginator-range-label');
    const labelText = await rangeLabel.innerText();

    // Pattern: "1 – 50 of 250" or "51 – 100 of 250"
    const match = labelText.match(/(\d+)\s*[–-]\s*(\d+)\s+of\s+(\d+)/);

    if (match) {
      const rangeStart = parseInt(match[1], 10);
      const rangeEnd = parseInt(match[2], 10);
      const totalCount = parseInt(match[3], 10);
      const pageSize = rangeEnd - rangeStart + 1;
      const page = Math.ceil(rangeStart / pageSize);
      const totalPages = Math.ceil(totalCount / pageSize);

      return { page, totalPages, totalCount };
    }

    // Last resort defaults
    return { page: 1, totalPages: 1, totalCount: 0 };
  }
}
