import { createRoot } from 'react-dom/client'
import '@fontsource-variable/outfit/wght.css'
import './estilo.css'
import App from './App.tsx'
import { conectar } from './estado.ts'

conectar()
createRoot(document.getElementById('app')!).render(<App />)
