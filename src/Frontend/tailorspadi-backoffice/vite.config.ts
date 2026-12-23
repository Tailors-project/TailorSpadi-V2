import { defineConfig } from 'vite';
import react from '@vitejs/plugin-react';

export default defineConfig(({ command }) => ({
  plugins: [react()],
  publicDir: '../tailorspadi-shared/public',
  base: command === 'build' ? '/backoffice-assets/' : '/',
  server: {
    proxy: {
      '/api': { target: 'http://localhost:5080', changeOrigin: false },
    },
  },
}));
