import type { Audience, FlagState } from '../api/flagsApi';

const plural = (count: number, word: string) => `${count} ${word}${count === 1 ? '' : 's'}`;

/** A state in words, for the confirmation, the status message and the conflict: "on for admin, 2 users and 10% of the rest". */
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

/** The ids typed one per line, without blank lines or the spaces around them. */
export const lines = (text: string) =>
  text
    .split(/\r?\n/)
    .map((line) => line.trim())
    .filter(Boolean);
