/**
 * API Helper for E2E test data seeding and teardown.
 *
 * Requirement trace: supports L2-5.3, L2-5.4, L2-5.5
 * Traces to: L1-5 (End-to-End Playwright Tests)
 *
 * Communicates with the .NET API seed endpoint to create and
 * remove synthetic data points before / after each test run.
 */
import { type APIRequestContext, request } from '@playwright/test';

const API_BASE_URL = 'http://localhost:5000';

export interface SeedOptions {
  /** Total number of data points to generate. */
  count: number;
  /** Array of unique identifier strings to distribute across. */
  identifiers: string[];
  /** Start of the UST range (ISO 8601 string). */
  startUst: string;
  /** End of the UST range (ISO 8601 string). */
  endUst: string;
}

export interface SeedResponse {
  seededCount: number;
  identifiers: string[];
  startUst: string;
  endUst: string;
}

export class ApiHelper {
  private context: APIRequestContext | null = null;

  /** Lazily create a reusable API request context. */
  private async getContext(): Promise<APIRequestContext> {
    if (!this.context) {
      this.context = await request.newContext({
        baseURL: API_BASE_URL,
        extraHTTPHeaders: {
          'Content-Type': 'application/json',
          Accept: 'application/json',
        },
      });
    }
    return this.context;
  }

  /**
   * Seed data points via POST /api/seed.
   *
   * The API is expected to generate `count` data points evenly
   * distributed across the given `identifiers` within the
   * `[startUst, endUst]` time window.
   *
   * @returns The parsed seed response from the API.
   * @throws If the API returns a non-2xx status.
   */
  async seedDataPoints(
    count: number,
    identifiers: string[],
    startUst: string,
    endUst: string,
  ): Promise<SeedResponse> {
    const ctx = await this.getContext();

    const response = await ctx.post('/api/seed', {
      data: {
        count,
        identifiers,
        startUst,
        endUst,
      },
    });

    if (!response.ok()) {
      const body = await response.text();
      throw new Error(
        `Seed API returned ${response.status()}: ${body}`,
      );
    }

    return response.json() as Promise<SeedResponse>;
  }

  /**
   * Clear all seeded data via DELETE /api/seed.
   *
   * Intended for afterEach / afterAll teardown to leave the
   * database in a clean state between test runs.
   *
   * @throws If the API returns a non-2xx status.
   */
  async clearData(): Promise<void> {
    const ctx = await this.getContext();

    const response = await ctx.delete('/api/seed');

    if (!response.ok()) {
      const body = await response.text();
      throw new Error(
        `Seed cleanup API returned ${response.status()}: ${body}`,
      );
    }
  }

  /**
   * Dispose the underlying API request context.
   * Call this in afterAll to free resources.
   */
  async dispose(): Promise<void> {
    if (this.context) {
      await this.context.dispose();
      this.context = null;
    }
  }
}
