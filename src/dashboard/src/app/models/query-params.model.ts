export interface CursorQueryParams {
  uniqueIdentifiers: string[];
  startUst: string;
  endUst: string;
  pageSize?: number;
  cursor?: string;
}

export interface PagedQueryParams {
  uniqueIdentifiers: string[];
  startUst: string;
  endUst: string;
  page?: number;
  pageSize?: number;
}
