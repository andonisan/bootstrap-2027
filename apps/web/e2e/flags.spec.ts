import AxeBuilder from '@axe-core/playwright';
import { expect, type Page, test } from '@playwright/test';
import { stateOf } from './session';

// A flag's state is global: these tests run in the `flags` project, after every other test and one at a time
// (playwright.config.ts), and put live-refresh back as they found it.
test.use({ storageState: stateOf('admin') });

const form = (page: Page, key: string) => page.getByRole('form', { name: `Change ${key}` });

async function openFlags(page: Page) {
  await page.goto('/');
  await page.getByRole('navigation', { name: 'Main' }).getByRole('link', { name: 'Flags' }).click();
  await expect(page.getByRole('heading', { name: 'Feature flags' })).toBeVisible();
  await expect(page.getByText('Loading…')).toBeHidden();
}

async function save(page: Page, key: string, state: 'Off' | 'On') {
  await form(page, key).getByRole('radio', { name: state }).check();
  await page.getByRole('button', { name: `Save ${key}` }).click();
  await page
    .getByRole('dialog')
    .getByRole('button', { name: `Change ${key}` })
    .click();
  await expect(page.getByRole('status')).toHaveText(`Saved: ${key} is ${state === 'On' ? 'on for everyone' : 'off'}.`);
}

test('the flags screen has no WCAG 2.2 A or AA violations, in light and dark', async ({ page }) => {
  for (const colorScheme of ['light', 'dark'] as const) {
    await page.emulateMedia({ colorScheme });
    await openFlags(page);

    const results = await new AxeBuilder({ page })
      .withTags(['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa', 'wcag22aa'])
      .analyze();

    expect(results.violations, colorScheme).toEqual([]);
  }
});

test('an admin turns live-refresh on and off, and the API says so at once', async ({ page }) => {
  await openFlags(page);
  const wasOn = await form(page, 'live-refresh').getByRole('radio', { name: 'On' }).isChecked();
  const features = async () => (await (await page.request.get('/api/features')).json()) as string[];

  try {
    await save(page, 'live-refresh', wasOn ? 'Off' : 'On');
    expect((await features()).includes('live-refresh')).toBe(!wasOn);
  } finally {
    await save(page, 'live-refresh', wasOn ? 'On' : 'Off');
  }
  expect((await features()).includes('live-refresh')).toBe(wasOn);
});

test.describe('as a member', () => {
  test.use({ storageState: stateOf('member') });

  test('the screen is neither linked nor shown', async ({ page }) => {
    await page.goto('/admin/flags');

    await expect(page.getByRole('heading', { name: 'Lists' })).toBeVisible();
    await expect(page.getByRole('link', { name: 'Flags' })).toHaveCount(0);
  });
});
