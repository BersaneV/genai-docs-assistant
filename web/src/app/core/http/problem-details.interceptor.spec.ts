import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { ApiError } from './api-error';
import { problemDetailsInterceptor } from './problem-details.interceptor';

describe('problemDetailsInterceptor', () => {
  let client: HttpClient;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withInterceptors([problemDetailsInterceptor])),
        provideHttpClientTesting(),
      ],
    });
    client = TestBed.inject(HttpClient);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  function failWith(
    body: object | string,
    init: { status: number; headers?: Record<string, string> },
  ): ApiError {
    let caught: unknown;
    client.get('/x').subscribe({ error: (e: unknown) => (caught = e) });
    http.expectOne('/x').flush(body, { statusText: 'err', ...init });
    expect(caught).toBeInstanceOf(ApiError);
    return caught as ApiError;
  }

  it('joins field errors of a validation problem', () => {
    const error = failWith(
      {
        title: 'One or more validation errors occurred.',
        status: 400,
        errors: { topK: ['topK must be between 1 and 10.'], question: ['question is required.'] },
      },
      { status: 400 },
    );
    expect(error.status).toBe(400);
    expect(error.message).toBe('topK must be between 1 and 10. question is required.');
  });

  it('prefers detail over title', () => {
    const error = failWith(
      {
        title: 'The AI provider is unavailable',
        detail: 'The AI provider could not be reached.',
        status: 503,
      },
      { status: 503 },
    );
    expect(error.message).toBe('The AI provider could not be reached.');
  });

  it('uses the title when there is no detail', () => {
    expect(failWith({ title: 'Document not found', status: 404 }, { status: 404 }).message).toBe(
      'Document not found',
    );
  });

  it('adds the Retry-After hint to a 429', () => {
    const error = failWith(
      { title: 'Too many requests', status: 429 },
      { status: 429, headers: { 'Retry-After': '30' } },
    );
    expect(error.message).toBe('Too many requests. Try again in 30 seconds.');
  });

  it('falls back to a generic message for non-JSON bodies', () => {
    expect(failWith('<html>bad gateway</html>', { status: 502 }).message).toBe(
      'The API returned an unexpected error (502).',
    );
  });

  it('reports an unreachable API on network errors', () => {
    let caught: unknown;
    client.get('/x').subscribe({ error: (e: unknown) => (caught = e) });
    http.expectOne('/x').error(new ProgressEvent('error'));
    expect((caught as ApiError).status).toBe(0);
    expect((caught as ApiError).message).toContain('Cannot reach the API');
  });
});
