# Mapa de contexto
Sempre: AGENTS.md, TASKS.md, guardrails, coding-standards, implement-feature, run-tests, DEFINITION_OF_DONE, ARCHITECTURE, OPEN_DECISIONS. Para cada etapa, leia seu prompt e ACCEPTANCE_CRITERIA; consulte GAME_DESIGN e MVP_SCOPE para escopo. Carregue os demais conforme tabela (todos em docs/).

| Etapa | Documentos de domínio | Skill adicional |
|---|---|---|
| 00 bootstrap | MVP_SCOPE | — |
| 01 game-core | GAME_RULES, FUSION_RULES, ABILITIES, CARD_CATALOG | — |
| 02 turn-system | GAME_RULES, CARD_CATALOG, FUSION_RULES | — |
| 03 fusion-system | FUSION_RULES, GAME_RULES, CARD_CATALOG, ABILITIES | validate-fusion |
| 04 combat-system | GAME_RULES, ABILITIES | — |
| 05 ability-system | ABILITIES, GAME_RULES, FUSION_RULES | implement-ability, validate-ability-interactions |
| 06 card-catalog | CARD_CATALOG, FUSION_RULES, ABILITIES | create-card, validate-ability-interactions |
| 07 godot-ui | GAME_RULES, ABILITIES, FUSION_RULES, MVP_SCOPE, UI_DESIGN, UI_INTERACTIONS | create-scene, validate-ui, validate-ability-interactions, validate-gameplay-integration |
| 08 playtest | todos os docs de domínio + PLAYTEST_PLAN, BALANCE_BASELINE, KNOWN_ISSUES, RELEASE_CHECKLIST, UI_DESIGN, UI_INTERACTIONS | run-playtest, analyze-balance, validate-ui, validate-ability-interactions, validate-gameplay-integration |
| 09 fusion-atlas | FUSION_RULES, CARD_CATALOG, ABILITIES, UI_DESIGN, UI_INTERACTIONS, KNOWN_ISSUES | validate-fusion (09A/09B), create-scene e validate-ui (09C/09D) |

Transversal: qualquer tarefa, em qualquer etapa, que altere ou dependa da integração entre Godot UI e Game Core (SelectionController, GameScene, componentes que emitem `GameCommand` ou reagem a `GameEvent`, ou mudanças no Core que afetem esse contrato) carrega também a skill validate-gameplay-integration, com UI_INTERACTIONS e KNOWN_ISSUES.

Leia outros arquivos somente quando houver dependência concreta. Não copie todo o GDD para o prompt; cite caminhos e seções. Se o contexto for truncado, releia regras relevantes antes de editar.
