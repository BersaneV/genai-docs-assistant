import { Component, input } from '@angular/core';

@Component({
  selector: 'app-empty-state',
  template: `
    <div class="empty">
      <p>
        <strong>{{ title() }}</strong>
      </p>
      <p><ng-content /></p>
    </div>
  `,
})
export class EmptyState {
  readonly title = input.required<string>();
}
