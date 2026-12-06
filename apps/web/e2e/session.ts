import { join } from 'node:path';
import { expect, type Page } from '@playwright/test';

export const USERS = {
  member: { username: 'member', password: 'member', name: 'Max Member' },
  admin: { username: 'admin', password: 'admin', name: 'Ada Admin' },
} as const;
export type Role = keyof typeof USERS;

export const stateOf = (role: Role) => join(import.meta.dirname, '../../../.verify/e2e-auth', `${role}.json`);

export async function signIn(page: Page, role: Role) {
  const user = USERS[role];
  await page.locator('#username').fill(user.username);
  await page.locator('#password').fill(user.password);
  await page.locator('#kc-login').click();
  await expect(page.getByRole('heading', { name: 'Lists' })).toBeVisible();
  await expect(page.getByText(user.name)).toBeVisible();
}
