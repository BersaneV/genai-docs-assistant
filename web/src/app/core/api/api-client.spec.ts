import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { API_BASE_URL } from '../config/api-base-url';
import { ApiClient } from './api-client';

describe('ApiClient', () => {
  let api: ApiClient;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: API_BASE_URL, useValue: 'http://api.test' },
      ],
    });
    api = TestBed.inject(ApiClient);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('lists documents from the configured base URL', () => {
    const docs = [{ id: 'a', title: 'T', chunkCount: 2, createdAt: '2026-12-02T01:03:36+00:00' }];
    let result: unknown;
    api.listDocuments().subscribe((r) => (result = r));
    const req = http.expectOne('http://api.test/api/documents');
    expect(req.request.method).toBe('GET');
    req.flush(docs);
    expect(result).toEqual(docs);
  });

  it('creates a document with title and content', () => {
    api.createDocument({ title: 'T', content: 'C' }).subscribe();
    const req = http.expectOne('http://api.test/api/documents');
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual({ title: 'T', content: 'C' });
    req.flush({ id: 'a', title: 'T', chunkCount: 1 }, { status: 201, statusText: 'Created' });
  });

  it('deletes by encoded id', () => {
    api.deleteDocument('a/b').subscribe();
    const req = http.expectOne('http://api.test/api/documents/a%2Fb');
    expect(req.request.method).toBe('DELETE');
    req.flush(null, { status: 204, statusText: 'No Content' });
  });

  it('asks with question and topK', () => {
    api.ask({ question: 'Why?', topK: 3 }).subscribe();
    const req = http.expectOne('http://api.test/api/ask');
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual({ question: 'Why?', topK: 3 });
    req.flush({ answer: 'x', provider: 'local', citations: [] });
  });

  it('runs the evaluation without a body', () => {
    api.runEvaluation().subscribe();
    const req = http.expectOne('http://api.test/api/evaluations/run');
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toBeNull();
    req.flush({ total: 0, k: 4, hitAtK: 0, hitRate: 0, citedRate: 0, cases: [] });
  });

  it('reads health', () => {
    let provider: string | undefined;
    api.health().subscribe((h) => (provider = h.provider));
    http.expectOne('http://api.test/health').flush({ status: 'ok', provider: 'ollama' });
    expect(provider).toBe('ollama');
  });
});
