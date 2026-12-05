import AxeBuilder from '@axe-core/playwright';
import { expect, test } from '@playwright/test';

test('the lists page has no WCAG 2.2 A or AA violations, in light and dark', async ({ page }) => {
  for (const colorScheme of ['light', 'dark'] as const) {
    await page.emulateMedia({ colorScheme });
    await page.goto('/');
    await expect(page.getByRole('heading', { name: 'Lists' })).toBeVisible();
    await expect(page.getByText('Loading…')).toBeHidden();

    const results = await new AxeBuilder({ page })
      .withTags(['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa', 'wcag22aa'])
      .analyze();

    expect(results.violations, colorScheme).toEqual([]);
  }
});
