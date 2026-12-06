// The theme follows the system until the person picks the other one; only that pick is stored.
// index.html applies the stored pick before the first paint, and this store keeps React in step with it.
export type Theme = 'light' | 'dark';

export const THEME_KEY = 'theme';
const DARK = '(prefers-color-scheme: dark)';

const media = (): MediaQueryList | null => (typeof window.matchMedia === 'function' ? window.matchMedia(DARK) : null);

export const systemTheme = (): Theme => (media()?.matches ? 'dark' : 'light');

const picked = (): Theme | null => {
  const value = document.documentElement.dataset.theme;
  return value === 'light' || value === 'dark' ? value : null;
};

/** The theme on screen: the person's pick, or the system's. */
export const currentTheme = (): Theme => picked() ?? systemTheme();

const listeners = new Set<() => void>();

/** For useSyncExternalStore: tells React when the pick or the system theme changes. */
export function subscribeTheme(listener: () => void): () => void {
  const query = media();
  listeners.add(listener);
  query?.addEventListener('change', listener);
  return () => {
    listeners.delete(listener);
    query?.removeEventListener('change', listener);
  };
}

function store(theme: Theme | null): void {
  try {
    if (theme) localStorage.setItem(THEME_KEY, theme);
    else localStorage.removeItem(THEME_KEY);
  } catch {
    // Storage can be blocked; the pick then lasts until the page is reloaded.
  }
}

/** Picks a theme. Picking the system's theme clears the pick, so the page follows the system again. */
export function chooseTheme(theme: Theme): void {
  const pick = theme === systemTheme() ? null : theme;
  if (pick) document.documentElement.dataset.theme = pick;
  else delete document.documentElement.dataset.theme;
  store(pick);
  for (const listener of listeners) listener();
}
