/**
 * E2E Test — Cursor Pagination
 *
 * Requirement trace: L2-5.4
 * Traces to: L1-5 (End-to-End Playwright Tests)
 *
 * Acceptance Criteria:
 *   - Test queries a range with more results than one page
 *   - Test clicks "Load More" and verifies row count increases
 *   - Test verifies all loaded rows maintain sort order
 */
import { test, expect } from '@playwright/test';
import { DashboardPage, type TableRow } from '../page-objects/dashboard.page';
import { ApiHelper } from '../helpers/api-helper';

const SEED_COUNT = 300;
const IDENTIFIERS = ['CURSOR_SENSOR_01', 'CURSOR_SENSOR_02', 'CURSOR_SENSOR_03'];
const START_UST = '2026-02-01T00:00:00.000Z';
const END_UST = '2026-02-01T00:09:59.999Z';

let apiHelper: ApiHelper;
let dashboard: DashboardPage;

test.describe('L2-5.4: Cursor Pagination (Load More)', () => {
  test.beforeAll(async () => {
    apiHelper = new ApiHelper();
    await apiHelper.seedDataPoints(SEED_COUNT, IDENTIFIERS, START_UST, END_UST);
  });

  test.afterAll(async () => {
    await apiHelper.clearData();
    await apiHelper.dispose();
  });

  test.beforeEach(async ({ page }) => {
    dashboard = new DashboardPage(page);
    await dashboard.navigateTo();
  });

  test('should load initial page and increase rows on Load More', async () => {
    // Switch to cursor-based pagination mode
    await dashboard.selectCursorMode();

    // Submit query for the seeded range
    await dashboard.fillStartDateTime(START_UST);
    await dashboard.fillEndDateTime(END_UST);
    await dashboard.selectIdentifiers(IDENTIFIERS);
    await dashboard.submitQuery();

    await dashboard.waitForResults();

    // Record initial row count (first page, expected ~50-100 based on pageSize)
    const initialRowCount = await dashboard.getTableRows();
    expect(initialRowCount).toBeGreaterThan(0);

    // Click Load More — first additional page
    await dashboard.clickLoadMore();
    await dashboard.page.waitForTimeout(1_000);

    const afterFirstLoadMore = await dashboard.getTableRows();
    expect(afterFirstLoadMore).toBeGreaterThan(initialRowCount);

    // Click Load More — second additional page
    await dashboard.clickLoadMore();
    await dashboard.page.waitForTimeout(1_000);

    const afterSecondLoadMore = await dashboard.getTableRows();
    expect(afterSecondLoadMore).toBeGreaterThan(afterFirstLoadMore);
  });

  test('should maintain ascending UST sort order across all loaded pages', async () => {
    await dashboard.selectCursorMode();

    await dashboard.fillStartDateTime(START_UST);
    await dashboard.fillEndDateTime(END_UST);
    await dashboard.selectIdentifiers(IDENTIFIERS);
    await dashboard.submitQuery();

    await dashboard.waitForResults();

    // Load two additional pages to have a meaningful data set
    await dashboard.clickLoadMore();
    await dashboard.page.waitForTimeout(1_000);
    await dashboard.clickLoadMore();
    await dashboard.page.waitForTimeout(1_000);

    const tableData = await dashboard.getTableData();
    expect(tableData.length).toBeGreaterThan(0);

    // Verify UST values are in non-descending order
    for (let i = 1; i < tableData.length; i++) {
      const prevUst = new Date(tableData[i - 1].ust).getTime();
      const currUst = new Date(tableData[i].ust).getTime();
      expect(currUst).toBeGreaterThanOrEqual(prevUst);
    }
  });

  test('should show all loaded rows within the queried time range', async () => {
    await dashboard.selectCursorMode();

    await dashboard.fillStartDateTime(START_UST);
    await dashboard.fillEndDateTime(END_UST);
    await dashboard.selectIdentifiers(IDENTIFIERS);
    await dashboard.submitQuery();

    await dashboard.waitForResults();

    // Load one additional page
    await dashboard.clickLoadMore();
    await dashboard.page.waitForTimeout(1_000);

    const tableData = await dashboard.getTableData();

    const queryStart = new Date(START_UST).getTime();
    const queryEnd = new Date(END_UST).getTime();

    for (const row of tableData) {
      const rowUst = new Date(row.ust).getTime();
      expect(rowUst).toBeGreaterThanOrEqual(queryStart);
      expect(rowUst).toBeLessThanOrEqual(queryEnd);
    }
  });

  test('should only contain the queried identifiers after multiple loads', async () => {
    await dashboard.selectCursorMode();

    await dashboard.fillStartDateTime(START_UST);
    await dashboard.fillEndDateTime(END_UST);
    await dashboard.selectIdentifiers(IDENTIFIERS);
    await dashboard.submitQuery();

    await dashboard.waitForResults();

    await dashboard.clickLoadMore();
    await dashboard.page.waitForTimeout(1_000);

    const tableData = await dashboard.getTableData();

    for (const row of tableData) {
      expect(IDENTIFIERS).toContain(row.identifier);
    }
  });
});
