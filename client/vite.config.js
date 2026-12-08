import { defineConfig } from 'vite'
import react from '@vitejs/plugin-react'

// The React dev server runs on http://localhost:5173.
// Requests to /api and /health are forwarded to the ASP.NET Core API,
// so the browser sees one address and we need no CORS setup.
export default defineConfig({
  plugins: [react()],
  server: {
    port: 5173,
    proxy: {
      '/api': 'http://localhost:5080',
      '/health': 'http://localhost:5080',
    },
  },
})
