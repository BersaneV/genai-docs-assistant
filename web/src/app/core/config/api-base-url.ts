import { InjectionToken } from '@angular/core';
import { environment } from '../../../environments/environment';

/** API origin without trailing slash; empty means same origin (dev proxy). */
export const API_BASE_URL = new InjectionToken<string>('API_BASE_URL', {
  providedIn: 'root',
  factory: () => environment.apiBaseUrl,
});
