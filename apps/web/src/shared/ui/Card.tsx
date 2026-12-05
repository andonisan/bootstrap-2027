import type { ReactNode } from 'react';

export function Card({ children }: { children: ReactNode }) {
  return <section className="rounded-lg border border-border bg-surface p-4">{children}</section>;
}
