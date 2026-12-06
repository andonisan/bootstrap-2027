import { queryOptions, useQuery } from '@tanstack/react-query';
import { http } from './http';

/** The flags the web knows, as the API's catalog names them. scripts/flags/check-flags.test.mjs checks them against docs/model/model.json. */
export const FLAGS = ['due-dates'] as const;
export type Flag = (typeof FLAGS)[number];

export const featuresQuery = () =>
  queryOptions({ queryKey: ['features'] as const, queryFn: () => http<string[]>('/api/features'), staleTime: 60_000 });

/** Whether a flag is on for this user. Off while the list loads and when it cannot be loaded: what a flag hides stays hidden. */
export function useFlag(flag: Flag): boolean {
  const features = useQuery(featuresQuery());
  return features.data?.includes(flag) ?? false;
}
