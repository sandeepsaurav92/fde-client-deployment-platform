import { defineConfig } from 'vite';
import react from '@vitejs/plugin-react';

// Dev server proxies /api and /health to the ASP.NET Core backend.
export default defineConfig({
  // GitHub Pages serves the site under a repo sub-path (set via VITE_BASE
  // in the deploy workflow); local dev stays at /.
  base: process.env.VITE_BASE ?? '/',
  plugins: [react()],
  server: {
    port: 5173,
    proxy: {
      '/api': 'http://localhost:5000',
      '/health': 'http://localhost:5000',
    },
  },
});
