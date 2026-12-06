import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { renderHook, waitFor } from '@testing-library/react';
import type { ReactNode } from 'react';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { useFlag } from './features';

function renderFlag(answer: () => Promise<Response>) {
  vi.stubGlobal('fetch', vi.fn(answer));
  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  const wrapper = ({ children }: { children: ReactNode }) => (
    <QueryClientProvider client={client}>{children}</QueryClientProvider>
  );
  return renderHook(() => useFlag('due-dates'), { wrapper });
}

const answer = (status: number, body: unknown) => () => Promise.resolve(new Response(JSON.stringify(body), { status }));

describe('useFlag', () => {
  afterEach(() => vi.unstubAllGlobals());

  it('is on when the API lists the flag', async () => {
    const flag = renderFlag(answer(200, ['due-dates']));

    await waitFor(() => expect(flag.result.current).toBe(true));
  });

  it('is off when the API does not list it', async () => {
    const flag = renderFlag(answer(200, []));

    await waitFor(() => expect(vi.mocked(fetch)).toHaveBeenCalled());
    expect(flag.result.current).toBe(false);
  });

  it('is off while the list loads and when it cannot be loaded', async () => {
    const flag = renderFlag(answer(503, { title: 'Unavailable' }));

    expect(flag.result.current).toBe(false);
    await waitFor(() => expect(vi.mocked(fetch)).toHaveBeenCalled());
    expect(flag.result.current).toBe(false);
  });
});
