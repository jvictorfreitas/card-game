# Plano de Playtest — Etapa 08

## Objetivos

1. Verificar que todas as regras aprovadas (GAME_RULES, FUSION_RULES, ABILITIES) são jogáveis sem bloqueios.
2. Coletar métricas iniciais de duração de partida, taxa de fusão e distribuição de vitórias.
3. Identificar bugs de integração UI ↔ Core não cobertos por testes unitários.
4. Registrar hipóteses de balanceamento para análise posterior (analyze-balance).

## Critérios de Suficiência

- Mínimo de **10 sessões completas** com seed variado antes de qualquer proposta de balanceamento.
- Mínimo de **5 sessões** com cada facção como jogador inicial para controle de primeiro jogador.
- Toda hipótese de balanceamento requer ao menos 5 sessões nas condições comparadas.

## Cenários Obrigatórios

| ID | Cenário | Objetivo |
|---|---|---|
| SC-01 | Partida padrão — decks espelhados, seed aleatório | Verificar fluxo completo |
| SC-02 | Exploração de fusão — realizar ≥3 fusões na partida | Verificar os 3 caminhos de fusão |
| SC-03 | Pressão de habilidades — usar ≥4 habilidades distintas | Verificar interações OnEnter e trigger |
| SC-04 | Ataque direto — atingir ataque direto com ≥2 unidades | Verificar lógica de proteção |
| SC-05 | Escolha pendente — ativar habilidade obrigatória com alvo | Verificar bloqueio de DEC-ABL-003 |
| SC-06 | Empate — forçar derrota simultânea | Verificar resolução de empate |

## Formato de Registro de Sessões

```
Sessão: <ID>  Data: <AAAA-MM-DD>  Seed: <valor ou "aleatório">
Cenário: <ID do cenário acima ou descrição livre>
Resultado: <P1 venceu | P2 venceu | empate | interrompida por bug>
Turno de término: <N>
Fusões realizadas: <N>  Habilidades ativadas: <lista resumida>
Observações: <comportamentos relevantes, anomalias, estratégias identificadas>
Evidências: <caminho de screenshot / transcrição do Battle Log>
```

## Métricas Alvo (referência — não são critérios de aprovação)

Valores a serem comparados com BALANCE_BASELINE.md após coleta:

| Métrica | Referência esperada |
|---|---|
| Duração de partida | 8–16 turnos |
| Taxa de vitória P1 (primeiro jogador) | 45–55% |
| Taxa de fusão por partida | ≥1 fusão em >60% das partidas |
| Partidas terminadas por derrota de vida | >90% (empate < 10%) |

## Procedimento de Execução

Seguir `.ai/skills/run-playtest.md` integralmente.

## Relatório Final

Ao concluir o mínimo de sessões, executar `analyze-balance` e produzir relatório conforme `.ai/skills/analyze-balance.md §6`.
Submeter ao Game Designer antes de qualquer proposta de mudança.
