import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { AskResponse } from '../../core/api/api.models';
import { problemDetailsInterceptor } from '../../core/http/problem-details.interceptor';
import { AskPage } from './ask-page';

const RESPONSE: AskResponse = {
  answer: 'The error budget is what the SLO allows. [1] Ship while it lasts. [2]',
  provider: 'local',
  citations: [
    {
      documentId: 'd1',
      title: 'Site Reliability Basics',
      chunkIndex: 1,
      snippet: 'The error budget is...',
      score: 0.309,
    },
    {
      documentId: 'd2',
      title: 'CI/CD',
      chunkIndex: 0,
      snippet: 'Ship small changes.',
      score: 0.12,
    },
  ],
};

describe('AskPage', () => {
  let fixture: ComponentFixture<AskPage>;
  let http: HttpTestingController;
  const el = () => fixture.nativeElement as HTMLElement;
  const text = () => el().textContent ?? '';
  const submit = () => (el().querySelector('button[type="submit"]') as HTMLButtonElement).click();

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
    fixture = TestBed.createComponent(AskPage);
    await settle();
  });

  afterEach(() => http.verify());

  it('starts empty', () => {
    expect(text()).toContain('No answer yet');
    expect(text()).toContain('No questions yet');
  });

  it('validates the question and topK before calling the API', async () => {
    fixture.componentInstance['topK'].set(11);
    submit();
    await settle();
    expect(text()).toContain('Enter a question.');
    expect(text()).toContain('Enter a whole number from 1 to 10.');
    http.expectNone('/api/ask');
  });

  it('sends the trimmed question and topK, then shows answer, provider and citations', async () => {
    fixture.componentInstance['question'].set('  What is an error budget?  ');
    fixture.componentInstance['topK'].set(2);
    submit();
    await settle();
    expect(el().querySelector('.loading')?.textContent).toContain('Searching');
    expect(el().querySelector('[aria-live="polite"]')?.textContent).toContain('Searching');

    const req = http.expectOne('/api/ask');
    expect(req.request.body).toEqual({ question: 'What is an error budget?', topK: 2 });
    req.flush(RESPONSE);
    await settle();

    expect(text()).toContain('Provider: local');
    expect(el().querySelectorAll('.answer .marker').length).toBe(2);
    expect(el().querySelectorAll('.citations li').length).toBe(2);
    expect(text()).toContain('score 0.309');
    expect(el().querySelector('[aria-live="polite"]')?.textContent).toContain(
      'Answer ready with 2 citations',
    );
    expect(text()).toContain('What is an error budget?');
  });

  it('opens a citation and focuses it from the marker in the answer', async () => {
    fixture.componentInstance['question'].set('q');
    submit();
    http.expectOne('/api/ask').flush(RESPONSE);
    await settle();
    const head = el().querySelector('#citation-2') as HTMLButtonElement;
    expect(head.getAttribute('aria-expanded')).toBe('false');
    expect((el().querySelector('#snippet-2') as HTMLElement).hidden).toBe(true);

    (el().querySelectorAll('.answer .marker')[1] as HTMLButtonElement).click();
    await settle();
    expect(head.getAttribute('aria-expanded')).toBe('true');
    expect((el().querySelector('#snippet-2') as HTMLElement).hidden).toBe(false);
    expect(document.activeElement).toBe(head);
  });

  it('keeps a session history and reopens an earlier answer', async () => {
    for (const [q, answer] of [
      ['first', 'One. [1]'],
      ['second', 'Two.'],
    ] as const) {
      fixture.componentInstance['question'].set(q);
      submit();
      http.expectOne('/api/ask').flush({ ...RESPONSE, answer });
      await settle();
    }
    const items = [...el().querySelectorAll('.history button')] as HTMLButtonElement[];
    expect(items.map((b) => b.textContent?.trim())).toEqual(['second', 'first']);
    expect(text()).toContain('Two.');
    items[1].click();
    await settle();
    expect(el().querySelector('.answer')?.textContent).toContain('One.');
  });

  it('shows the no-citations message when nothing was relevant', async () => {
    fixture.componentInstance['question'].set('unrelated');
    submit();
    http
      .expectOne('/api/ask')
      .flush({
        answer: 'I could not find relevant information.',
        provider: 'local',
        citations: [],
      });
    await settle();
    expect(text()).toContain('No passage was relevant enough to cite.');
  });

  it('shows the readable error and allows asking again', async () => {
    fixture.componentInstance['question'].set('q');
    submit();
    http
      .expectOne('/api/ask')
      .flush(
        {
          title: 'The AI provider is unavailable',
          detail: 'The AI provider is unavailable.',
          status: 503,
        },
        { status: 503, statusText: 'x' },
      );
    await settle();
    expect(el().querySelector('[role="alert"]')?.textContent).toContain(
      'The AI provider is unavailable.',
    );
    expect((el().querySelector('button[type="submit"]') as HTMLButtonElement).disabled).toBe(false);
  });
});
