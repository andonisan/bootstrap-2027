import { join } from 'node:path';
import { expect, type Page } from '@playwright/test';

// The test users of the development realm (src/Bootstrap.AppHost/Realms/bootstrap.json): test-only passwords that exist
// nowhere but in the Keycloak the AppHost starts.
export const USERS = {
  member: { username: 'member', password: 'member', name: 'Max Member' },
  admin: { username: 'admin', password: 'admin', name: 'Ada Admin' },
} as const;
export type Role = keyof typeof USERS;

/** Where auth.setup.ts leaves each role's cookies, outside the repository's tracked files. */
export const stateOf = (role: Role) => join(import.meta.dirname, '../../../.verify/e2e-auth', `${role}.json`);

/** Fills Keycloak's own form, as a person would, and waits to be back on the lists. */
export async function signIn(page: Page, role: Role) {
  const user = USERS[role];
  await page.locator('#username').fill(user.username);
  await page.locator('#password').fill(user.password);
  await page.locator('#kc-login').click();
  await expect(page.getByRole('heading', { name: 'Lists' })).toBeVisible();
  await expect(page.getByText(user.name)).toBeVisible();
}
