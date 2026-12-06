import type { Audience, FlagState } from '../api/flagsApi';

const plural = (count: number, word: string) => `${count} ${word}${count === 1 ? '' : 's'}`;

export function describeState(state: FlagState | null, audience: Audience): string {
  if (state === 'On') return 'on for everyone';
  if (state !== 'Selected') return 'off';
  const parts = [
    ...audience.roles,
    ...(audience.users.length ? [plural(audience.users.length, 'user')] : []),
    ...(audience.percentage ? [`${audience.percentage}% of everyone else`] : []),
  ];
  const last = parts.pop();
  return `on for ${parts.length ? `${parts.join(', ')} and ${last}` : last}`;
}

export const lines = (text: string) =>
  text
    .split(/\r?\n/)
    .map((line) => line.trim())
    .filter(Boolean);
