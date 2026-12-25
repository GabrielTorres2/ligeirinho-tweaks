import react from '@vitejs/plugin-react'
import { defineConfig } from 'vite'

export default defineConfig({ plugins: [react()], build: { target: 'esnext', chunkSizeWarningLimit: 2000 }, server: { port: 5199, strictPort: true } })
