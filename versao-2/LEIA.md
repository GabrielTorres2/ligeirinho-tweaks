# Cena 3D (guardada para a versão 2)

PC, mouse, switch em corte, monitores e notebook modelados por código, reagindo aos sensores reais.
Saiu do app em 25/12/2026 para dar prioridade a otimização e limpeza.

Para religar: mover `cena3d` para `web/src/cena` e instalar
`three@0.187 @react-three/fiber@9.8 @react-three/drei@10.7 @types/three@0.187`.
Falta: `regras.ts` precisa voltar a exportar `ventoinhasGpu` e `placaCurta`, e o estado `aberto`, `peca`, `parteMouse` e `tecla`.
