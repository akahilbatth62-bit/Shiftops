import type { ProblemDetails } from './types';

const TOKEN_KEY = 'shiftops.token';

export const tokenStore = {
  get: () => localStorage.getItem(TOKEN_KEY),
  set: (t: string) => localStorage.setItem(TOKEN_KEY, t),
  clear: () => localStorage.removeItem(TOKEN_KEY),
};

/** Error thrown for any non-2xx response, carrying the API's ProblemDetails. */
export class ApiError extends Error {
  constructor(public status: number, public problem: ProblemDetails) {
    super(ApiError.describe(problem, status));
  }

  static describe(p: ProblemDetails, status: number): string {
    if (p.errors) {
      const first = Object.values(p.errors).flat()[0];
      if (first) return first;
    }
    return p.detail ?? p.title ?? `Request failed (${status})`;
  }
}

let onUnauthorized: (() => void) | null = null;
/** The auth context registers a callback so an expired token logs the user out. */
export function setUnauthorizedHandler(handler: (() => void) | null) {
  onUnauthorized = handler;
}

/** Tiny fetch wrapper: adds the JWT, parses JSON, and turns errors into ApiError. */
export async function api<T>(path: string, options: { method?: string; body?: unknown } = {}): Promise<T> {
  const headers: Record<string, string> = { Accept: 'application/json' };
  const token = tokenStore.get();
  if (token) headers.Authorization = `Bearer ${token}`;
  if (options.body !== undefined) headers['Content-Type'] = 'application/json';

  const res = await fetch(`/api${path}`, {
    method: options.method ?? 'GET',
    headers,
    body: options.body !== undefined ? JSON.stringify(options.body) : undefined,
  });

  if (res.status === 401 && token) onUnauthorized?.();
  if (res.status === 204) return undefined as T;

  const text = await res.text();
  const data = text ? JSON.parse(text) : undefined;
  if (!res.ok) throw new ApiError(res.status, (data ?? {}) as ProblemDetails);
  return data as T;
}
