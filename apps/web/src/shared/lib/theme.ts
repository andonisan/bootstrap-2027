export type Theme = 'light' | 'dark';

export const THEME_KEY = 'theme';
const DARK = '(prefers-color-scheme: dark)';

const media = (): MediaQueryList | null => (typeof window.matchMedia === 'function' ? window.matchMedia(DARK) : null);

export const systemTheme = (): Theme => (media()?.matches ? 'dark' : 'light');

const picked = (): Theme | null => {
  const value = document.documentElement.dataset.theme;
  return value === 'light' || value === 'dark' ? value : null;
};

export const currentTheme = (): Theme => picked() ?? systemTheme();

const listeners = new Set<() => void>();

export function subscribeTheme(listener: () => void): () => void {
  const query = media();
  listeners.add(listener);
  query?.addEventListener('change', listener);
  return () => {
    listeners.delete(listener);
    query?.removeEventListener('change', listener);
  };
}

function storeIfStorageAllows(theme: Theme | null): boolean {
  try {
    if (theme) localStorage.setItem(THEME_KEY, theme);
    else localStorage.removeItem(THEME_KEY);
    return true;
  } catch {
    return false;
  }
}

export function chooseTheme(theme: Theme): void {
  const pick = theme === systemTheme() ? null : theme;
  if (pick) document.documentElement.dataset.theme = pick;
  else delete document.documentElement.dataset.theme;
  storeIfStorageAllows(pick);
  for (const listener of listeners) listener();
}
