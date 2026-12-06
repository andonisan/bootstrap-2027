import { fileURLToPath } from 'node:url';
import tailwindcss from '@tailwindcss/vite';
import react from '@vitejs/plugin-react';
import { defineConfig } from 'vitest/config';

const apiUrl = process.env.API_URL ?? 'http://localhost:5280';
const port = Number(process.env.PORT ?? 5173);

export default defineConfig({
  plugins: [react(), tailwindcss()],
  resolve: { alias: { '@': fileURLToPath(new URL('./src', import.meta.url)) } },
  server: {
    port,
    strictPort: true,
    // One origin for the browser: the API, the session's endpoints and the sign-in callbacks all go through here, so the
    // session cookie is this origin's. The Host header stays the browser's, which the API uses for Keycloak's redirect_uri.
    proxy: Object.fromEntries(
      ['/api', '/auth', '/signin-oidc'].map((path) => [path, { target: apiUrl, changeOrigin: false }]),
    ),
  },
  test: {
    include: ['src/**/*.test.{ts,tsx}'],
    environment: 'jsdom',
    setupFiles: ['./src/shared/testing/setup.ts'],
    restoreMocks: true,
    coverage: {
      provider: 'v8',
      include: ['src/**/*.{ts,tsx}'],
      exclude: ['src/**/*.test.{ts,tsx}', 'src/shared/testing/**', 'src/app/main.tsx'],
      reporter: ['text-summary', 'cobertura'],
    },
  },
});
