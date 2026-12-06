import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { createMemoryHistory, createRouter, RouterProvider } from '@tanstack/react-router';
import { render, screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import { fakeApi } from '@/shared/testing';
import { routeTree } from './router';

function renderApp(path = '/') {
  const router = createRouter({ routeTree, history: createMemoryHistory({ initialEntries: [path] }) });
  const queryClient = new QueryClient({ defaultOptions: { queries: { retry: false } } });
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

  it('shows overdue items', async () => {
    renderApp('/lists/office');

    const row = (await screen.findByText('Order coffee')).closest('li') as HTMLElement;
    expect(within(row).getByText(/Overdue/)).toBeTruthy();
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
      vi.fn(() => Promise.resolve(new Response(JSON.stringify(timeout), { status: 503 }))),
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
});
