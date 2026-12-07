import { defineConfig } from 'vite';
import react from '@vitejs/plugin-react';
import tailwindcss from '@tailwindcss/vite';

export default defineConfig({
  plugins: [react(), tailwindcss()],
  base: './',
  server: {
    port: 5179,
    strictPort: true,
    hmr: true,
  },
  build: {
    outDir: '../backend/wwwroot',
    emptyOutDir: true,
    sourcemap: false,
  },
});
