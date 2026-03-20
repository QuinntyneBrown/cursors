import { DataPoint } from './datapoint.model';

export interface PagedResult {
  items: DataPoint[];
  page: number;
  pageSize: number;
  totalCount: number;
  totalPages: number;
}
