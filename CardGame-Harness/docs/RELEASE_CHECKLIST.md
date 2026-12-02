# Release Checklist — MVP

Use este checklist antes de considerar o MVP concluído.
Cada item deve ter evidência real; não marque sem comprovação.

---

## R01 — Código e build

- [ ] `dotnet build` exit 0, 0 erros, 0 warnings novos.
- [ ] `dotnet test` exit 0, todos os testes aprovados (baseline: 314 testes na etapa 07C).
- [ ] Nenhum teste removido, ignorado ou enfraquecido sem justificativa e regra aprovada.
- [ ] `CardGame.Core` sem nenhuma dependência de Godot.
- [ ] `cards.json` e `decks.json` gerados pelo `CardGame.CatalogGenerator` e versionados no Git (DEC-CAT-001).

## R02 — Regras do jogo

- [ ] Todos os critérios de ACCEPTANCE_CRITERIA.md verificados (testes ou evidência manual).
- [ ] Decisão pendente de retaliação (KNOWN_ISSUES KI-001 / OPEN_DECISIONS §Pendentes) resolvida ou descoped explicitamente.
- [ ] Nenhuma regra implementada diverge de GAME_RULES.md, FUSION_RULES.md ou ABILITIES.md sem decisão aprovada em OPEN_DECISIONS.md.

## R03 — UI e Godot

- [ ] Todos os incrementos 07A–07F concluídos (TASKS.md).
- [ ] Smoke test manual executado no Godot: fluxo completo de partida sem crash.
- [ ] Fluxos de UI_INTERACTIONS.md verificados: seleção, invocação, fusão (3 origens), movimento, ataque, ataque direto, escolha pendente, encerramento de turno, cancelamento.
- [ ] Design Tokens centralizados; nenhuma cor hardcoded fora de `UITheme.cs` / `main_theme.tres` (DEC-UI-001).
- [ ] Layout verificado em 1920 × 1080 e 1280 × 720 (DEC-UI-002).
- [ ] HotSeatOverlay cobre tela antes de revelar mão (DEC-UI-005).
- [ ] FusionPreview exibe os 3 componentes sem mutação de estado (DEC-UI-006).

## R04 — Playtest

- [ ] Mínimo de 10 sessões completas executadas e registradas em PLAYTEST_PLAN.md.
- [ ] Todos os cenários SC-01 a SC-06 executados ao menos uma vez.
- [ ] KNOWN_ISSUES.md sem bugs abertos de classificação "bug" com evidência confirmada.
- [ ] Relatório de analyze-balance produzido e revisado pelo Game Designer.
- [ ] Nenhuma proposta de balanceamento pendente sem decisão explícita.

## R05 — Documentação

- [ ] BALANCE_BASELINE.md reflete valores realmente aprovados e implementados.
- [ ] OPEN_DECISIONS.md sem itens "Pendentes" que bloqueiem o MVP (ou decisão explícita de descope).
- [ ] KNOWN_ISSUES.md sem itens "aguardando aprovação" não triados.
- [ ] TASKS.md marcado apenas com etapas comprovadamente concluídas.
- [ ] CONTEXT_MAP.md atualizado com etapa 08 e todos os novos documentos.

## R06 — Escopo MVP

Verificar que nenhum dos seguintes foi implementado sem autorização:
- [ ] Modo online ou multiplayer remoto.
- [ ] Bot adversário.
- [ ] Deck builder ou coleção persistente.
- [ ] Arte individual para as 432 definições.
- [ ] Áudio ou animações elaboradas.
- [ ] Persistência externa, login ou ranking.

---

*Checklist mantido pelo QA Engineer; aprovação final pelo Game Designer.*
