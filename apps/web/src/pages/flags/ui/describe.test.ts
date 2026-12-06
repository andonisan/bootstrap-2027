import { describe, expect, it } from 'vitest';
import { describeState, lines } from './describe';

const nobody = { roles: [], users: [], percentage: 0 };

describe('describeState', () => {
  it('says off and on for everyone', () => {
    expect(describeState('Off', nobody)).toBe('off');
    expect(describeState(null, nobody)).toBe('off');
    expect(describeState('On', nobody)).toBe('on for everyone');
  });

  it('names the roles, counts the users and gives the share of the rest', () => {
    expect(describeState('Selected', { roles: ['admin'], users: [], percentage: 0 })).toBe('on for admin');
    expect(describeState('Selected', { roles: [], users: ['u1'], percentage: 0 })).toBe('on for 1 user');
    expect(describeState('Selected', { roles: [], users: [], percentage: 25 })).toBe('on for 25% of everyone else');
    expect(describeState('Selected', { roles: ['admin', 'member'], users: ['u1', 'u2'], percentage: 10 })).toBe(
      'on for admin, member, 2 users and 10% of everyone else',
    );
  });
});

describe('lines', () => {
  it('keeps one id per line, trimmed, without blank lines', () => {
    expect(lines(' a \r\n\nb\n  \n')).toEqual(['a', 'b']);
    expect(lines('')).toEqual([]);
  });
});
