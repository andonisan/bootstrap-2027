import { queryOptions } from '@tanstack/react-query';
import { ApiError, http } from './http';

/** Who is signed in, as the server's /auth/user says: a name to show and what their roles allow. Never a token. */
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

/** The permission of whoever manages the feature flags from the admin screen. The API checks it again on every request. */
export const MANAGE_FLAGS = 'flags.manage';

/** Whether the session's roles allow managing the flags: the web shows the screen and its link only then. */
export const canManageFlags = (session: Session | null) => session?.permissions.includes(MANAGE_FLAGS) ?? false;

/** The session, or null without one. The router reads it before any route loads; the API is the only judge. */
export const sessionQuery = () =>
  queryOptions({ queryKey: ['session'] as const, queryFn: readSession, staleTime: 5 * 60_000 });

export const SIGN_OUT_URL = '/auth/logout';

/** The server's sign-in, which comes back to returnUrl: a path of this site, the server refuses any other. */
export const signInUrl = (returnUrl: string) => `/auth/login?returnUrl=${encodeURIComponent(returnUrl)}`;

const here = () => `${window.location.pathname}${window.location.search}`;
const leaveFor = (url: string) => window.location.assign(url);

/**
 * What a 401 does, for every query and mutation: the session ended, so the page goes to sign in and comes back here.
 * The forms keep what was typed in a draft (useDraft), so nothing typed is lost on the way.
 */
export function onUnauthorized(error: unknown, go: (url: string) => void = leaveFor): void {
  if (error instanceof ApiError && error.status === 401) go(signInUrl(here()));
}
