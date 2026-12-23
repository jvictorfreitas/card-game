# Balance Baseline — Sumário de Referência

> **Este documento é um sumário de leitura rápida, não uma segunda fonte de verdade.**
> Em caso de conflito, os documentos de domínio referenciados em cada seção prevalecem.
> Fonte autoritativa: GAME_RULES.md, FUSION_RULES.md, ABILITIES.md, CARD_CATALOG.md, GAME_DESIGN.md.
> **Não altere este arquivo sem decisão registrada em OPEN_DECISIONS.md e aprovação do Game Designer (G05, DEC-PT-004).**

---

## B01 — Pontos de Vida

| Parâmetro | Valor | Fonte autoritativa |
|---|---|---|
| HP inicial por jogador | 20 | GAME_RULES.md |

> GDD §1: "Balanceamento inicial 2/4/6/7 e 20 PV é hipótese de playtest, não resultado validado." (GAME_DESIGN.md)

---

## B02 — Poder das cartas

| Nível | Poder base | Fonte autoritativa |
|---|---|---|
| Base | 2 | CARD_CATALOG.md |
| Avançado | 4 | CARD_CATALOG.md |
| Especializado (Lendário mesmo arquétipo) | 6 | CARD_CATALOG.md |
| Híbrido (Lendário arquétipos distintos) | 7 | CARD_CATALOG.md |

---

## B03 — Deck

| Parâmetro | Valor | Fonte autoritativa |
|---|---|---|
| Tamanho do deck | 40 cartas | GAME_RULES.md, CARD_CATALOG.md |
| Cartas Base | 28 (14 definições × 2 cópias) | CARD_CATALOG.md |
| Cartas Avançadas | 12 (2 por arquétipo × 1 cópia) | CARD_CATALOG.md |
| Limite de cópias idênticas | 3 | GAME_RULES.md |
| Lendárias no deck inicial | 0 | GAME_RULES.md |
| Compra inicial | 5 cartas | GAME_RULES.md |

---

## B04 — Ações por turno

| Ação | Limite | Fonte autoritativa |
|---|---|---|
| Invocação OU Fusão | 1 (compartilham) | GAME_RULES.md |
| Movimento por unidade | 1 | GAME_RULES.md |
| Ataque por unidade | 1 | GAME_RULES.md |
| Retaliação | Ilimitada (não consome ação) | GAME_RULES.md |

---

## B05 — Habilidades (escala de poder)

| Habilidade | Nível Base | Avançado | Especializado | Fonte autoritativa |
|---|---|---|---|---|
| Mago — Atordoar (quantidade de alvos) | 1 | 1 | 2 | ABILITIES.md |
| Zumbi — Regenerar (poder restaurado) | 1 | 2 | 3 | ABILITIES.md |
| Fada — Curar (dano removido) | 1 | 2 | 3 | ABILITIES.md |
| Demônio — Descartar (cartas inimigas) | 1 | 2 | 3 | ABILITIES.md (DEC-ABL-015) |
| Atordoamento (duração) | Até fim do próximo turno do controlador do alvo | — | — | ABILITIES.md |

Habilidades híbridas (Lendários): valores fixos, sem escala de nível. Ver ABILITIES.md para lista completa.

---

## B06 — Dano e combate

| Parâmetro | Regra | Fonte autoritativa |
|---|---|---|
| Dano em combate | = Poder atual do atacante | GAME_RULES.md |
| Dano simultâneo | Capturar poderes antes de aplicar | GAME_RULES.md |
| Excesso bilateral | max(0, dano recebido − poder atual) → HP do jogador | GAME_RULES.md |
| Dano de habilidade fora de combate | Não produz excesso | GAME_RULES.md |
| Destruição | Poder ≤ 0 (salvo Regenerar e equivalentes) | GAME_RULES.md |

---

## B07 — Catálogo

| Parâmetro | Valor | Fonte autoritativa |
|---|---|---|
| Total de definições | 432 | CARD_CATALOG.md |
| Base | 48 | CARD_CATALOG.md |
| Avançadas | 48 | CARD_CATALOG.md |
| Especializadas | 96 | CARD_CATALOG.md |
| Híbridas | 240 | CARD_CATALOG.md |
| Receitas totais | 1608 por definição | CARD_CATALOG.md |
| Arquétipos | 6 (Guerreiro, Mago, Dragão, Zumbi, Fada, Demônio) | CARD_CATALOG.md |
| Elementos | 4 (Fogo, Água, Terra, Ar) | CARD_CATALOG.md |
| Facções | 2 (Ordem, Destruição) | CARD_CATALOG.md |

---

## Histórico de alterações

| Data | Parâmetro | Anterior | Novo | Decisão aprovada |
|---|---|---|---|---|
| 2026-12-23 | Fusão Base+Base | mesmo arquétipo e elemento (1368 receitas) | mesmo elemento, arquétipos podem diferir com escolha do resultado (1608 receitas) | DEC-FUS-006 — Poder e ritmo serão reavaliados depois, por decisão do Game Designer |
