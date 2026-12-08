import react from '@vitejs/plugin-react'
import { defineConfig } from 'vitest/config'

export default defineConfig({
  plugins: [react()],
  server: {
    proxy: {
      // The dev server passes /api to the .NET API, so the browser sees one origin and needs no CORS.
      '/api': {
        target: 'http://localhost:5261',
        // MOCK sign-in: adds a fixed person to every request. The real app sends the sign-in
        // token from the identity provider instead, and these headers are ignored outside Development.
        headers: { 'X-Mock-User': 'rita@example.com', 'X-Mock-Team': 'pricing-tools' },
      },
    },
  },
  test: {
    environment: 'jsdom',
    setupFiles: ['./src/test/setup.ts'],
  },
})
