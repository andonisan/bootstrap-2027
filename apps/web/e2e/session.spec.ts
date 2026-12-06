import { expect, test } from '@playwright/test';
import { signIn, stateOf } from './session';

test.describe('without a session', () => {
  test.use({ storageState: { cookies: [], origins: [] } });

  test('a page asks to sign in, comes back to itself, and signing out ends the session', async ({ page }) => {
    await page.goto('/?from=e2e');
    await expect(page.locator('#username')).toBeVisible();

    await signIn(page, 'member');
    expect(new URL(page.url()).search).toBe('?from=e2e');
    const cookie = (await page.context().cookies()).find((candidate) => candidate.name === '__Host-bootstrap');
    expect(cookie).toMatchObject({ httpOnly: true, secure: true, sameSite: 'Strict' });
    expect(await page.evaluate(() => document.cookie)).not.toContain('__Host-bootstrap');

    await page.getByRole('button', { name: 'Sign out' }).click();

    await expect(page.locator('#username')).toBeVisible();
    expect((await page.request.get('/api/lists')).status()).toBe(401);
  });
});

test.describe('as an administrator', () => {
  test.use({ storageState: stateOf('admin') });

  test('the header names the administrator, who may read the flag catalog', async ({ page }) => {
    await page.goto('/');

    await expect(page.getByText('Ada Admin')).toBeVisible();
    expect((await page.request.get('/api/admin/flags')).status()).toBe(200);
  });
});

test('a member may not read the flag catalog', async ({ page }) => {
  await page.goto('/');

  await expect(page.getByText('Max Member')).toBeVisible();
  expect((await page.request.get('/api/admin/flags')).status()).toBe(403);
});
