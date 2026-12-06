import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { createMemoryHistory, RouterProvider } from '@tanstack/react-router';
import { render, screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { featuresQuery } from '@/shared/api';
import { admin, fakeApi } from '@/shared/testing';
import { createAppRouter } from './router';

function renderAt(path: string) {
  const queryClient = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  const router = createAppRouter(queryClient, createMemoryHistory({ initialEntries: [path] }));
  render(
    <QueryClientProvider client={queryClient}>
      <RouterProvider router={router} />
    </QueryClientProvider>,
  );
  return router;
}

const form = async (key: string) => screen.findByRole('form', { name: `Change ${key}` });

const calls = (path: string, method = 'GET') =>
  vi.mocked(fetch).mock.calls.filter(([url, init]) => String(url) === path && (init?.method ?? 'GET') === method);

async function save(user: ReturnType<typeof userEvent.setup>, key: string) {
  await user.click(screen.getByRole('button', { name: `Save ${key}` }));
  await user.click(screen.getByRole('button', { name: `Change ${key}` }));
}

describe('the flags screen', () => {
  let api: ReturnType<typeof fakeApi>;

  beforeEach(() => {
    api = fakeApi([], ['due-dates'], admin);
    vi.stubGlobal('fetch', vi.fn(api.fetch));
  });

  afterEach(() => vi.unstubAllGlobals());

  it('shows every flag once the server answered, with a form only where the state is kept here', async () => {
    renderAt('/admin/flags');

    expect((await screen.findByRole('status')).textContent).toBe('');
    expect(screen.getByRole('alert').textContent).toBe('');
    expect(screen.getByText('Loading…')).toBeTruthy();
    const ops = await form('live-refresh');
    expect(within(ops).getByRole('radio', { name: 'Off' })).toHaveProperty('checked', true);
    expect(within(ops).queryByRole('radio', { name: 'Selected' })).toBeNull();
    expect(within(await form('hide-completed')).getByRole('radio', { name: 'Selected' })).toBeTruthy();
    expect(screen.queryByRole('form', { name: 'Change due-dates' })).toBeNull();
    expect(screen.getByText('Its state is set in configuration, not here.')).toBeTruthy();
    expect(screen.getByText(/Remove by 2027-03-31\. It is on for you now\./)).toBeTruthy();
  });

  it('asks before saving, sends the version it read and says politely what was saved', async () => {
    const user = userEvent.setup();
    const { queryClient } = renderAt('/admin/flags').options.context;
    await queryClient.fetchQuery(featuresQuery());

    await user.click(within(await form('live-refresh')).getByRole('radio', { name: 'On' }));
    await user.click(screen.getByRole('button', { name: 'Save live-refresh' }));
    expect(screen.getByText('Change live-refresh from off to on for everyone?')).toBeTruthy();
    await user.click(screen.getByRole('button', { name: 'Change live-refresh' }));

    await waitFor(() => expect(screen.getByRole('status').textContent).toBe('Saved: live-refresh is on for everyone.'));
    const [, init] = calls('/api/admin/flags/live-refresh', 'PUT')[0] ?? [];
    expect(init?.headers).toMatchObject({ 'If-Match': '"v1"' });
    expect(JSON.parse(String(init?.body))).toEqual({ state: 'On', roles: [], users: [], percentage: 0 });
    expect(api.flags.find((flag) => flag.key === 'live-refresh')).toMatchObject({ state: 'On', version: 'v2' });
    expect(queryClient.getQueryState(featuresQuery().queryKey)?.isInvalidated).toBe(true);
    expect(screen.getByRole('alert').textContent).toBe('');
  });

  it('saves nothing when the change is cancelled', async () => {
    const user = userEvent.setup();
    renderAt('/admin/flags');

    await user.click(within(await form('live-refresh')).getByRole('radio', { name: 'On' }));
    await user.click(screen.getByRole('button', { name: 'Save live-refresh' }));
    await user.click(screen.getByRole('button', { name: 'Cancel' }));

    expect(calls('/api/admin/flags/live-refresh', 'PUT')).toHaveLength(0);
  });

  it('saves a selected audience of roles, users and a share of the rest', async () => {
    const user = userEvent.setup();
    renderAt('/admin/flags');

    await user.click(within(await form('hide-completed')).getByRole('radio', { name: 'Selected' }));
    await user.click(screen.getByLabelText('Everyone with the role admin'));
    await user.type(screen.getByLabelText('User ids, one per line'), 'user-1{Enter}{Enter}');
    const share = screen.getByLabelText('Share of everyone else signed in, in percent');
    await user.clear(share);
    await user.type(share, '10');
    await save(user, 'hide-completed');

    await waitFor(() =>
      expect(screen.getByRole('status').textContent).toBe(
        'Saved: hide-completed is on for admin, 1 user and 10% of everyone else.',
      ),
    );
    expect(api.flags.find((flag) => flag.key === 'hide-completed')?.audience).toEqual({
      roles: ['admin'],
      users: ['user-1'],
      percentage: 10,
    });
  });

  it('shows the field errors of the API next to their fields, tied to them and marked invalid', async () => {
    const user = userEvent.setup();
    renderAt('/admin/flags');

    await user.click(within(await form('hide-completed')).getByRole('radio', { name: 'Selected' }));
    await save(user, 'hide-completed');

    const users = screen.getByLabelText('User ids, one per line');
    await waitFor(() => expect(users.getAttribute('aria-invalid')).toBe('true'));
    const message = document.getElementById(users.getAttribute('aria-describedby') ?? '');
    expect(message?.textContent).toBe('Choose who the flag is on for: a role, a user or a percentage above 0.');
    expect(screen.getByLabelText('Everyone with the role admin').getAttribute('aria-invalid')).toBe('true');

    const share = screen.getByLabelText('Share of everyone else signed in, in percent');
    await user.clear(share);
    await user.type(share, '150');
    await save(user, 'hide-completed');

    await waitFor(() =>
      expect(document.getElementById(share.getAttribute('aria-describedby') ?? '')?.textContent).toBe(
        'The percentage is a whole number from 0 to 100.',
      ),
    );
    expect(share.getAttribute('aria-invalid')).toBe('true');
    expect(users.getAttribute('aria-invalid')).toBe('false');
    expect(screen.getByRole('alert').textContent).toBe('');
  });

  it('on a conflict, reads the flag again, starts the form from it and says so in the alert and a dialog', async () => {
    const user = userEvent.setup();
    renderAt('/admin/flags');
    await user.click(within(await form('live-refresh')).getByRole('radio', { name: 'On' }));
    Object.assign(api.flags.find((flag) => flag.key === 'live-refresh') ?? {}, {
      state: 'On',
      version: 'v5',
      on: true,
    });

    await save(user, 'live-refresh');

    await waitFor(() =>
      expect(screen.getByRole('alert').textContent).toBe(
        'live-refresh was changed by someone else first. Nothing was saved.',
      ),
    );
    const dialog = screen.getByRole('dialog', { name: 'live-refresh changed while you were choosing' });
    expect(within(dialog).getByText(/It is on for everyone now\./)).toBeTruthy();
    expect(within(await form('live-refresh')).getByRole('radio', { name: 'On' })).toHaveProperty('checked', true);
    expect(screen.getByRole('status').textContent).toBe('');
    await user.click(within(dialog).getByRole('button', { name: 'Review live-refresh' }));
    expect(dialog.hasAttribute('open')).toBe(false);

    await save(user, 'live-refresh');
    expect(calls('/api/admin/flags/live-refresh', 'PUT').at(-1)?.[1]?.headers).toMatchObject({ 'If-Match': '"v5"' });
  });

  it('refuses a second save while the first is on its way, without disabling the button', async () => {
    const user = userEvent.setup();
    let answer: (response: Response) => void = () => undefined;
    vi.mocked(fetch).mockImplementation((input, init) =>
      init?.method === 'PUT'
        ? new Promise<Response>((resolve) => {
            answer = resolve;
          })
        : api.fetch(input, init),
    );
    renderAt('/admin/flags');

    await user.click(within(await form('live-refresh')).getByRole('radio', { name: 'On' }));
    await save(user, 'live-refresh');
    const button = screen.getByRole('button', { name: 'Save live-refresh' });
    expect(button).toHaveProperty('disabled', false);
    await save(user, 'live-refresh');
    answer(new Response(JSON.stringify({ ...api.flags[2], state: 'On', version: 'v2' }), { status: 200 }));

    await waitFor(() => expect(screen.getByRole('status').textContent).toBe('Saved: live-refresh is on for everyone.'));
    expect(calls('/api/admin/flags/live-refresh', 'PUT')).toHaveLength(1);
  });

  it('says in the form a failure that is neither a field nor a conflict', async () => {
    const user = userEvent.setup();
    vi.mocked(fetch).mockImplementation((input, init) =>
      init?.method === 'PUT'
        ? Promise.resolve(
            new Response(JSON.stringify({ title: 'Too many requests. Try again in 6 seconds.' }), { status: 429 }),
          )
        : api.fetch(input, init),
    );
    renderAt('/admin/flags');

    await user.click(within(await form('live-refresh')).getByRole('radio', { name: 'On' }));
    await save(user, 'live-refresh');

    expect(
      await within(await form('live-refresh')).findByText('Too many requests. Try again in 6 seconds.'),
    ).toBeTruthy();
    expect(within(await form('hide-completed')).queryByText('Too many requests. Try again in 6 seconds.')).toBeNull();
    expect(screen.getByRole('alert').textContent).toBe('');
  });

  it('says when the kill switch holds a flag off', async () => {
    Object.assign(api.flags[1] ?? {}, { forcedOff: true });
    renderAt('/admin/flags');

    expect(
      await screen.findByText('The kill switch in configuration holds this flag off, whatever is chosen here.'),
    ).toBeTruthy();
  });

  it('says when the flags cannot be loaded', async () => {
    vi.mocked(fetch).mockImplementation((input, init) =>
      String(input) === '/api/admin/flags'
        ? Promise.resolve(new Response('{}', { status: 503 }))
        : api.fetch(input, init),
    );
    renderAt('/admin/flags');

    expect(await screen.findByText('The flags could not be loaded.')).toBeTruthy();
  });

  it('is linked from the header for an admin', async () => {
    renderAt('/');

    expect(await screen.findByRole('link', { name: 'Flags' })).toHaveProperty('pathname', '/admin/flags');
  });
});

describe('the flags screen for a member', () => {
  afterEach(() => vi.unstubAllGlobals());

  it('is neither linked nor shown: the route goes back to the lists', async () => {
    vi.stubGlobal('fetch', vi.fn(fakeApi().fetch));
    const router = renderAt('/admin/flags');

    expect(await screen.findByRole('heading', { name: 'Lists' })).toBeTruthy();
    expect(router.state.location.pathname).toBe('/');
    expect(screen.queryByRole('link', { name: 'Flags' })).toBeNull();
  });
});
