import { DecimalPipe } from '@angular/common';
import { Component, Injector, computed, inject, signal, afterNextRender } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ApiClient } from '../../core/api/api-client';
import { LIMITS } from '../../core/api/api.models';
import { errorMessage } from '../../core/http/api-error';
import { Alert } from '../../shared/alert/alert';
import { EmptyState } from '../../shared/empty-state/empty-state';
import { Loading } from '../../shared/loading/loading';
import { splitAnswer } from './answer-segments';
import { AskHistory } from './ask-history';

@Component({
  selector: 'app-ask-page',
  imports: [FormsModule, DecimalPipe, Alert, EmptyState, Loading],
  templateUrl: './ask-page.html',
})
export class AskPage {
  private readonly api = inject(ApiClient);
  private readonly injector = inject(Injector);
  protected readonly history = inject(AskHistory);
  protected readonly limits = LIMITS;

  protected readonly question = signal('');
  protected readonly topK = signal<number | null>(LIMITS.topKDefault);
  protected readonly submitted = signal(false);
  protected readonly loading = signal(false);
  protected readonly error = signal<string | null>(null);
  /** Citation numbers (1-based) whose snippet is open. */
  protected readonly open = signal<ReadonlySet<number>>(new Set());
  protected readonly announcement = signal('');

  protected readonly questionError = computed(() =>
    this.question().trim() === '' ? 'Enter a question.' : null,
  );
  protected readonly topKError = computed(() => {
    const k = this.topK();
    return Number.isInteger(k) && k! >= LIMITS.topKMin && k! <= LIMITS.topKMax
      ? null
      : `Enter a whole number from ${LIMITS.topKMin} to ${LIMITS.topKMax}.`;
  });
  protected readonly segments = computed(() => {
    const current = this.history.selected();
    return current ? splitAnswer(current.response.answer, current.response.citations.length) : [];
  });

  protected submit(): void {
    this.submitted.set(true);
    if (this.questionError() || this.topKError() || this.loading()) return;
    const question = this.question().trim();
    const topK = this.topK()!;
    this.loading.set(true);
    this.error.set(null);
    this.announcement.set('Searching the documents...');
    this.api.ask({ question, topK }).subscribe({
      next: (response) => {
        this.history.add(question, topK, response);
        this.open.set(new Set());
        this.announcement.set(
          `Answer ready with ${response.citations.length} citations. Provider: ${response.provider}.`,
        );
        this.loading.set(false);
      },
      error: (e: unknown) => {
        this.error.set(errorMessage(e));
        this.announcement.set('');
        this.loading.set(false);
      },
    });
  }

  protected select(id: number): void {
    this.history.select(id);
    this.open.set(new Set());
  }

  protected toggle(n: number): void {
    this.open.update((s) => {
      const next = new Set(s);
      if (!next.delete(n)) next.add(n);
      return next;
    });
  }

  /** Opens citation n and moves focus to it, so the answer marker is a real shortcut. */
  protected goTo(n: number): void {
    this.open.update((s) => new Set(s).add(n));
    afterNextRender(() => document.getElementById(`citation-${n}`)?.focus(), {
      injector: this.injector,
    });
  }
}
