import { Comparison } from './comparison';
import { DecimalPipe, PercentPipe } from '@angular/common';
import { Component, computed, inject, signal } from '@angular/core';
import { ApiClient } from '../../core/api/api-client';
import { EvaluationCaseResult, EvaluationReport } from '../../core/api/api.models';
import { errorMessage } from '../../core/http/api-error';
import { Alert } from '../../shared/alert/alert';
import { EmptyState } from '../../shared/empty-state/empty-state';
import { Loading } from '../../shared/loading/loading';

type SortKey = 'question' | 'expectedDocument' | 'hit';
interface Sort {
  key: SortKey;
  direction: 'ascending' | 'descending';
}

@Component({
  selector: 'app-evaluation-page',
  imports: [Comparison, DecimalPipe, PercentPipe, Alert, EmptyState, Loading],
  templateUrl: './evaluation-page.html',
})
export class EvaluationPage {
  private readonly api = inject(ApiClient);

  protected readonly report = signal<EvaluationReport | null>(null);
  protected readonly loading = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly sort = signal<Sort | null>(null);

  protected readonly columns: { key: SortKey; label: string }[] = [
    { key: 'question', label: 'Question' },
    { key: 'expectedDocument', label: 'Expected document' },
  ];

  /** A positive case passes when its document is retrieved; a negative one when the system refuses. */
  protected passed(c: EvaluationCaseResult): boolean {
    return c.expectRefusal ? c.refused : c.hit;
  }

  protected readonly misses = computed(
    () => this.report()?.cases.filter((c) => !this.passed(c)).length ?? 0,
  );

  protected readonly rows = computed(() => {
    const cases = this.report()?.cases ?? [];
    const sort = this.sort();
    if (!sort) return cases;
    const sign = sort.direction === 'ascending' ? 1 : -1;
    // Ascending on "hit" lists the misses first, which is what a reviewer wants to see.
    const value = (c: (typeof cases)[number]) =>
      sort.key === 'hit' ? Number(this.passed(c)) : (c[sort.key] ?? '');
    return [...cases].sort((a, b) => {
      const x = value(a);
      const y = value(b);
      return sign * (typeof x === 'number' ? x - (y as number) : x.localeCompare(y as string));
    });
  });

  protected run(): void {
    this.loading.set(true);
    this.error.set(null);
    this.api.runEvaluation().subscribe({
      next: (report) => {
        this.report.set(report);
        this.sort.set(null);
        this.loading.set(false);
      },
      error: (e: unknown) => {
        this.error.set(errorMessage(e));
        this.loading.set(false);
      },
    });
  }

  protected toggleSort(key: SortKey): void {
    this.sort.update((s) => ({
      key,
      direction: s?.key === key && s.direction === 'ascending' ? 'descending' : 'ascending',
    }));
  }

  protected ariaSort(key: SortKey): 'ascending' | 'descending' | 'none' {
    const s = this.sort();
    return s?.key === key ? s.direction : 'none';
  }
}
