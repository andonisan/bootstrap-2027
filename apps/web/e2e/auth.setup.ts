import { test as setup } from '@playwright/test';
import { type Role, signIn, stateOf } from './session';

// One session per role, signed in through Keycloak once; the other projects start from it.
for (const role of ['member', 'admin'] as const satisfies Role[]) {
  setup(`signs in as ${role}`, async ({ page }) => {
    await page.goto('/');
    await signIn(page, role);
    await page.context().storageState({ path: stateOf(role) });
  });
}
