const D: Record<string, string> = {
  aparencia: 'M12 5a7 7 0 1 0 0 14zM12 5a7 7 0 0 1 0 14', seguir: 'M9.5 5.5 16 12l-6.5 6.5', minimizar: 'M6.5 12h11', maximizar: 'M7 7h10v10H7z', fechar: 'm7 7 10 10m0-10L7 17',
}
export const Icone = ({ nome }: { nome: string }) => (
  <svg viewBox="0 0 24 24" width="24" height="24" fill="none" stroke="currentColor" strokeWidth="1.7" strokeLinecap="round" strokeLinejoin="round" aria-hidden><path d={D[nome]} /></svg>
)
