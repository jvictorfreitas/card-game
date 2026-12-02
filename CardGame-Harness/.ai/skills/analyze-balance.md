# analyze-balance — Procedimento de Análise de Balanceamento

Complementa run-playtest. Produz análise fundamentada; não autoriza mudanças.

## 1 — Pré-condições

- Mínimo de sessões definido em PLAYTEST_PLAN.md §Critérios de Suficiência atingido.
- Dados coletados em formato padronizado (run-playtest §4).
- BALANCE_BASELINE.md carregado como referência de valores aprovados.
- Versão do catálogo e commit git registrados para cada conjunto de dados comparado.

## 2 — Análise de taxas de vitória

Calcular por conjunto de partidas:

| Métrica | Definição |
|---|---|
| Taxa de vitória P1 (primeiro jogador) | vitórias_P1 / partidas_concluídas |
| Taxa de vitória por facção | vitórias_por_facção / partidas_por_facção |
| Taxa de vitória por política | vitórias_por_política / partidas_por_política |
| Taxa de empate | empates / partidas_concluídas |
| Taxa de interrupção | interrompidas / total_solicitadas |

## 3 — Avaliação da vantagem de iniciativa

- Calcular taxa de vitória do primeiro jogador sobre a amostra completa.
- Estratificar por facção e política para identificar interações.
- Alertar se taxa de vitória do primeiro jogador ultrapassar 60% (ver PLAYTEST_PLAN.md §Métricas Alvo).

## 4 — Comparação entre políticas (DEC-PT-002)

- Calcular taxa de vitória de cada política contra cada outra (matriz 5×5 para Random, Aggressive, FusionFocused, Defensive, Balanced).
- Verificar dominância: alguma política vence ≥70% das partidas contra todas as outras?
- Controlar viés de iniciativa: comparar P1 vs. P2 dentro de cada combinação.

## 5 — Avaliação da duração das partidas

- Duração média (turnos) por combinação de políticas.
- Identificar partidas anormalmente curtas (<4 turnos) ou longas (>30 turnos).
- Referência: 8–16 turnos (PLAYTEST_PLAN.md §Métricas Alvo).

## 6 — Avaliação da frequência e eficiência das fusões

- Taxa de fusão por partida (fusões / partidas).
- Distribuição por caminho: Base+Base, Avançado+Base, Avançado+Avançado.
- Partidas em que ≥1 fusão foi realizada / total (referência: >60%).
- Correlação entre fusões e resultado: vencedor realizou mais fusões?

## 7 — Avaliação da utilização de arquétipos e habilidades

- Cartas por arquétipo invocadas / total de invocações.
- Habilidades ativadas por tipo / total de ativações.
- Definições que nunca entram em campo em toda a amostra (subutilização).
- Lendárias obtidas e sua taxa de impacto (destruições causadas, turnos em campo).

## 8 — Identificação de vieses

Verificar:
- Assimetria de facção: diferença >10% nas taxas de vitória entre Ordem e Destruição.
- Dominância de arquétipo: algum arquétipo em >80% das estratégias vencedoras?
- Viés de posição: alguma posição de tabuleiro concentra unidades vencedoras?
- Viés de iniciativa: primeiro jogador com vantagem relevante (>60%).
- Correlação política × facção: política X favorece desproporcionalmente facção Y?

## 9 — Avaliação das limitações amostrais

Registrar sempre:
- Tamanho da amostra e variância das métricas principais.
- Ausência de jogadores humanos nas simulações.
- Políticas são simplificações; não representam estratégias humanas.
- Seeds controlados podem não representar distribuição aleatória real.
- Partidas interrompidas excluídas das taxas devem ser mencionadas.

## 10 — Formulação de hipóteses (DEC-PT-004)

Cada hipótese deve conter:

```
Hipótese: <afirmação mensurável>
Evidências: <dados que motivam a hipótese>
Condição de verificação: <experimento ou métrica que a confirma ou refuta>
Valor de referência: <BALANCE_BASELINE.md §X>
Proposta (se pertinente): <mudança mínima e controlada>
Impacto esperado: <efeito previsto nas métricas>
Riscos e interações afetadas: <o que pode ser perturbado>
Critério de aceitação: <o que a nova métrica precisa mostrar>
Classificação: bug | decisão de design pendente | hipótese de balanceamento
```

## 11 — Comparação entre versões

- Usar condições equivalentes: mesmo seed, mesmo deck, mesmo cenário de teste.
- Registrar `catalogVersion` e commit git de cada versão comparada.
- Nunca comparar partidas com seeds ou decks distintos sem controle explícito da variável.
- Apresentar delta de cada métrica principal entre versões.

## 12 — Relatório de análise (DEC-PT-005)

Ao concluir, produzir relatório em JSON + CSV + Markdown com:

1. Período, quantidade de sessões, versão do jogo, versão do catálogo, commit git.
2. Configuração experimental: políticas, seeds, combinações, partidas solicitadas vs. concluídas.
3. Tabela de métricas calculadas vs. valores de referência do BALANCE_BASELINE.md.
4. Análise por seções §2–§9 acima.
5. Hipóteses formuladas (§10), ordenadas por criticidade.
6. Achados classificados: bugs → KNOWN_ISSUES, propostas → OPEN_DECISIONS.
7. Limitações da amostra (§9).
8. Próximos passos recomendados — sujeitos a aprovação do Game Designer.

## 13 — Restrições

- Não propor mudanças sem hipótese verificável documentada (DEC-PT-004).
- Não alterar BALANCE_BASELINE.md sem aprovação; atualizar apenas após decisão em OPEN_DECISIONS.
- Simulações automatizadas são complementares; não substituem playtests humanos (DEC-PT-001).
- Nenhum resultado pode ser inventado ou estimado sem base em dados reais (G05).
- Não declarar conclusão de análise sem evidências disponíveis.
