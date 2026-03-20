import { TestBed } from '@angular/core/testing';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideHttpClient } from '@angular/common/http';
import { DataPointService } from './datapoint.service';
import { CursorResult } from '../models/cursor-result.model';
import { PagedResult } from '../models/paged-result.model';

describe('DataPointService', () => {
  let service: DataPointService;
  let httpMock: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        DataPointService,
      ],
    });
    service = TestBed.inject(DataPointService);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    httpMock.verify();
  });

  it('should be created', () => {
    expect(service).toBeTruthy();
  });

  describe('queryCursor', () => {
    it('should call the cursor endpoint with correct parameters', () => {
      const mockResponse: CursorResult = {
        items: [
          {
            id: 'SENSOR_001::2025-01-01T00:00:00.000Z',
            uniqueIdentifier: 'SENSOR_001',
            value: 42.5,
            ust: '2025-01-01T00:00:00.000Z',
            ingestedAt: '2025-01-01T00:00:01.000Z',
          },
        ],
        nextCursor: 'abc123',
        hasMore: true,
      };

      service
        .queryCursor({
          uniqueIdentifiers: ['SENSOR_001', 'SENSOR_002'],
          startUst: '2025-01-01T00:00:00.000Z',
          endUst: '2025-01-01T00:05:00.000Z',
          pageSize: 100,
        })
        .subscribe((result) => {
          expect(result.items.length).toBe(1);
          expect(result.hasMore).toBe(true);
          expect(result.nextCursor).toBe('abc123');
        });

      const req = httpMock.expectOne(
        (r) =>
          r.url === '/api/datapoints/cursor' &&
          r.params.get('uniqueIdentifiers') === 'SENSOR_001,SENSOR_002' &&
          r.params.get('startUst') === '2025-01-01T00:00:00.000Z' &&
          r.params.get('endUst') === '2025-01-01T00:05:00.000Z' &&
          r.params.get('pageSize') === '100'
      );
      expect(req.request.method).toBe('GET');
      req.flush(mockResponse);
    });

    it('should include cursor parameter when provided', () => {
      service
        .queryCursor({
          uniqueIdentifiers: ['SENSOR_001'],
          startUst: '2025-01-01T00:00:00.000Z',
          endUst: '2025-01-01T00:05:00.000Z',
          cursor: 'nextPageToken',
        })
        .subscribe();

      const req = httpMock.expectOne(
        (r) =>
          r.url === '/api/datapoints/cursor' &&
          r.params.get('cursor') === 'nextPageToken'
      );
      expect(req.request.method).toBe('GET');
      req.flush({ items: [], nextCursor: null, hasMore: false });
    });
  });

  describe('queryPaged', () => {
    it('should call the paged endpoint with correct parameters', () => {
      const mockResponse: PagedResult = {
        items: [
          {
            id: 'SENSOR_001::2025-01-01T00:00:00.000Z',
            uniqueIdentifier: 'SENSOR_001',
            value: 42.5,
            ust: '2025-01-01T00:00:00.000Z',
            ingestedAt: '2025-01-01T00:00:01.000Z',
          },
        ],
        page: 1,
        pageSize: 100,
        totalCount: 500,
        totalPages: 5,
      };

      service
        .queryPaged({
          uniqueIdentifiers: ['SENSOR_001'],
          startUst: '2025-01-01T00:00:00.000Z',
          endUst: '2025-01-01T00:05:00.000Z',
          page: 1,
          pageSize: 100,
        })
        .subscribe((result) => {
          expect(result.items.length).toBe(1);
          expect(result.totalCount).toBe(500);
          expect(result.totalPages).toBe(5);
        });

      const req = httpMock.expectOne(
        (r) =>
          r.url === '/api/datapoints/paged' &&
          r.params.get('uniqueIdentifiers') === 'SENSOR_001' &&
          r.params.get('page') === '1' &&
          r.params.get('pageSize') === '100'
      );
      expect(req.request.method).toBe('GET');
      req.flush(mockResponse);
    });
  });
});
