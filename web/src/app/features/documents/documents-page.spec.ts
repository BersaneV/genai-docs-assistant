import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { problemDetailsInterceptor } from '../../core/http/problem-details.interceptor';
import { DocumentsPage } from './documents-page';

const DOCS = [
  {
    id: 'd1',
    title: 'Site Reliability Basics',
    chunkCount: 4,
    createdAt: '2026-12-02T01:03:36.365184+00:00',
  },
  {
    id: 'd2',
    title: 'Secure Coding',
    chunkCount: 3,
    createdAt: '2026-12-02T01:03:37.000000+00:00',
  },
];

describe('DocumentsPage', () => {
  let fixture: ComponentFixture<DocumentsPage>;
  let http: HttpTestingController;
  const el = () => fixture.nativeElement as HTMLElement;
  const text = () => el().textContent ?? '';
  const button = (label: string) =>
    [...el().querySelectorAll('button')].find(
      (b) => b.textContent?.trim() === label,
    ) as HTMLButtonElement;
  const flushList = (docs: object) => http.expectOne('/api/documents').flush(docs);

  async function settle() {
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
  }

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withInterceptors([problemDetailsInterceptor])),
        provideHttpClientTesting(),
      ],
    });
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(DocumentsPage);
    fixture.detectChanges();
  });

  afterEach(() => http.verify());

  it('shows a loading state while the list is pending', () => {
    expect(el().querySelector('[role="status"].loading')?.textContent).toContain(
      'Loading documents',
    );
    flushList([]);
  });

  it('shows the empty state', async () => {
    flushList([]);
    await settle();
    expect(text()).toContain('No documents yet');
    expect(el().querySelector('table')).toBeNull();
  });

  it('lists documents with title, chunks and date', async () => {
    flushList(DOCS);
    await settle();
    const rows = el().querySelectorAll('tbody tr');
    expect(rows.length).toBe(2);
    expect(rows[0].textContent).toContain('Site Reliability Basics');
    expect(rows[0].textContent).toContain('4');
    expect(rows[0].querySelector('time')?.getAttribute('datetime')).toBe(DOCS[0].createdAt);
  });

  it('shows a readable error and retries', async () => {
    http
      .expectOne('/api/documents')
      .flush({ title: 'Too many requests', status: 429 }, { status: 429, statusText: 'x' });
    await settle();
    expect(el().querySelector('[role="alert"]')?.textContent).toContain('Too many requests');
    button('Retry').click();
    flushList(DOCS);
    await settle();
    expect(el().querySelectorAll('tbody tr').length).toBe(2);
  });

  it('does not call the API when the form is invalid and shows messages', async () => {
    flushList([]);
    await settle();
    button('Ingest document').click();
    await settle();
    expect(text()).toContain('Enter a title.');
    expect(text()).toContain('Enter the document content.');
    expect(el().querySelector('#doc-title')?.getAttribute('aria-invalid')).toBe('true');
  });

  it('ingests a document with a trimmed title, then reloads the list', async () => {
    flushList([]);
    await settle();
    fixture.componentInstance['title'].set('  New doc  ');
    fixture.componentInstance['content'].set('Some text');
    button('Ingest document').click();
    const post = http.expectOne((r) => r.method === 'POST');
    expect(post.request.body).toEqual({ title: 'New doc', content: 'Some text' });
    post.flush(
      { id: 'd3', title: 'New doc', chunkCount: 1 },
      { status: 201, statusText: 'Created' },
    );
    flushList([
      { id: 'd3', title: 'New doc', chunkCount: 1, createdAt: '2026-12-02T01:00:00+00:00' },
    ]);
    await settle();
    expect(el().querySelector('[role="status"].notice')?.textContent).toContain(
      'ingested in 1 chunks',
    );
    expect(el().querySelectorAll('tbody tr').length).toBe(1);
    expect((el().querySelector('#doc-title') as HTMLInputElement).value).toBe('');
  });

  it('shows the API validation error when ingestion fails', async () => {
    flushList([]);
    await settle();
    fixture.componentInstance['title'].set('T');
    fixture.componentInstance['content'].set('C');
    button('Ingest document').click();
    http
      .expectOne((r) => r.method === 'POST')
      .flush(
        {
          status: 400,
          title: 'Invalid request',
          errors: { content: ['The document has no indexable text.'] },
        },
        { status: 400, statusText: 'Bad Request' },
      );
    await settle();
    expect(el().querySelector('[role="alert"]')?.textContent).toContain(
      'The document has no indexable text.',
    );
  });

  it('asks for confirmation before deleting and only then calls DELETE', async () => {
    flushList(DOCS);
    await settle();
    button('Delete').click();
    await settle();
    expect(text()).toContain('Delete this document?');
    http.expectNone((r) => r.method === 'DELETE');
    button('Cancel').click();
    await settle();
    expect(text()).not.toContain('Delete this document?');

    button('Delete').click();
    await settle();
    button('Confirm delete').click();
    http.expectOne('/api/documents/d1').flush(null, { status: 204, statusText: 'No Content' });
    await settle();
    expect(el().querySelectorAll('tbody tr').length).toBe(1);
    expect(el().querySelector('.notice')?.textContent).toContain('deleted');
  });

  it('keeps the row and shows the error when the delete fails', async () => {
    flushList(DOCS);
    await settle();
    button('Delete').click();
    await settle();
    button('Confirm delete').click();
    http
      .expectOne('/api/documents/d1')
      .flush({ title: 'Document not found', status: 404 }, { status: 404, statusText: 'x' });
    await settle();
    expect(el().querySelectorAll('tbody tr').length).toBe(2);
    expect(el().querySelector('[role="alert"]')?.textContent).toContain('Document not found');
  });
});
