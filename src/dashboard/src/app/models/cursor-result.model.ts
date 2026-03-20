import { DataPoint } from './datapoint.model';

export interface CursorResult {
  items: DataPoint[];
  nextCursor: string | null;
  hasMore: boolean;
}
