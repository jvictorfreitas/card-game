# Release Checklist — v0.1.0-alpha (DEC-PT-006)

Critérios técnicos, funcionais e documentais para disponibilizar a primeira release experimental do MVP.
Cada item deve ter evidência real; não marque sem comprovação.
Aprovação final pelo Game Designer após todos os itens verificados.

---

## R01 — Código e build

- [ ] `dotnet build` exit 0, 0 erros, 0 warnings novos.
- [ ] `dotnet test` exit 0, todos os testes aprovados (baseline: 314 testes na etapa 07C; verificar contagem atual).
- [ ] Nenhum teste removido, ignorado ou enfraquecido sem justificativa e regra aprovada.
- [ ] `CardGame.Core` sem nenhuma dependência de Godot.
- [ ] `cards.json` e `decks.json` gerados pelo `CardGame.CatalogGenerator` e versionados no Git (DEC-CAT-001).
- [ ] Versão da release identificada como `v0.1.0-alpha` em project.godot e/ou Assembly.

## R02 — Regras do jogo

- [ ] Todos os critérios de ACCEPTANCE_CRITERIA.md verificados (testes ou evidência manual).
- [x] Decisão pendente de retaliação (KNOWN_ISSUES KI-001 / OPEN_DECISIONS §Pendentes) resolvida ou descoped explicitamente. — Resolvida: DEC-ABL-014 (2026-12-16).
- [ ] Nenhuma regra implementada diverge de GAME_RULES.md, FUSION_RULES.md ou ABILITIES.md sem decisão aprovada em OPEN_DECISIONS.md.
- [ ] KNOWN_ISSUES.md sem bugs `bloqueante` ou `crítico` abertos.

## R03 — UI e Godot

- [ ] Todos os incrementos 07A–07F concluídos (TASKS.md).
- [ ] Smoke test manual executado no Godot: fluxo completo de partida sem crash.
- [ ] Fluxos de UI_INTERACTIONS.md verificados: seleção, invocação, fusão (3 origens), movimento, ataque, ataque direto, escolha pendente, encerramento de turno, cancelamento.
- [ ] Design Tokens centralizados; nenhuma cor hardcoded fora de `UITheme.cs` / `main_theme.tres` (DEC-UI-001).
- [ ] Layout verificado em 1920 × 1080 e 1280 × 720 (DEC-UI-002).
- [ ] HotSeatOverlay cobre tela antes de revelar mão (DEC-UI-005).
- [ ] FusionPreview exibe os 3 componentes sem mutação de estado (DEC-UI-006).

## R04 — Simulações (DEC-PT-001)

- [ ] Rodada inicial de 1.000 partidas executada e exportada (JSON + CSV + Markdown).
- [ ] 25 combinações de políticas × 40 partidas cada executadas.
- [ ] Viés de iniciativa controlado (metade das partidas por combinação com cada lado como P1).
- [ ] Taxa de interrupção registrada e abaixo de 5% (ou exceções investigadas).
- [ ] Resultados versionados; execuções anteriores não sobrescritas.
- [ ] Relatório de analyze-balance gerado e revisado pelo Game Designer.

## R05 — Playtests humanos (DEC-PT-003)

- [ ] Mínimo de 25 partidas humanas completas executadas e registradas em PLAYTEST_PLAN.md.
- [ ] Grupos: 5 (validação funcional) + 10 (estratégica) + 10 (experiência).
- [ ] Todos os cenários SC-01 a SC-06 executados ao menos uma vez.
- [ ] KNOWN_ISSUES.md sem bugs `bloqueante` ou `crítico` abertos.
- [ ] Nenhuma proposta de balanceamento pendente sem decisão explícita do Game Designer.

## R06 — Balanceamento (DEC-PT-004)

- [ ] Todas as propostas de alteração submetidas, aprovadas ou rejeitadas explicitamente.
- [ ] Nenhuma alteração de regra, valor ou catálogo realizada sem aprovação documentada.
- [ ] Se alterações foram aprovadas: catálogo regenerado, testes de regressão aprovados, BALANCE_BASELINE.md atualizado.

## R07 — Documentação

- [ ] BALANCE_BASELINE.md reflete valores realmente aprovados e implementados, com referência correta às fontes autoritativas.
- [ ] OPEN_DECISIONS.md sem itens `Pendentes` que bloqueiem o MVP (ou decisão explícita de descope).
- [ ] KNOWN_ISSUES.md triado: sem itens `aguardando aprovação` não avaliados.
- [ ] TASKS.md marcado apenas com etapas comprovadamente concluídas.
- [ ] CONTEXT_MAP.md atualizado com etapa 08 e todos os novos documentos.
- [ ] Relatórios de simulação e análise versionados e preservados.

## R08 — Escopo MVP (DEC-PT-006)

Verificar que nenhum dos seguintes foi implementado sem autorização:
- [ ] Modo online ou multiplayer remoto.
- [ ] Bot adversário como funcionalidade do produto.
- [ ] Deck builder ou coleção persistente.
- [ ] Arte individual para as 432 definições.
- [ ] Áudio ou animações elaboradas.
- [ ] Persistência externa, login ou ranking.

---

*Checklist mantido pelo QA Engineer; aprovação final pelo Game Designer.*
*Release v0.1.0-alpha representa versão experimental, funcional e validada conforme os critérios acima.*
