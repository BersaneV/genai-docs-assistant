import { HttpErrorResponse } from '@angular/common/http';

/** RFC 7807 body returned by the API (docs/API.md, "Errors"). */
interface ProblemDetails {
  title?: string;
  status?: number;
  detail?: string;
  errors?: Record<string, string[]>;
}

/** An API failure with a message that is safe to show to the user. */
export class ApiError extends Error {
  constructor(
    message: string,
    readonly status: number,
  ) {
    super(message);
    this.name = 'ApiError';
  }
}

const isProblem = (body: unknown): body is ProblemDetails =>
  typeof body === 'object' && body !== null;

export function toApiError(response: HttpErrorResponse): ApiError {
  const status = response.status;
  if (status === 0) {
    return new ApiError(
      'Cannot reach the API. Check that the backend is running and reachable.',
      0,
    );
  }
  const problem = isProblem(response.error) ? response.error : {};
  const fieldMessages = Object.values(problem.errors ?? {}).flat();
  if (fieldMessages.length > 0) {
    return new ApiError(fieldMessages.join(' '), status);
  }
  const text =
    problem.detail ?? problem.title ?? `The API returned an unexpected error (${status}).`;
  if (status === 429) {
    const wait = Number(response.headers.get('Retry-After'));
    const hint =
      Number.isFinite(wait) && wait > 0 ? ` Try again in ${wait} seconds.` : ' Try again shortly.';
    return new ApiError(`${text.replace(/\.?$/, '.')}${hint}`, status);
  }
  return new ApiError(text, status);
}

export function errorMessage(error: unknown): string {
  return error instanceof ApiError ? error.message : 'Something went wrong. Try again.';
}
