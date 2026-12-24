import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { createMemoryHistory, RouterProvider } from '@tanstack/react-router';
import { cleanup, render, screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import { LIVE_REFRESH_MS } from '@/shared/api';
import { coordinator, fakeApi } from '@/shared/testing';
import { createAppRouter } from './router';

function renderApp(path = '/') {
  const queryClient = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  const router = createAppRouter(queryClient, createMemoryHistory({ initialEntries: [path] }));
  render(
    <QueryClientProvider client={queryClient}>
      <RouterProvider router={router} />
    </QueryClientProvider>,
  );
}

const seeded = () => ({
  id: 'office',
  name: 'Office',
  items: [
    {
      id: 'coffee',
      title: 'Order coffee',
      dueDate: '2027-02-27',
      assignee: 'user-2',
      isDone: false,
      completedAt: null,
      isOverdue: true,
    },
  ],
});

describe('the todo app', () => {
  let api: ReturnType<typeof fakeApi>;

  beforeEach(() => {
    api = fakeApi([seeded()]);
    vi.stubGlobal('fetch', vi.fn(api.fetch));
  });

  it('lists the lists with their progress', async () => {
    renderApp();

    expect(await screen.findByText('Office')).toBeTruthy();
    expect(screen.getByText('0 of 1 done')).toBeTruthy();
  });

  it('creates a list, adds an item and completes it', async () => {
    const user = userEvent.setup();
    renderApp();

    await user.type(await screen.findByLabelText('New list name'), 'Moving house');
    await user.click(screen.getByRole('button', { name: 'Create list' }));
    await user.click(await screen.findByText('Moving house'));

    await user.type(await screen.findByLabelText('New item title'), 'Book the van');
    await user.type(screen.getByLabelText('Due date'), '2027-03-01');
    await user.type(screen.getByLabelText('Assignee'), 'user-1');
    await user.click(screen.getByRole('button', { name: 'Add' }));
    await user.click(await screen.findByLabelText('Complete Book the van'));

    expect(await screen.findByLabelText('Reopen Book the van')).toBeTruthy();
    expect(screen.getByText('Due Mar 1, 2027')).toBeTruthy();
    expect(api.lists[1]?.items[0]).toMatchObject({ title: 'Book the van', assignee: 'user-1', isDone: true });
  });

  it('reassigns an item, changes its due date and reopens it', async () => {
    const user = userEvent.setup();
    api.lists[0]?.items[0] && Object.assign(api.lists[0].items[0], { isDone: true });
    renderApp('/lists/office');

    const assignee = await screen.findByLabelText('Assignee of Order coffee');
    await user.clear(assignee);
    await user.type(assignee, 'user-3{Enter}');
    await user.clear(await screen.findByLabelText('Due date of Order coffee'));
    await user.click(screen.getByLabelText('Reopen Order coffee'));

    await waitFor(() =>
      expect(api.lists[0]?.items[0]).toMatchObject({ assignee: 'user-3', dueDate: null, isDone: false }),
    );
  });

  it('hides the due date of an item while the due-dates flag is off', async () => {
    api = fakeApi([seeded()], []);
    vi.stubGlobal('fetch', vi.fn(api.fetch));
    renderApp('/lists/office');

    expect(await screen.findByLabelText('Assignee of Order coffee')).toBeTruthy();
    expect(screen.queryByLabelText('Due date of Order coffee')).toBeNull();
  });

  it('hides the done items when asked, while the hide-completed flag is on', async () => {
    const list = seeded();
    list.items.push({ ...list.items[0], id: 'milk', title: 'Buy milk', isDone: true, isOverdue: false } as never);
    api = fakeApi([list], ['hide-completed']);
    vi.stubGlobal('fetch', vi.fn(api.fetch));
    const user = userEvent.setup();
    renderApp('/lists/office');

    expect(await screen.findByText('Buy milk')).toBeTruthy();
    await user.click(screen.getByLabelText('Hide done items'));
    expect(screen.queryByText('Buy milk')).toBeNull();
    expect(screen.getByText('Order coffee')).toBeTruthy();
  });

  it('offers no way to hide done items while the hide-completed flag is off', async () => {
    renderApp('/lists/office');

    expect(await screen.findByText('Order coffee')).toBeTruthy();
    expect(screen.queryByLabelText('Hide done items')).toBeNull();
  });

  it('reads the lists again every few seconds while the live-refresh flag is on', async () => {
    vi.useFakeTimers({ shouldAdvanceTime: true });
    try {
      api = fakeApi([seeded()], ['live-refresh']);
      const fetch = vi.fn(api.fetch);
      vi.stubGlobal('fetch', fetch);
      renderApp();
      expect(await screen.findByText('Office')).toBeTruthy();
      const reads = () => fetch.mock.calls.filter(([url]) => String(url).endsWith('/api/lists')).length;
      const before = reads();

      await vi.advanceTimersByTimeAsync(LIVE_REFRESH_MS + 100);

      await waitFor(() => expect(reads()).toBeGreaterThan(before));
    } finally {
      vi.useRealTimers();
    }
  });

  it('shows overdue items', async () => {
    renderApp('/lists/office');

    const row = (await screen.findByText('Order coffee')).closest('li') as HTMLElement;
    expect(within(row).getByText(/Overdue/)).toBeTruthy();
  });

  it('nudges who has an overdue item, once a day', async () => {
    api = fakeApi([seeded()], ['due-dates'], coordinator);
    vi.stubGlobal('fetch', vi.fn(api.fetch));
    const user = userEvent.setup();
    renderApp('/lists/office');

    const nudge = await screen.findByRole('button', { name: 'Nudge user-2 about Order coffee' });
    await user.click(nudge);
    expect(await screen.findByText('Nudged')).toBeTruthy();

    await user.click(nudge);
    expect((await screen.findByRole('alert')).textContent).toBe('This item was nudged today. Try again tomorrow.');
    expect(screen.queryByText('Nudged')).toBeNull();
  });

  it('offers no nudge to who may not coordinate', async () => {
    renderApp('/lists/office');

    expect(await screen.findByText('Order coffee')).toBeTruthy();
    expect(screen.queryByRole('button', { name: /^Nudge/ })).toBeNull();
  });

  it('offers no nudge for an item that is not overdue, or that nobody has', async () => {
    const list = seeded();
    const [coffee] = list.items;
    list.items = [
      { ...coffee, id: 'milk', title: 'Buy milk', isOverdue: false } as never,
      { ...coffee, id: 'plants', title: 'Water the plants', assignee: null } as never,
    ];
    api = fakeApi([list], ['due-dates'], coordinator);
    vi.stubGlobal('fetch', vi.fn(api.fetch));
    renderApp('/lists/office');

    expect(await screen.findByText('Water the plants')).toBeTruthy();
    expect(screen.queryByRole('button', { name: /^Nudge/ })).toBeNull();
  });

  it('shows the problem the API returns', async () => {
    const user = userEvent.setup();
    renderApp();

    await user.click(await screen.findByRole('button', { name: 'Create list' }));

    expect((await screen.findByRole('alert')).textContent).toBe('One or more validation errors occurred.');
  });

  it('says when the API is unavailable instead of loading forever', async () => {
    const timeout = {
      type: 'urn:bootstrap:timeout',
      title: 'The request did not finish within 10 seconds.',
      status: 503,
    };
    vi.stubGlobal(
      'fetch',
      vi.fn((input: RequestInfo | URL) =>
        String(input) === '/auth/user'
          ? api.fetch(input)
          : Promise.resolve(new Response(JSON.stringify(timeout), { status: 503 })),
      ),
    );
    renderApp();

    expect(await screen.findByText('The lists could not be loaded.')).toBeTruthy();
    expect(screen.queryByText('Loading…')).toBeNull();
  });

  it('says when a list does not exist', async () => {
    renderApp('/lists/missing');

    expect(await screen.findByText('The list could not be loaded.')).toBeTruthy();
  });

  it('switches the theme', async () => {
    const user = userEvent.setup();
    renderApp();

    await user.click(await screen.findByRole('button', { name: 'Switch to dark theme' }));

    expect(document.documentElement.dataset.theme).toBe('dark');
  });

  it('shows who is signed in, with a sign-out form the server answers', async () => {
    renderApp();

    expect(await screen.findByText('Max Member')).toBeTruthy();
    const signOut = screen.getByRole('button', { name: 'Sign out' }).closest('form');
    expect(signOut?.getAttribute('method')).toBe('post');
    expect(signOut?.getAttribute('action')).toBe('/auth/logout');
  });

  it('never asks for the lists without a session', async () => {
    api = fakeApi([seeded()], ['due-dates'], null);
    const fetch = vi.fn(api.fetch);
    vi.stubGlobal('fetch', fetch);
    renderApp('/lists/office');

    await waitFor(() => expect(fetch).toHaveBeenCalledWith('/auth/user', expect.anything()));
    expect(fetch.mock.calls.map(([path]) => String(path))).not.toContain('/api/lists/office');
    expect(screen.queryByText('Order coffee')).toBeNull();
  });

  it('says so when the server cannot tell who is signed in', async () => {
    vi.stubGlobal(
      'fetch',
      vi.fn(() => Promise.reject(new TypeError('Failed to fetch'))),
    );
    renderApp();

    expect((await screen.findByRole('alert')).textContent).toContain('The server could not be reached.');
  });

  it('keeps what was typed in a form across a sign-in, and forgets it once the list is created', async () => {
    const user = userEvent.setup();
    renderApp();
    await user.type(await screen.findByLabelText('New list name'), 'Half typed');
    cleanup();

    renderApp();
    const name = await screen.findByLabelText('New list name');
    expect((name as HTMLInputElement).value).toBe('Half typed');
    await user.click(screen.getByRole('button', { name: 'Create list' }));

    await waitFor(() => expect((name as HTMLInputElement).value).toBe(''));
    expect(sessionStorage.length).toBe(0);
  });
});
