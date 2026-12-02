# Plano de Playtest — Etapa 08

## Objetivos

1. Verificar que todas as regras aprovadas (GAME_RULES, FUSION_RULES, ABILITIES) são jogáveis sem bloqueios.
2. Coletar métricas iniciais de duração, taxa de fusão, distribuição de vitórias e eficiência de habilidades.
3. Identificar bugs de integração UI ↔ Core não cobertos por testes unitários.
4. Registrar hipóteses de balanceamento para análise posterior (analyze-balance).
5. Preparar evidências para a release v0.1.0-alpha (DEC-PT-006).

---

## Simulações Automatizadas (DEC-PT-001)

### Configuração inicial

- **Quantidade:** 1.000 partidas na rodada inicial.
- **Combinações:** 25 combinações ordenadas de políticas × 40 partidas por combinação.
- **Políticas disponíveis (DEC-PT-002):** Random, Aggressive, FusionFocused, Defensive, Balanced.
- **Combinações:** todas as 25 pares ordenados (P1, P2) das 5 políticas.
- **Seeds:** registradas antes da execução; distribuídas de forma que cada combinação use seeds distintas e reproduzíveis.

### Controle de vieses

- Metade das 40 partidas de cada combinação com P1 usando a política A, metade com P1 usando a política B (controle de iniciativa).
- Verificar distribuição equilibrada de facções entre P1 e P2.
- Registrar posição de sorteio (primeiro jogador) para controle de vantagem de iniciativa.

### Regras da simulação

- Utilizar exclusivamente o Game Core real, o catálogo JSON aprovado e os decks iniciais aprovados.
- Não alterar regras de gameplay para facilitar a simulação.
- Limites de execução (turno máximo, timeout) pertencem exclusivamente à ferramenta; não modificam as regras de encerramento do jogo.
- Partidas interrompidas (exceção, timeout, stall) **não** são classificadas como empates — registrar separadamente com causa.
- Todas as políticas devem resolver escolhas pendentes obrigatórias (DEC-ABL-003).

### Exportação (DEC-PT-005)

- JSON: configuração completa + resultados estruturados por partida + dados para reprodução.
- CSV: tabela de partidas (uma linha por partida, colunas = campos de run-playtest §4).
- Markdown: resumo interpretativo com métricas agregadas e limitações.
- Nomear: `results_<run_id>_<data>.{json,csv,md}`.
- Não sobrescrever execuções anteriores.

---

## Playtests Humanos (DEC-PT-003)

### Rodada inicial

**25 partidas humanas**, organizadas em três grupos:

| Grupo | Quantidade | Foco |
|---|---|---|
| Validação funcional | 5 | Verificar que todos os fluxos da UI funcionam sem crash |
| Avaliação estratégica | 10 | Avaliar profundidade tática, eficiência das fusões e combate |
| Avaliação da experiência | 10 | Diversão, clareza de regras e sensação de equilíbrio |

### Cenários obrigatórios (mínimo 1 execução cada)

| ID | Cenário | Objetivo |
|---|---|---|
| SC-01 | Partida padrão — decks espelhados, seed aleatório | Verificar fluxo completo |
| SC-02 | Exploração de fusão — realizar ≥3 fusões | Verificar os 3 caminhos de fusão |
| SC-03 | Pressão de habilidades — usar ≥4 habilidades distintas | Verificar interações OnEnter e trigger |
| SC-04 | Ataque direto — atingir ≥2 ataques diretos na partida | Verificar lógica de proteção e Provocar |
| SC-05 | Escolha pendente — ativar habilidade obrigatória com alvo | Verificar bloqueio DEC-ABL-003 |
| SC-06 | Empate — forçar derrota simultânea por excesso bilateral | Verificar resolução de empate |

### Formato de Registro de Partidas Humanas

```
ID da partida: <HM-NNN>
Data: <AAAA-MM-DD>
Versão do jogo: <ex.: v0.1.0-alpha>
Versão do catálogo: <catalogVersion>
Grupo: <validação_funcional | avaliação_estratégica | avaliação_experiência>
Cenário(s): <SC-XX ou descrição livre>
Jogador inicial: <P1 | P2>
Facção P1 / P2: <Ordem | Destruição>
Resultado: <P1 venceu | P2 venceu | empate | interrompida>
Condição de encerramento: <vida_zero | deck_vazio | empate_simultâneo | interrompida>
Turnos: <N>
Duração (min): <N>
Fusões realizadas: <N> (<Base+Base: N, Avançado+Base: N, Avançado+Avançado: N>)
Bugs identificados: <lista de IDs KI-NNN ou "nenhum">
Clareza das regras (1–5): <nota>
Diversão (1–5): <nota>
Profundidade estratégica (1–5): <nota>
Sensação de equilíbrio (1–5): <nota>
Relevância das fusões (1–5): <nota>
Observações: <comportamentos relevantes, estratégias, sugestões>
Evidências: <caminho de screenshot / transcrição do Battle Log>
```

### Restrições

- Não inventar resultados (DEC-PT-003).
- Não classificar partidas simuladas como playtests humanos.
- Não declarar os playtests concluídos sem evidências ou confirmação do Game Designer.

---

## Critérios de Suficiência

| Critério | Mínimo |
|---|---|
| Partidas automatizadas (rodada inicial) | 1.000 |
| Partidas humanas (rodada inicial) | 25 |
| Cenários SC-01 a SC-06 executados | ≥1 cada |
| Partidas por facção como iniciador (controle de P1) | ≥5 |
| Partidas por combinação de políticas (simulação) | 40 |
| Sessões antes de qualquer proposta de balanceamento | 10 (humanas) |

---

## Métricas Alvo (referência — não são critérios de aprovação)

Valores a serem comparados após coleta. Referências em BALANCE_BASELINE.md.

| Métrica | Referência esperada |
|---|---|
| Duração de partida (humanos) | 8–16 turnos |
| Taxa de vitória do primeiro jogador | 45–55% |
| Partidas com ≥1 fusão realizada | >60% |
| Partidas encerradas por vida a zero | >90% |
| Taxa de empate | <10% |
| Taxa de interrupção (simulações) | <5% |

---

## Procedimento de Execução

Seguir `.ai/skills/run-playtest.md` integralmente.

---

## Relatório Final

Ao concluir o mínimo de sessões, executar `analyze-balance` e produzir relatório conforme
`.ai/skills/analyze-balance.md §12`. Submeter ao Game Designer antes de qualquer proposta de mudança.

---

## Registro de Execuções

*(A ser preenchido durante a etapa 08.)*

### Simulações

| Run ID | Data | Políticas | Partidas solicitadas | Concluídas | Interrompidas | Arquivos |
|---|---|---|---|---|---|---|
| — | — | — | — | — | — | — |

### Partidas Humanas

*(Registros individuais no formato acima — a ser preenchido durante a etapa 08.)*
