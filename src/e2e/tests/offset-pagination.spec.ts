/**
 * E2E Test — Offset Pagination
 *
 * Requirement trace: L2-5.5
 * Traces to: L1-5 (End-to-End Playwright Tests)
 *
 * Acceptance Criteria:
 *   - Test navigates to page 2 and verifies different data is shown
 *   - Test verifies total count and page number display correctly
 */
import { test, expect } from '@playwright/test';
import { DashboardPage, type TableRow } from '../page-objects/dashboard.page';
import { ApiHelper } from '../helpers/api-helper';

const SEED_COUNT = 300;
const IDENTIFIERS = ['OFFSET_SENSOR_01', 'OFFSET_SENSOR_02'];
const START_UST = '2026-03-01T00:00:00.000Z';
const END_UST = '2026-03-01T00:09:59.999Z';

let apiHelper: ApiHelper;
let dashboard: DashboardPage;

test.describe('L2-5.5: Offset Pagination (mat-paginator)', () => {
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

  test('should display correct total count and page information', async () => {
    // Switch to offset pagination mode
    await dashboard.selectOffsetMode();

    await dashboard.fillStartDateTime(START_UST);
    await dashboard.fillEndDateTime(END_UST);
    await dashboard.selectIdentifiers(IDENTIFIERS);
    await dashboard.submitQuery();

    await dashboard.waitForResults();

    const paginationInfo = await dashboard.getPaginationInfo();

    // Verify we are on page 1
    expect(paginationInfo.page).toBe(1);

    // Total count should reflect the seeded data
    expect(paginationInfo.totalCount).toBeGreaterThan(0);
    expect(paginationInfo.totalCount).toBeLessThanOrEqual(SEED_COUNT);

    // Total pages should be greater than 1 given 300 seeded points and default page size
    expect(paginationInfo.totalPages).toBeGreaterThan(1);
  });

  test('should show different data on page 2 than page 1', async () => {
    await dashboard.selectOffsetMode();

    await dashboard.fillStartDateTime(START_UST);
    await dashboard.fillEndDateTime(END_UST);
    await dashboard.selectIdentifiers(IDENTIFIERS);
    await dashboard.submitQuery();

    await dashboard.waitForResults();

    // Capture page 1 data
    const page1Data = await dashboard.getTableData();
    expect(page1Data.length).toBeGreaterThan(0);

    // Navigate to page 2
    await dashboard.navigateToPage(2);
    await dashboard.page.waitForTimeout(1_000);

    // Capture page 2 data
    const page2Data = await dashboard.getTableData();
    expect(page2Data.length).toBeGreaterThan(0);

    // Verify the data sets are different by comparing first row UST values
    const page1FirstUst = page1Data[0].ust;
    const page2FirstUst = page2Data[0].ust;
    expect(page2FirstUst).not.toBe(page1FirstUst);
  });

  test('should update page number after navigating forward', async () => {
    await dashboard.selectOffsetMode();

    await dashboard.fillStartDateTime(START_UST);
    await dashboard.fillEndDateTime(END_UST);
    await dashboard.selectIdentifiers(IDENTIFIERS);
    await dashboard.submitQuery();

    await dashboard.waitForResults();

    // Navigate to page 2
    await dashboard.navigateToPage(2);
    await dashboard.page.waitForTimeout(1_000);

    const paginationInfo = await dashboard.getPaginationInfo();
    expect(paginationInfo.page).toBe(2);
  });

  test('should navigate back to page 1 from page 2', async () => {
    await dashboard.selectOffsetMode();

    await dashboard.fillStartDateTime(START_UST);
    await dashboard.fillEndDateTime(END_UST);
    await dashboard.selectIdentifiers(IDENTIFIERS);
    await dashboard.submitQuery();

    await dashboard.waitForResults();

    // Go to page 2
    await dashboard.navigateToPage(2);
    await dashboard.page.waitForTimeout(1_000);

    // Go back to page 1
    await dashboard.navigateToPage(1);
    await dashboard.page.waitForTimeout(1_000);

    const paginationInfo = await dashboard.getPaginationInfo();
    expect(paginationInfo.page).toBe(1);
  });

  test('should keep data within the queried time range across pages', async () => {
    await dashboard.selectOffsetMode();

    await dashboard.fillStartDateTime(START_UST);
    await dashboard.fillEndDateTime(END_UST);
    await dashboard.selectIdentifiers(IDENTIFIERS);
    await dashboard.submitQuery();

    await dashboard.waitForResults();

    const queryStart = new Date(START_UST).getTime();
    const queryEnd = new Date(END_UST).getTime();

    // Verify page 1
    const page1Data = await dashboard.getTableData();
    for (const row of page1Data) {
      const rowUst = new Date(row.ust).getTime();
      expect(rowUst).toBeGreaterThanOrEqual(queryStart);
      expect(rowUst).toBeLessThanOrEqual(queryEnd);
    }

    // Navigate to page 2 and verify
    await dashboard.navigateToPage(2);
    await dashboard.page.waitForTimeout(1_000);

    const page2Data = await dashboard.getTableData();
    for (const row of page2Data) {
      const rowUst = new Date(row.ust).getTime();
      expect(rowUst).toBeGreaterThanOrEqual(queryStart);
      expect(rowUst).toBeLessThanOrEqual(queryEnd);
    }
  });

  test('should maintain consistent total count across page navigation', async () => {
    await dashboard.selectOffsetMode();

    await dashboard.fillStartDateTime(START_UST);
    await dashboard.fillEndDateTime(END_UST);
    await dashboard.selectIdentifiers(IDENTIFIERS);
    await dashboard.submitQuery();

    await dashboard.waitForResults();

    const page1Info = await dashboard.getPaginationInfo();

    await dashboard.navigateToPage(2);
    await dashboard.page.waitForTimeout(1_000);

    const page2Info = await dashboard.getPaginationInfo();

    // Total count must remain the same when navigating
    expect(page2Info.totalCount).toBe(page1Info.totalCount);
    expect(page2Info.totalPages).toBe(page1Info.totalPages);
  });
});
