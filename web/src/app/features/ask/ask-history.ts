import { Injectable, computed, signal } from '@angular/core';
import { AskResponse } from '../../core/api/api.models';

export interface AskEntry {
  id: number;
  question: string;
  topK: number;
  response: AskResponse;
}

/** Questions asked in this browser session; kept in a root service so it survives route changes. */
@Injectable({ providedIn: 'root' })
export class AskHistory {
  private nextId = 1;
  /** Newest first. */
  readonly entries = signal<AskEntry[]>([]);
  private readonly selectedId = signal<number | null>(null);
  readonly selected = computed(
    () => this.entries().find((e) => e.id === this.selectedId()) ?? this.entries()[0] ?? null,
  );

  add(question: string, topK: number, response: AskResponse): void {
    const entry = { id: this.nextId++, question, topK, response };
    this.entries.update((list) => [entry, ...list]);
    this.selectedId.set(entry.id);
  }

  select(id: number): void {
    this.selectedId.set(id);
  }
}
