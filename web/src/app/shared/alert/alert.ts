import { Component, input } from '@angular/core';

/** Error message announced to assistive technology; the text label means colour is not the only cue. */
@Component({
  selector: 'app-alert',
  template: `
    <div class="alert" role="alert">
      <span aria-hidden="true">&#9888;</span>
      <div><strong>Error:</strong> {{ message() }} <ng-content /></div>
    </div>
  `,
})
export class Alert {
  readonly message = input.required<string>();
}
