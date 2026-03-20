import { Injectable } from '@angular/core';
import { HttpClient, HttpParams } from '@angular/common/http';
import { Observable } from 'rxjs';
import { CursorResult } from '../models/cursor-result.model';
import { PagedResult } from '../models/paged-result.model';
import { CursorQueryParams, PagedQueryParams } from '../models/query-params.model';
import { environment } from '../../environments/environment';

@Injectable({
  providedIn: 'root'
})
export class DataPointService {
  private readonly baseUrl = `${environment.apiBaseUrl}/datapoints`;

  constructor(private readonly http: HttpClient) {}

  queryCursor(params: CursorQueryParams): Observable<CursorResult> {
    let httpParams = new HttpParams()
      .set('uniqueIdentifiers', params.uniqueIdentifiers.join(','))
      .set('startUst', params.startUst)
      .set('endUst', params.endUst);

    if (params.pageSize) {
      httpParams = httpParams.set('pageSize', params.pageSize.toString());
    }
    if (params.cursor) {
      httpParams = httpParams.set('cursor', params.cursor);
    }

    return this.http.get<CursorResult>(`${this.baseUrl}/cursor`, { params: httpParams });
  }

  queryPaged(params: PagedQueryParams): Observable<PagedResult> {
    let httpParams = new HttpParams()
      .set('uniqueIdentifiers', params.uniqueIdentifiers.join(','))
      .set('startUst', params.startUst)
      .set('endUst', params.endUst);

    if (params.page) {
      httpParams = httpParams.set('page', params.page.toString());
    }
    if (params.pageSize) {
      httpParams = httpParams.set('pageSize', params.pageSize.toString());
    }

    return this.http.get<PagedResult>(`${this.baseUrl}/paged`, { params: httpParams });
  }
}
