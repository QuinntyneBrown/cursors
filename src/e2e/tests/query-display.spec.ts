/**
 * E2E Test — Query and Display Data Points
 *
 * Requirement trace: L2-5.3
 * Traces to: L1-5 (End-to-End Playwright Tests)
 *
 * Acceptance Criteria:
 *   - Test seeds at least 100 data points via API before running
 *   - Test verifies table shows expected number of rows
 *   - Test verifies UST values fall within the queried range
 */
import { test, expect } from '@playwright/test';
import { DashboardPage } from '../page-objects/dashboard.page';
import { ApiHelper } from '../helpers/api-helper';

const SEED_COUNT = 100;
const IDENTIFIERS = ['SENSOR_ALPHA', 'SENSOR_BRAVO'];
const START_UST = '2026-01-15T00:00:00.000Z';
const END_UST = '2026-01-15T00:09:59.999Z';

let apiHelper: ApiHelper;
let dashboard: DashboardPage;

test.describe('L2-5.3: Query and Display Data Points', () => {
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

  test('should display seeded data points in the results table after querying', async () => {
    // Fill the query form with the known seeded range
    await dashboard.fillStartDateTime(START_UST);
    await dashboard.fillEndDateTime(END_UST);
    await dashboard.selectIdentifiers(IDENTIFIERS);
    await dashboard.submitQuery();

    // Wait for the results to render
    await dashboard.waitForResults();

    // Verify the table contains rows
    const rowCount = await dashboard.getTableRows();
    expect(rowCount).toBeGreaterThan(0);
    expect(rowCount).toBeLessThanOrEqual(SEED_COUNT);
  });

  test('should show data points only within the queried time range', async () => {
    await dashboard.fillStartDateTime(START_UST);
    await dashboard.fillEndDateTime(END_UST);
    await dashboard.selectIdentifiers(IDENTIFIERS);
    await dashboard.submitQuery();

    await dashboard.waitForResults();

    const tableData = await dashboard.getTableData();
    expect(tableData.length).toBeGreaterThan(0);

    const queryStart = new Date(START_UST).getTime();
    const queryEnd = new Date(END_UST).getTime();

    for (const row of tableData) {
      const rowUst = new Date(row.ust).getTime();
      expect(rowUst).toBeGreaterThanOrEqual(queryStart);
      expect(rowUst).toBeLessThanOrEqual(queryEnd);
    }
  });

  test('should show only the selected identifiers in results', async () => {
    const singleIdentifier = [IDENTIFIERS[0]];

    await dashboard.fillStartDateTime(START_UST);
    await dashboard.fillEndDateTime(END_UST);
    await dashboard.selectIdentifiers(singleIdentifier);
    await dashboard.submitQuery();

    await dashboard.waitForResults();

    const tableData = await dashboard.getTableData();
    expect(tableData.length).toBeGreaterThan(0);

    for (const row of tableData) {
      expect(row.identifier).toBe(singleIdentifier[0]);
    }
  });

  test('should display identifier, value, and UST columns for each row', async () => {
    await dashboard.fillStartDateTime(START_UST);
    await dashboard.fillEndDateTime(END_UST);
    await dashboard.selectIdentifiers(IDENTIFIERS);
    await dashboard.submitQuery();

    await dashboard.waitForResults();

    const tableData = await dashboard.getTableData();
    expect(tableData.length).toBeGreaterThan(0);

    for (const row of tableData) {
      // Identifier must be non-empty and one of the queried IDs
      expect(row.identifier).toBeTruthy();
      expect(IDENTIFIERS).toContain(row.identifier);

      // Value must be a parseable number
      const numericValue = parseFloat(row.value);
      expect(Number.isNaN(numericValue)).toBe(false);

      // UST must be a valid ISO date
      const ustDate = new Date(row.ust);
      expect(ustDate.getTime()).not.toBeNaN();
    }
  });
});
