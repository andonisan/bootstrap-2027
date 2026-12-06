import { defineConfig, devices } from '@playwright/test';
import { stateOf } from './e2e/session';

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
  projects: [
    { name: 'setup', testMatch: /auth\.setup\.ts/, use: { ...devices['Desktop Chrome'] } },
    {
      name: 'chromium',
      dependencies: ['setup'],
      testIgnore: /flags\.spec\.ts/,
      use: { ...devices['Desktop Chrome'], storageState: stateOf('member') },
    },
    {
      name: 'flags',
      dependencies: ['chromium'],
      testMatch: /flags\.spec\.ts/,
      fullyParallel: false,
      workers: 1,
      use: { ...devices['Desktop Chrome'], storageState: stateOf('admin') },
    },
  ],
});
