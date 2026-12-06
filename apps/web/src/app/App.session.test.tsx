import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import { fakeApi } from '@/shared/testing';
import { App } from './App';

describe('the app with its own router and query client', () => {
  let api: ReturnType<typeof fakeApi>;

  beforeEach(() => {
    api = fakeApi([{ id: 'office', name: 'Office', items: [] }]);
    window.history.pushState({}, '', '/');
  });

  it('keeps the draft when the session ends before the server takes it', async () => {
    const user = userEvent.setup();
    const fetch = vi.fn((input: RequestInfo | URL, init?: RequestInit) =>
      init?.method === 'POST'
        ? Promise.resolve(new Response('{"title":"Unauthorized"}', { status: 401 }))
        : api.fetch(input, init),
    );
    vi.stubGlobal('fetch', fetch);
    render(<App />);

    await user.type(await screen.findByLabelText('New list name'), 'Typed before it ended');
    await user.click(screen.getByRole('button', { name: 'Create list' }));

    await vi.waitFor(() =>
      expect(fetch).toHaveBeenCalledWith('/api/lists', expect.objectContaining({ method: 'POST' })),
    );
    expect(sessionStorage.getItem('draft:create-list')).toBe('"Typed before it ended"');
  });
});
