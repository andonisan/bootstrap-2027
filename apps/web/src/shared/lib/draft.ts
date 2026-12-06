import { useState } from 'react';

const PREFIX = 'draft:';

function read<T>(key: string): T | null {
  try {
    const stored = sessionStorage.getItem(PREFIX + key);
    return stored === null ? null : (JSON.parse(stored) as T);
  } catch {
    return null;
  }
}

function write(key: string, value: unknown): void {
  try {
    if (value === null) sessionStorage.removeItem(PREFIX + key);
    else sessionStorage.setItem(PREFIX + key, JSON.stringify(value));
  } catch {
    // Storage can be blocked; the draft then lasts as long as the page.
  }
}

/**
 * Form state that survives leaving the page in this tab: signing in again after the session ends goes to Keycloak and
 * back, and the form comes back with what was typed. clear() forgets it once the server took it.
 */
export function useDraft<T>(key: string, empty: T) {
  const [value, setValue] = useState<T>(() => read<T>(key) ?? empty);
  const change = (next: T) => {
    setValue(next);
    write(key, next);
  };
  const clear = () => {
    setValue(empty);
    write(key, null);
  };
  return [value, change, clear] as const;
}
