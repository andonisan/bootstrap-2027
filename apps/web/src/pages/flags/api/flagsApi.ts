import { queryOptions, useMutation, useQueryClient } from '@tanstack/react-query';
import { ApiError, featuresQuery, http } from '@/shared/api';

export type FlagState = 'Off' | 'On' | 'Selected';

export interface Audience {
  roles: string[];
  users: string[];
  percentage: number;
}

/** A flag as GET /api/admin/flags answers it. A flag whose state is in configuration has no states, state or version. */
export interface AdminFlag {
  key: string;
  description: string;
  owner: string;
  kind: 'Release' | 'Ops' | 'Experiment' | 'Permission';
  removeBy: string | null;
  states: FlagState[];
  state: FlagState | null;
  audience: Audience;
  forcedOff: boolean;
  on: boolean;
  version: string | null;
}

export interface FlagCatalog {
  roles: string[];
  flags: AdminFlag[];
}

/** What an admin chose for a flag: the body of PUT /api/admin/flags/{key}. */
export interface FlagChoice extends Audience {
  state: FlagState;
}

export const flagsKey = ['admin', 'flags'] as const;

/** Read once per visit: every read and change of the flags spends the administration rate limit. */
export const flagsQuery = () =>
  queryOptions({
    queryKey: flagsKey,
    queryFn: () => http<FlagCatalog>('/api/admin/flags'),
    refetchOnWindowFocus: false,
  });

/** The flag as it is now, from a 409 problem's current member, or null when the error is something else. */
export function conflictOf(error: unknown): AdminFlag | null {
  return error instanceof ApiError && error.status === 409
    ? ((error.problem.current as AdminFlag | undefined) ?? null)
    : null;
}

/**
 * Saves a choice against the version the screen read (If-Match). On success the catalog takes the flag as the API
 * answered it, with its new version, and the web reads which flags are on again. On a 409 the catalog is read again,
 * and the mutation ends only once it has arrived, so the form starts again from the server's values.
 */
export function useChangeFlag() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: ({ flag, choice }: { flag: AdminFlag; choice: FlagChoice }) =>
      http<AdminFlag>(`/api/admin/flags/${encodeURIComponent(flag.key)}`, {
        method: 'PUT',
        body: choice,
        headers: { 'If-Match': `"${flag.version ?? ''}"` },
      }),
    onSuccess: (saved) => {
      queryClient.setQueryData<FlagCatalog>(flagsKey, (catalog) =>
        catalog ? { ...catalog, flags: catalog.flags.map((flag) => (flag.key === saved.key ? saved : flag)) } : catalog,
      );
      return queryClient.invalidateQueries({ queryKey: featuresQuery().queryKey });
    },
    onError: (error) => (conflictOf(error) ? queryClient.invalidateQueries({ queryKey: flagsKey }) : undefined),
  });
}
