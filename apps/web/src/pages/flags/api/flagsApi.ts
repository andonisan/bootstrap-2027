import { queryOptions, useMutation, useQueryClient } from '@tanstack/react-query';
import { ApiError, featuresQuery, http } from '@/shared/api';

export type FlagState = 'Off' | 'On' | 'Selected';

export interface Audience {
  roles: string[];
  users: string[];
  percentage: number;
}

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

export interface FlagChoice extends Audience {
  state: FlagState;
}

export const flagsKey = ['admin', 'flags'] as const;

export const flagsQuery = () =>
  queryOptions({
    queryKey: flagsKey,
    queryFn: () => http<FlagCatalog>('/api/admin/flags'),
    refetchOnWindowFocus: false,
  });

export function conflictOf(error: unknown): AdminFlag | null {
  return error instanceof ApiError && error.status === 409
    ? ((error.problem.current as AdminFlag | undefined) ?? null)
    : null;
}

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
