import { defineConfig, devices } from '@playwright/test';
import { stateOf } from './e2e/session';

// The tests run against the app that Aspire started. `scripts/verify.mjs --step e2e` starts it
// and passes the web URL; to run them by hand, start it with `aspire start` and set E2E_BASE_URL.
const baseURL = process.env.E2E_BASE_URL;
if (!baseURL) throw new Error('E2E_BASE_URL is not set: start the app with `aspire start` and pass the web URL');

export default defineConfig({
  testDir: './e2e',
  globalSetup: './e2e/warm-up.ts',
  forbidOnly: true,
  retries: 0,
  reporter: [['list']],
  outputDir: '../../.verify/e2e',
  use: { baseURL, trace: 'retain-on-failure' },
  // The setup project signs in once per role through Keycloak (e2e/auth.setup.ts); every test starts as the member.
  projects: [
    { name: 'setup', testMatch: /auth\.setup\.ts/, use: { ...devices['Desktop Chrome'] } },
    {
      name: 'chromium',
      dependencies: ['setup'],
      use: { ...devices['Desktop Chrome'], storageState: stateOf('member') },
    },
  ],
});
