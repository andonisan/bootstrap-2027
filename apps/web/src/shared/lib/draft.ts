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

function writeIfStorageAllows(key: string, value: unknown): boolean {
  try {
    if (value === null) sessionStorage.removeItem(PREFIX + key);
    else sessionStorage.setItem(PREFIX + key, JSON.stringify(value));
    return true;
  } catch {
    return false;
  }
}

export function useDraft<T>(key: string, empty: T) {
  const [value, setValue] = useState<T>(() => read<T>(key) ?? empty);
  const change = (next: T) => {
    setValue(next);
    writeIfStorageAllows(key, next);
  };
  const clear = () => {
    setValue(empty);
    writeIfStorageAllows(key, null);
  };
  return [value, change, clear] as const;
}
