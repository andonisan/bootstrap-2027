import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { chooseTheme, currentTheme, subscribeTheme, systemTheme, THEME_KEY } from './theme';

type Change = () => void;

function fakeSystem(dark: boolean) {
  const changes = new Set<Change>();
  const query = {
    matches: dark,
    addEventListener: (_: string, listener: Change) => changes.add(listener),
    removeEventListener: (_: string, listener: Change) => changes.delete(listener),
  };
  vi.stubGlobal(
    'matchMedia',
    vi.fn(() => query),
  );
  return {
    changes,
    flip(next: boolean) {
      query.matches = next;
      for (const change of changes) change();
    },
  };
}

describe('theme', () => {
  beforeEach(() => {
    localStorage.clear();
    delete document.documentElement.dataset.theme;
  });
  afterEach(() => vi.unstubAllGlobals());

  it('follows the system while nothing is picked', () => {
    fakeSystem(true);
    expect(systemTheme()).toBe('dark');
    expect(currentTheme()).toBe('dark');
  });

  it('is light when the browser cannot tell', () => {
    vi.stubGlobal('matchMedia', undefined);
    expect(systemTheme()).toBe('light');
  });

  it('stores a pick that differs from the system', () => {
    fakeSystem(false);
    chooseTheme('dark');
    expect(document.documentElement.dataset.theme).toBe('dark');
    expect(localStorage.getItem(THEME_KEY)).toBe('dark');
    expect(currentTheme()).toBe('dark');
  });

  it('clears the pick when it matches the system again', () => {
    fakeSystem(false);
    chooseTheme('dark');
    chooseTheme('light');
    expect(document.documentElement.dataset.theme).toBeUndefined();
    expect(localStorage.getItem(THEME_KEY)).toBeNull();
  });

  it('ignores a value it did not write', () => {
    fakeSystem(false);
    document.documentElement.dataset.theme = 'sepia';
    expect(currentTheme()).toBe('light');
  });

  it('still switches when storage is blocked', () => {
    fakeSystem(false);
    vi.spyOn(Storage.prototype, 'setItem').mockImplementation(() => {
      throw new Error('blocked');
    });
    chooseTheme('dark');
    expect(currentTheme()).toBe('dark');
  });

  it('tells subscribers about a pick and a system change, until they leave', () => {
    const system = fakeSystem(false);
    const listener = vi.fn();
    const leave = subscribeTheme(listener);
    chooseTheme('dark');
    system.flip(true);
    expect(listener).toHaveBeenCalledTimes(2);
    leave();
    chooseTheme('light');
    expect(system.changes.size).toBe(0);
    expect(listener).toHaveBeenCalledTimes(2);
  });
});
