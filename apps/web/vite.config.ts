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
    proxy: Object.fromEntries(
      ['/api', '/auth', '/signin-oidc'].map((path) => [path, { target: apiUrl, changeOrigin: false }]),
    ),
  },
  preview: { port, strictPort: true },
  test: {
    include: ['src/**/*.test.{ts,tsx}', 'lint/**/*.test.ts'],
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
