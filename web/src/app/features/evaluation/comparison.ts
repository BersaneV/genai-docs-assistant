import { Component, computed, signal } from '@angular/core';
import { recorded } from './recorded';

@Component({
  selector: 'app-comparison',
  template: ` <details class="card">
    <summary>Compare recorded retrieval experiments</summary>
    <p>
      Snapshot from ten sample documents. These are not live results from your index. Thresholds
      were tuned on 36 cases. The remaining 54 answerable and 10 unrelated questions are scored
      here.
    </p>
    <label
      >Embedding model
      <select #provider [value]="model()" (change)="model.set(provider.value)">
        @for (name of names; track name) {
          <option [value]="name">{{ name }}</option>
        }
      </select></label
    >
    <div class="comparison" aria-live="polite">
      @for (r of selected(); track r.mode) {
        <section>
          <h3>{{ r.mode }}</h3>
          <p>Hit@4 · {{ r.hit }}/54</p>
          <progress
            [value]="r.hit"
            max="54"
            [attr.aria-label]="r.mode + ' retrieval hits'"
          ></progress>
          <p>
            Hit@1 · {{ r.first }}/54<br />MRR · {{ r.mrr }}<br />Correct abstentions ·
            {{ r.refused }}/10<br />Threshold · {{ r.threshold }}<br />Retrieval p95 ·
            {{ r.p95 }} ms
          </p>
        </section>
      }
    </div>
    <p>
      Hybrid combines cosine and lexical overlap. HybridReranked prioritizes distinct documents.
      Times include query embedding and SQLite search shared across modes. The experiment does not
      score generated prose.
    </p>
  </details>`,
  styles: [
    `
      summary {
        cursor: pointer;
        font-weight: 600;
      }
      select {
        font: inherit;
        max-width: 100%;
        padding: 0.4rem;
      }
      .comparison {
        display: grid;
        grid-template-columns: repeat(auto-fit, minmax(min(100%, 12rem), 1fr));
        gap: 1rem;
      }
      progress {
        width: 100%;
        accent-color: var(--primary);
      }
      h3 {
        overflow-wrap: anywhere;
      }
    `,
  ],
})
export class Comparison {
  protected readonly names = [...new Set(recorded.map((row) => row.model))];
  protected readonly model = signal(this.names[0]);
  protected readonly selected = computed(() =>
    recorded.filter((row) => row.model === this.model()),
  );
}
