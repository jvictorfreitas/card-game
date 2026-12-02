# analyze-balance — Procedimento de Análise de Balanceamento

Complementa run-playtest. Produz análise fundamentada; não autoriza mudanças.

## 1 — Pré-condições

- Mínimo de sessões definido no PLAYTEST_PLAN.md (seção Critérios de Suficiência) executado.
- Dados coletados em formato padronizado (run-playtest §3).
- BALANCE_BASELINE.md carregado como referência de valores aprovados.

## 2 — Coleta de métricas

Para cada conjunto de sessões, calcular:

| Métrica | Definição |
|---|---|
| Taxa de vitória por jogador inicial | P1 venceu / total de partidas |
| Duração média de partida | média de turnos até fim |
| Habilidades ativadas por partida | contagem por tipo |
| Taxa de fusão | fusões realizadas / total de turnos |
| Taxa de ataque direto | ataques diretos / total de ataques |
| Cartas nunca utilizadas | definições que não entram em campo em N sessões |

## 3 — Comparação entre versões

- Usar condições equivalentes: mesmo seed, mesmo deck, mesmo cenário de teste.
- Registrar versão do catálogo (`catalogVersion`) e commit git em cada comparação.
- Nunca comparar partidas com seeds ou decks distintos sem controle explícito da variável.

## 4 — Identificação de vieses

Verificar:
- Assimetria de facção: Ordem vs. Destruição em taxa de vitória.
- Dominância de arquétipo: algum arquétipo presente em >80% das estratégias vencedoras?
- Subutilização: definições com zero aparições em campo em toda a amostra.
- Interação de habilidades: combinações de fusão com ganho desproporcional.
- Primeiro jogador: vantagem estatística relevante (>60% das vitórias)?

## 5 — Formulação de hipóteses

Cada hipótese deve conter:

```
Hipótese: <afirmação mensurável>
Condição de verificação: <experimento ou métrica que a confirma ou refuta>
Valor de referência: <BALANCE_BASELINE.md §X>
Proposta (se pertinente): <mudança mínima e controlada>
Critério de aceitação: <o que a nova métrica precisa mostrar>
Classificação: bug | decisão de design pendente | hipótese de balanceamento
```

## 6 — Relatório de análise

Ao concluir, produzir relatório com:

1. Período e quantidade de sessões analisadas.
2. Tabela de métricas calculadas vs. valores de referência do BALANCE_BASELINE.md.
3. Hipóteses formuladas (§5), ordenadas por criticidade.
4. Achados classificados: bugs para KNOWN_ISSUES, propostas para OPEN_DECISIONS.
5. Limitações da amostra (tamanho, variância, ausência de bot adversário).
6. Próximos passos recomendados — sujeitos a aprovação.

## 7 — Restrições

- Não propor mudanças sem hipótese verificável documentada.
- Não alterar BALANCE_BASELINE.md sem aprovação explícita; atualizar apenas após decisão registrada em OPEN_DECISIONS.
- Simulações automatizadas são complementares; não substituem playtests humanos.
- Nenhum resultado pode ser inventado ou estimado sem base em dados reais.
