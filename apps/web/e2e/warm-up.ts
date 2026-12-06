import { chromium, type FullConfig } from '@playwright/test';
import { USERS } from './session';

export default async function warmUp(config: FullConfig) {
  const baseURL = config.projects[0]?.use.baseURL ?? '/';
  const until = Date.now() + 180_000;
  const browser = await chromium.launch();
  try {
    const page = await browser.newPage();
    for (;;) {
      try {
        await page.goto(baseURL, { timeout: 60_000 });
        const lists = page.getByRole('heading', { name: 'Lists' });
        await page.locator('#username').or(lists).waitFor({ timeout: 60_000 });
        if (await page.locator('#username').isVisible()) {
          await page.locator('#username').fill(USERS.member.username);
          await page.locator('#password').fill(USERS.member.password);
          await page.locator('#kc-login').click();
        }
        await lists.waitFor({ timeout: 60_000 });
        await page.waitForLoadState('networkidle');
        return;
      } catch (error) {
        if (Date.now() > until) throw error;
        console.log(`warm-up: ${baseURL} not ready yet (${(error as Error).message.split('\n')[0]})`);
      }
    }
  } finally {
    await browser.close();
  }
}
