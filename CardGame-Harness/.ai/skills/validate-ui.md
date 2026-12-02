# validate-ui

Checklist de validação da interface Godot contra as decisões aprovadas DEC-UI-001 a DEC-UI-008.

## Pré-requisitos
Leia `docs/UI_DESIGN.md` e `docs/UI_INTERACTIONS.md` antes de executar esta validação.

## 1. Identidade visual (DEC-UI-001)
- [ ] Fundos escuros em todas as telas (paleta dark fantasy).
- [ ] Hierarquia visual: HP > Poder > estados > destaques > nome/habilidade > Battle Log.
- [ ] Diferenciação de nível (Base / Advanced / Legendary) por cor de indicador.
- [ ] Diferenciação de facção (Order / Destruction) por cor de borda.
- [ ] Todos os Design Tokens centralizados em `res://themes/main_theme.tres`; nenhuma cor hardcoded em scripts.
- [ ] Estilos consistentes entre CardView na mão e no tabuleiro.

## 2. Resolução (DEC-UI-002)
- [ ] Layout correto em 1920 × 1080.
- [ ] Layout correto em 1280 × 720 (nenhum texto cortado, nenhum componente sobreposto).
- [ ] Scaling configurado por `canvas_items` ou SubViewport; não por estiragem simples.

## 3. Interação por clique (DEC-UI-003)
- [ ] Toda ação de gameplay é enviada como `GameCommand`; nenhuma regra implementada na UI.
- [ ] Habilidade obrigatória com alvo válido não pode ser cancelada.
- [ ] `CommandResult.Fail` nunca altera estado visual da partida.
- [ ] Feedback de erro exibido brevemente sem bloquear a interface.

## 4. Perspectiva e coordenadas (DEC-UI-004)
- [ ] Perspectiva visual invertida para o jogador ativo após troca de turno.
- [ ] Transformação de coordenadas centralizada (nenhum componente individual inverte manualmente).
- [ ] Coordenadas do domínio (`BoardPosition`) permanecem inalteradas após transformação visual.

## 5. Hot Seat e privacidade (DEC-UI-005)
- [ ] HotSeatOverlay cobre a tela integralmente antes de revelar a mão do próximo jogador.
- [ ] Mão e DetailPanel do jogador anterior ocultados imediatamente ao encerrar turno.
- [ ] Cartas na mão do adversário exibem apenas o verso genérico.
- [ ] Escolha pendente do jogador não ativo ativa o HotSeatOverlay antes de exibir o painel.

## 6. Prévia obrigatória de fusão (DEC-UI-006)
- [ ] FusionPreview exibe Material 1, Material 2 e carta resultante completa antes da confirmação.
- [ ] Fusão incompatível: botão "Confirmar Fusão" desabilitado; mensagem de incompatibilidade visível.
- [ ] `FusionResolver.Validate` consultado sem mutar o estado.
- [ ] Cancelamento antes da confirmação não consome a ação de invocação/fusão.

## 7. Feedback visual (DEC-UI-007)
- [ ] Estados de borda distintos: normal / hover / selecionado / material / destino válido / alvo inimigo / atordoado / sem ação.
- [ ] Destinos válidos e alvos inimigos com borda pulsante.
- [ ] Sobreposição semi-transparente em unidades atordoadas.
- [ ] Battle Log registra invocação, fusão, movimento, ataque, dano, cura, atordoamento, encerramento de turno.
- [ ] Battle Log não revela cartas compradas/descartadas da mão adversária antes de serem públicas.

## 8. Fluxos de interação
Execute os fluxos de `docs/UI_INTERACTIONS.md` manualmente e confirme cada passo:
- [ ] Fluxo de seleção (seção 2).
- [ ] Fluxo de invocação (seção 3).
- [ ] Fluxo de fusão com prévia e destino (seção 4A–4E).
- [ ] Fluxo de fusão com carta pré-selecionada: selecionar carta → clicar "Fundir" → carta promovida a Mat1 → selecionar Mat2 → prévia obrigatória abre (DEC-UI-008).
- [ ] Fluxo de movimentação (seção 5).
- [ ] Fluxo de combate (seção 6).
- [ ] Fluxo de ataque direto (seção 7).
- [ ] Fluxo de escolhas pendentes, incluindo jogador não ativo (seção 8).
- [ ] Fluxo de passagem de turno Hot Seat (seção 9).
- [ ] Fluxo de encerramento e reinício (seção 10).
- [ ] Comportamentos de cancelamento (seção 11).

---

## 9. Registro e ciclo de vida de problemas encontrados

Ao identificar uma falha durante esta validação, registrar ou atualizar a entrada em `docs/KNOWN_ISSUES.md` antes de encerrar a sessão.

### 9.1 Ciclo de vida obrigatório

```
Reportado → Reproduzido → Em correção → Aguardando validação manual → Validado → Encerrado
                                                   ↑                       |
                                                Reaberto ←─────────────────┘ (se regredir)
```

### 9.2 Regras invioláveis

1. **Build verde e testes unitários aprovados não são evidência suficiente** para avançar bugs de UI, entrada do mouse, renderização ou interação com Godot além do status `Em correção`.
2. Após qualquer correção de UI, o status passa obrigatoriamente para `Aguardando validação manual` — nunca direto para `Validado` ou `Encerrado`.
3. Apenas o Game Designer pode confirmar explicitamente a transição para `Validado` ou `Encerrado`.
4. Se o problema persistir ou regredir após correção:
   - Status → `Reaberto`.
   - **Preservar o identificador KI-NNN original. Não criar novo KI.**
   - Documentar a tentativa anterior no campo `Histórico de correções` antes de prosseguir.

### 9.3 Checklist de registro por problema encontrado
- [ ] Entrada KI-NNN criada ou atualizada em `docs/KNOWN_ISSUES.md`.
- [ ] Status reflete a etapa real do ciclo de vida (não apenas `Reportado` após correção aplicada).
- [ ] Passos de reprodução suficientes para reprodução sem contexto adicional.
- [ ] Evidência registrada (screenshot, log, teste unitário ou observação direta com data).
- [ ] Critérios de aceitação explícitos para saída de `Aguardando validação manual`.
- [ ] Para `Reaberto`: tentativa anterior documentada em `Histórico de correções`.

---

## Resultado esperado
Todos os itens marcados. Falhas bloqueiam a etapa 07.

Nenhum problema de UI, input ou renderização pode ser marcado como `Validado` ou `Encerrado` sem confirmação explícita do Game Designer, independentemente do resultado do build ou dos testes unitários.
