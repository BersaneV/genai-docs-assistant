import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { EvaluationReport } from '../../core/api/api.models';
import { problemDetailsInterceptor } from '../../core/http/problem-details.interceptor';
import { EvaluationPage } from './evaluation-page';

const positive = (question: string, doc: string, hit: boolean, retrieved: string[]) => ({
  question,
  expectedDocument: doc,
  expectRefusal: false,
  retrievedDocuments: retrieved,
  hit,
  rank: hit ? 1 : null,
  refused: false,
  cited: true,
  answer: 'a',
});

const REPORT: EvaluationReport = {
  total: 4,
  k: 4,
  positiveTotal: 3,
  negativeTotal: 1,
  hitAtK: 2,
  hitRate: 2 / 3,
  hitAt1: 2,
  hitRateAt1: 2 / 3,
  mrr: 0.67,
  citedRate: 1,
  correctRefusals: 0,
  refusalRate: 0,
  cases: [
    positive('Q-b', 'Doc B', true, ['Doc B']),
    positive('Q-a', 'Doc A', false, ['Doc X', 'Doc Y']),
    positive('Q-c', 'Doc C', true, ['Doc C']),
    {
      question: 'Q-off',
      expectedDocument: null,
      expectRefusal: true,
      retrievedDocuments: ['Doc Z'],
      hit: false,
      rank: null,
      refused: false,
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
    expect(metrics).toContain('2 of 3 answerable questions');
    expect(metrics).toContain('0 of 1 off-topic questions');
    expect(el().textContent).toContain('2 of 4 cases failed');
    const miss = el().querySelector('tr.miss') as HTMLElement;
    expect(miss.textContent).toContain('Q-a');
    expect(miss.textContent).toContain('Miss');
    expect(miss.textContent).toContain('Doc X');
  });

  it('marks an off-topic question that was answered, and one that was refused', async () => {
    run();
    http.expectOne('/api/evaluations/run').flush({
      ...REPORT,
      cases: [{ ...REPORT.cases[3], refused: true }, REPORT.cases[3]],
    });
    await settle();
    const rows = [...el().querySelectorAll('tbody tr')];
    expect(rows[0].textContent).toContain('None (should refuse)');
    expect(rows[0].textContent).toContain('Refused');
    expect(rows[0].classList.contains('miss')).toBe(false);
    expect(rows[1].textContent).toContain('Answered');
    expect(rows[1].classList.contains('miss')).toBe(true);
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
    expect(questions()).toEqual(['Q-a', 'Q-b', 'Q-c', 'Q-off']);
    expect(sortButton('Question').closest('th')?.getAttribute('aria-sort')).toBe('ascending');
    sortButton('Question').click();
    await settle();
    expect(questions()).toEqual(['Q-off', 'Q-c', 'Q-b', 'Q-a']);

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
