import { describe, expect, it, vi } from 'vitest';
import { ApiError, http } from './http';

describe('http', () => {
  it('sends JSON and reads JSON', async () => {
    const fetch = vi.fn(() => Promise.resolve(new Response('{"id":"1"}', { status: 201 })));
    vi.stubGlobal('fetch', fetch);

    const result = await http<{ id: string }>('/api/lists', { method: 'POST', body: { name: 'Home' } });

    expect(result).toEqual({ id: '1' });
    expect(fetch).toHaveBeenCalledWith('/api/lists', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: '{"name":"Home"}',
      signal: expect.any(AbortSignal),
    });
  });

  it('turns a problem into an ApiError whose message is the first field error', async () => {
    const problem = { title: 'Invalid', errors: { Name: ['Required'] } };
    vi.stubGlobal(
      'fetch',
      vi.fn(() => Promise.resolve(new Response(JSON.stringify(problem), { status: 400 }))),
    );

    const error = await http('/api/lists').catch((caught: unknown) => caught);

    expect(error).toBeInstanceOf(ApiError);
    expect(error).toMatchObject({ status: 400, message: 'Required', errors: { Name: ['Required'] } });
  });

  it('uses the problem title when there are no field errors', async () => {
    vi.stubGlobal(
      'fetch',
      vi.fn(() => Promise.resolve(new Response('{"title":"List is full"}', { status: 422 }))),
    );

    await expect(http('/api/lists')).rejects.toMatchObject({ status: 422, message: 'List is full' });
  });

  it('falls back to the status text when the body is not a problem', async () => {
    vi.stubGlobal(
      'fetch',
      vi.fn(() => Promise.resolve(new Response('oops', { status: 502, statusText: 'Bad Gateway' }))),
    );

    await expect(http('/api/lists')).rejects.toMatchObject({ status: 502, message: 'Bad Gateway' });
  });

  it('gives up after the request timeout with an ApiError', async () => {
    vi.stubGlobal(
      'fetch',
      vi.fn(() => Promise.reject(new DOMException('signal timed out', 'TimeoutError'))),
    );

    await expect(http('/api/lists')).rejects.toMatchObject({
      status: 0,
      message: 'The server did not answer in time.',
    });
  });

  it('turns a network failure into an ApiError', async () => {
    vi.stubGlobal(
      'fetch',
      vi.fn(() => Promise.reject(new TypeError('Failed to fetch'))),
    );

    const error = await http('/api/lists').catch((caught: unknown) => caught);

    expect(error).toBeInstanceOf(ApiError);
    expect(error).toMatchObject({ status: 0, message: 'The server could not be reached.' });
  });

  it('tells an abort that is not the timeout from the timeout', async () => {
    vi.stubGlobal(
      'fetch',
      vi.fn(() => Promise.reject(new DOMException('aborted', 'AbortError'))),
    );

    await expect(http('/api/lists')).rejects.toMatchObject({ status: 0, message: 'The server could not be reached.' });
  });
});
