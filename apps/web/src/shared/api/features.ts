import { queryOptions, useQuery } from '@tanstack/react-query';
import { http } from './http';

export const FLAGS = ['due-dates', 'hide-completed', 'live-refresh'] as const;
export type Flag = (typeof FLAGS)[number];

export const LIVE_REFRESH_MS = 10_000;

export const featuresQuery = () =>
  queryOptions({ queryKey: ['features'] as const, queryFn: () => http<string[]>('/api/features'), staleTime: 60_000 });

export function useFlag(flag: Flag): boolean {
  const features = useQuery(featuresQuery());
  return features.data?.includes(flag) ?? false;
}
