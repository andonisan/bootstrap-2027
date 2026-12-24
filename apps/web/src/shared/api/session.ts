import { queryOptions } from '@tanstack/react-query';
import { ApiError, http } from './http';

export interface Session {
  name: string;
  permissions: string[];
}

async function readSession(): Promise<Session | null> {
  try {
    return await http<Session>('/auth/user');
  } catch (error) {
    if (error instanceof ApiError && error.status === 401) return null;
    throw error;
  }
}

export const MANAGE_FLAGS = 'flags.manage';

export const canManageFlags = (session: Session | null) => session?.permissions.includes(MANAGE_FLAGS) ?? false;

export const NUDGE_ITEMS = 'todos.items.nudge';

export const canNudge = (session: Session | null) => session?.permissions.includes(NUDGE_ITEMS) ?? false;

export const sessionQuery = () =>
  queryOptions({ queryKey: ['session'] as const, queryFn: readSession, staleTime: 5 * 60_000 });

export const SIGN_OUT_URL = '/auth/logout';

export const signInUrl = (returnUrl: string) => `/auth/login?returnUrl=${encodeURIComponent(returnUrl)}`;

const here = () => `${window.location.pathname}${window.location.search}`;
const leaveFor = (url: string) => window.location.assign(url);

export function onUnauthorized(error: unknown, go: (url: string) => void = leaveFor): void {
  if (error instanceof ApiError && error.status === 401) go(signInUrl(here()));
}
