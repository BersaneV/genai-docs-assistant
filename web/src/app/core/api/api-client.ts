import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { API_BASE_URL } from '../config/api-base-url';
import {
  AskRequest,
  AskResponse,
  CreateDocumentRequest,
  CreatedDocument,
  DocumentSummary,
  EvaluationReport,
  Health,
} from './api.models';

/** Typed client for the endpoints in docs/API.md. Errors arrive as ApiError (see the interceptor). */
@Injectable({ providedIn: 'root' })
export class ApiClient {
  private readonly http = inject(HttpClient);
  private readonly base = inject(API_BASE_URL);

  health(): Observable<Health> {
    return this.http.get<Health>(`${this.base}/health`);
  }

  listDocuments(): Observable<DocumentSummary[]> {
    return this.http.get<DocumentSummary[]>(`${this.base}/api/documents`);
  }

  createDocument(request: CreateDocumentRequest): Observable<CreatedDocument> {
    return this.http.post<CreatedDocument>(`${this.base}/api/documents`, request);
  }

  deleteDocument(id: string): Observable<void> {
    return this.http.delete<void>(`${this.base}/api/documents/${encodeURIComponent(id)}`);
  }

  ask(request: AskRequest): Observable<AskResponse> {
    return this.http.post<AskResponse>(`${this.base}/api/ask`, request);
  }

  runEvaluation(): Observable<EvaluationReport> {
    return this.http.post<EvaluationReport>(`${this.base}/api/evaluations/run`, null);
  }
}
