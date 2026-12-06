import { act, renderHook } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import { useDraft } from './draft';

describe('useDraft', () => {
  it('starts from what was stored for its key', () => {
    sessionStorage.setItem('draft:note', '"kept"');

    const { result } = renderHook(() => useDraft('note', ''));

    expect(result.current[0]).toBe('kept');
  });

  it('starts empty when what was stored cannot be read', () => {
    sessionStorage.setItem('draft:note', '{not json');

    const { result } = renderHook(() => useDraft('note', 'empty'));

    expect(result.current[0]).toBe('empty');
  });

  it('stores each change and forgets it when cleared', () => {
    const { result } = renderHook(() => useDraft('note', ''));

    act(() => result.current[1]('typed'));
    expect(sessionStorage.getItem('draft:note')).toBe('"typed"');

    act(() => result.current[2]());
    expect(result.current[0]).toBe('');
    expect(sessionStorage.getItem('draft:note')).toBeNull();
  });
});
