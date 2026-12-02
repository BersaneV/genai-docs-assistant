import { Component, inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { catchError, of } from 'rxjs';
import { ApiClient } from './core/api/api-client';

@Component({
  selector: 'app-root',
  imports: [RouterOutlet, RouterLink, RouterLinkActive],
  template: `
    <a class="skip-link" href="#main" (click)="$event.preventDefault(); main.focus()"
      >Skip to content</a
    >
    <header class="shell-header">
      <div class="shell-inner">
        <p class="brand">GenAI Docs Assistant</p>
        <nav aria-label="Main">
          <a routerLink="/documents" routerLinkActive="active" ariaCurrentWhenActive="page"
            >Documents</a
          >
          <a routerLink="/ask" routerLinkActive="active" ariaCurrentWhenActive="page">Ask</a>
          <a routerLink="/evaluation" routerLinkActive="active" ariaCurrentWhenActive="page"
            >Evaluation</a
          >
        </nav>
        <p class="api-status">
          @if (health(); as h) {
            API online &middot; provider: {{ h.provider }}
          } @else if (health() === null) {
            API unreachable
          }
        </p>
      </div>
    </header>
    <main #main id="main" tabindex="-1"><router-outlet /></main>
  `,
})
export class App {
  // undefined while loading, null when the API cannot be reached
  protected readonly health = toSignal(
    inject(ApiClient)
      .health()
      .pipe(catchError(() => of(null))),
  );
}
