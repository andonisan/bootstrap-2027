/** A failed request: its status, a message to show, the field errors of a 400, and the whole problem the API answered. */
export class ApiError extends Error {
  constructor(
    readonly status: number,
    message: string,
    readonly errors: Record<string, string[]> = {},
    readonly problem: Problem = {},
  ) {
    super(message);
  }
}

export interface Problem {
  title?: string;
  errors?: Record<string, string[]>;
  [member: string]: unknown;
}

/** Longer than the API's own request timeout (10 s), so the API's 503 arrives first when the API is up. */
const REQUEST_TIMEOUT_MS = 15_000;

async function toError(response: Response): Promise<ApiError> {
  const problem: Problem = await response.json().catch(() => ({}));
  const firstFieldError = Object.values(problem.errors ?? {}).flat()[0];
  return new ApiError(
    response.status,
    firstFieldError ?? problem.title ?? response.statusText,
    problem.errors,
    problem,
  );
}

function unreachable(error: unknown): ApiError {
  const timedOut = error instanceof DOMException && error.name === 'TimeoutError';
  return new ApiError(0, timedOut ? 'The server did not answer in time.' : 'The server could not be reached.');
}

export async function http<T>(
  path: string,
  init: { method?: string; body?: unknown; headers?: Record<string, string> } = {},
): Promise<T> {
  const response = await fetch(path, {
    method: init.method ?? 'GET',
    headers: init.body === undefined ? init.headers : { 'Content-Type': 'application/json', ...init.headers },
    body: init.body === undefined ? undefined : JSON.stringify(init.body),
    signal: AbortSignal.timeout(REQUEST_TIMEOUT_MS),
  }).catch((error: unknown) => {
    throw unreachable(error);
  });
  if (!response.ok) throw await toError(response);
  return (await response.json()) as T;
}
