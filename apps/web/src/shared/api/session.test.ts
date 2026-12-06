import { QueryClient } from '@tanstack/react-query';
import { describe, expect, it, vi } from 'vitest';
import { ApiError } from './http';
import { onUnauthorized, sessionQuery, signInUrl } from './session';

const answer = (status: number, body: unknown) =>
  vi.fn(() => Promise.resolve(new Response(JSON.stringify(body), { status })));

describe('the session', () => {
  it('is who /auth/user says is signed in', async () => {
    vi.stubGlobal('fetch', answer(200, { name: 'Ada Admin', permissions: ['flags.manage'] }));

    const session = await new QueryClient().fetchQuery(sessionQuery());

    expect(session).toEqual({ name: 'Ada Admin', permissions: ['flags.manage'] });
  });

  it('is null when the server answers 401', async () => {
    vi.stubGlobal('fetch', answer(401, { title: 'Unauthorized' }));

    expect(await new QueryClient().fetchQuery(sessionQuery())).toBeNull();
  });

  it('fails when the server fails, so the router says so', async () => {
    vi.stubGlobal('fetch', answer(503, { title: 'Unavailable' }));

    await expect(new QueryClient().fetchQuery({ ...sessionQuery(), retry: false })).rejects.toMatchObject({
      status: 503,
    });
  });

  it('signs in again on a 401 and comes back to this page', () => {
    const go = vi.fn();
    window.history.pushState({}, '', '/lists/office?tab=open');

    onUnauthorized(new ApiError(401, 'Unauthorized'), go);

    expect(go).toHaveBeenCalledWith('/auth/login?returnUrl=%2Flists%2Foffice%3Ftab%3Dopen');
    window.history.pushState({}, '', '/');
  });

  it('leaves any other error to the page', () => {
    const go = vi.fn();

    onUnauthorized(new ApiError(403, 'Forbidden'), go);
    onUnauthorized(new Error('boom'), go);

    expect(go).not.toHaveBeenCalled();
  });

  it('builds the sign-in URL with the return path encoded', () => {
    expect(signInUrl('/a b')).toBe('/auth/login?returnUrl=%2Fa%20b');
  });
});
