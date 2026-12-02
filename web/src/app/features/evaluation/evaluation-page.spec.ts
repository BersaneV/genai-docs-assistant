import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { EvaluationReport } from '../../core/api/api.models';
import { problemDetailsInterceptor } from '../../core/http/problem-details.interceptor';
import { EvaluationPage } from './evaluation-page';

const REPORT: EvaluationReport = {
  total: 3,
  k: 4,
  hitAtK: 2,
  hitRate: 2 / 3,
  citedRate: 1,
  cases: [
    {
      question: 'Q-b',
      expectedDocument: 'Doc B',
      retrievedDocuments: ['Doc B'],
      hit: true,
      cited: true,
      answer: 'a',
    },
    {
      question: 'Q-a',
      expectedDocument: 'Doc A',
      retrievedDocuments: ['Doc X', 'Doc Y'],
      hit: false,
      cited: true,
      answer: 'a',
    },
    {
      question: 'Q-c',
      expectedDocument: 'Doc C',
      retrievedDocuments: ['Doc C'],
      hit: true,
      cited: true,
      answer: 'a',
    },
  ],
};

describe('EvaluationPage', () => {
  let fixture: ComponentFixture<EvaluationPage>;
  let http: HttpTestingController;
  const el = () => fixture.nativeElement as HTMLElement;
  const run = () => (el().querySelector('button.primary') as HTMLButtonElement).click();
  const questions = () =>
    [...el().querySelectorAll('tbody tr th')].map((t) => t.textContent?.trim());

  async function settle() {
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
  }

  beforeEach(async () => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withInterceptors([problemDetailsInterceptor])),
        provideHttpClientTesting(),
      ],
    });
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(EvaluationPage);
    await settle();
  });

  afterEach(() => http.verify());

  it('shows the loading state and disables the button while running', async () => {
    run();
    await settle();
    expect(el().querySelector('.loading')?.textContent).toContain('Running the evaluation');
    expect((el().querySelector('button.primary') as HTMLButtonElement).disabled).toBe(true);
    http.expectOne('/api/evaluations/run').flush(REPORT);
  });

  it('shows metrics and flags the misses with text, not only colour', async () => {
    run();
    http.expectOne('/api/evaluations/run').flush(REPORT);
    await settle();
    const metrics = el().querySelector('.metrics')?.textContent ?? '';
    expect(metrics).toContain('66.7%');
    expect(metrics).toContain('100%');
    expect(metrics).toContain('2 of 3 cases');
    expect(el().textContent).toContain('1 of 3 cases missed the expected document.');
    const miss = el().querySelector('tr.miss') as HTMLElement;
    expect(miss.textContent).toContain('Q-a');
    expect(miss.textContent).toContain('Miss');
    expect(miss.textContent).toContain('Doc X');
  });

  it('sorts by column and puts misses first when sorting by result', async () => {
    run();
    http.expectOne('/api/evaluations/run').flush(REPORT);
    await settle();
    const sortButton = (label: string) =>
      [...el().querySelectorAll('button.sort')].find(
        (b) => b.textContent?.trim() === label,
      ) as HTMLButtonElement;

    sortButton('Question').click();
    await settle();
    expect(questions()).toEqual(['Q-a', 'Q-b', 'Q-c']);
    expect(sortButton('Question').closest('th')?.getAttribute('aria-sort')).toBe('ascending');
    sortButton('Question').click();
    await settle();
    expect(questions()).toEqual(['Q-c', 'Q-b', 'Q-a']);

    sortButton('Result').click();
    await settle();
    expect(questions()[0]).toBe('Q-a');
  });

  it('shows the empty state when the dataset has no cases', async () => {
    run();
    http
      .expectOne('/api/evaluations/run')
      .flush({ ...REPORT, total: 0, hitAtK: 0, hitRate: 0, cases: [] });
    await settle();
    expect(el().textContent).toContain('No cases');
    expect(el().querySelector('table')).toBeNull();
  });

  it('shows a readable error when the run fails', async () => {
    run();
    http
      .expectOne('/api/evaluations/run')
      .flush(
        { title: 'Too many requests', status: 429 },
        { status: 429, statusText: 'x', headers: { 'Retry-After': '10' } },
      );
    await settle();
    expect(el().querySelector('[role="alert"]')?.textContent).toContain(
      'Too many requests. Try again in 10 seconds.',
    );
  });
});
