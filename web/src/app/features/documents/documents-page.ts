import { DatePipe } from '@angular/common';
import { Component, computed, effect, inject, signal, viewChild, ElementRef } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ApiClient } from '../../core/api/api-client';
import { DocumentSummary, LIMITS } from '../../core/api/api.models';
import { errorMessage } from '../../core/http/api-error';
import { Alert } from '../../shared/alert/alert';
import { EmptyState } from '../../shared/empty-state/empty-state';
import { Loading } from '../../shared/loading/loading';

@Component({
  selector: 'app-documents-page',
  imports: [FormsModule, DatePipe, Alert, EmptyState, Loading],
  templateUrl: './documents-page.html',
})
export class DocumentsPage {
  private readonly api = inject(ApiClient);
  protected readonly limits = LIMITS;

  protected readonly documents = signal<DocumentSummary[] | null>(null);
  protected readonly loading = signal(true);
  protected readonly loadError = signal<string | null>(null);

  protected readonly title = signal('');
  protected readonly content = signal('');
  protected readonly submitted = signal(false);
  protected readonly saving = signal(false);
  protected readonly saveError = signal<string | null>(null);

  protected readonly confirmingId = signal<string | null>(null);
  protected readonly deletingId = signal<string | null>(null);
  protected readonly deleteError = signal<string | null>(null);
  protected readonly notice = signal('');

  protected readonly titleError = computed(() =>
    this.title().trim() === '' ? 'Enter a title.' : null,
  );
  protected readonly contentError = computed(() =>
    this.content().trim() === '' ? 'Enter the document content.' : null,
  );

  private readonly cancelButton = viewChild<ElementRef<HTMLButtonElement>>('cancelButton');

  constructor() {
    this.load(true);
    // Keyboard users land on the safe choice when the confirmation appears.
    effect(() => this.cancelButton()?.nativeElement.focus());
  }

  protected load(showSpinner: boolean): void {
    this.loading.set(showSpinner);
    this.loadError.set(null);
    this.api.listDocuments().subscribe({
      next: (docs) => {
        this.documents.set(docs);
        this.loading.set(false);
      },
      error: (e: unknown) => {
        this.loadError.set(errorMessage(e));
        this.loading.set(false);
      },
    });
  }

  protected submit(): void {
    this.submitted.set(true);
    this.notice.set('');
    if (this.titleError() || this.contentError() || this.saving()) return;
    this.saving.set(true);
    this.saveError.set(null);
    this.api.createDocument({ title: this.title().trim(), content: this.content() }).subscribe({
      next: (created) => {
        this.notice.set(`Document "${created.title}" ingested in ${created.chunkCount} chunks.`);
        this.title.set('');
        this.content.set('');
        this.submitted.set(false);
        this.saving.set(false);
        this.load(false);
      },
      error: (e: unknown) => {
        this.saveError.set(errorMessage(e));
        this.saving.set(false);
      },
    });
  }

  protected askToDelete(doc: DocumentSummary): void {
    this.deleteError.set(null);
    this.notice.set('');
    this.confirmingId.set(doc.id);
  }

  protected delete(doc: DocumentSummary): void {
    this.deletingId.set(doc.id);
    this.api.deleteDocument(doc.id).subscribe({
      next: () => {
        this.documents.update((list) => (list ?? []).filter((d) => d.id !== doc.id));
        this.notice.set(`Document "${doc.title}" deleted.`);
        this.confirmingId.set(null);
        this.deletingId.set(null);
      },
      error: (e: unknown) => {
        this.deleteError.set(errorMessage(e));
        this.deletingId.set(null);
      },
    });
  }
}
