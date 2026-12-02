import { Component, input } from '@angular/core';

@Component({
  selector: 'app-loading',
  template: `<p class="loading" role="status">
    <span class="spinner" aria-hidden="true"></span>{{ label() }}
  </p>`,
})
export class Loading {
  readonly label = input('Loading...');
}
