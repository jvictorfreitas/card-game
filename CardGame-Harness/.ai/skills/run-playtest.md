# run-playtest — Procedimento de Playtest

Complementa implement-feature e run-tests para a etapa 08. Não substitui a suíte unitária.

## 1 — Preparação do ambiente

- Verificar que `dotnet build` e `dotnet test` passam com exit 0.
- Registrar baseline: número de testes, warnings, `catalogVersion` e `schemaVersion` de cards.json, commit git atual.
- Para simulações: registrar versão do simulador, configuração completa da execução (políticas, quantidade, seeds).
- Para partidas manuais: iniciar Godot com `src/CardGame.Godot/project.godot`, verificar que o jogo carrega sem erros.

## 2 — Simulações automatizadas (DEC-PT-001)

Configurar e executar conforme PLAYTEST_PLAN.md §Simulações:

1. Definir conjunto de seeds e políticas antes de executar — não alterar durante a rodada.
2. Registrar configuração completa: quantidade solicitada, políticas utilizadas, combinações, seeds.
3. Executar sem modificar regras de gameplay; limites de execução pertencem exclusivamente à ferramenta.
4. Coletar por partida: seed, políticas P1/P2, resultado (vitória/derrota/empate/interrompida), turnos, fusões, habilidades ativadas, erros.
5. Partidas interrompidas por exceção não são classificadas como empates — registrar separadamente com stack trace.
6. Exportar resultados em JSON (estruturado), CSV (tabular) e Markdown (resumo) conforme DEC-PT-005.
7. Não sobrescrever resultados de execuções anteriores; organizar por versão e ID de execução.

## 3 — Partidas manuais / Hot Seat (DEC-PT-003)

1. Definir cenário antes de jogar: objetivo, facções, seed (ou "aleatório").
2. Executar o cenário definido; registrar ações relevantes turno a turno.
3. Capturar evidência: screenshot ou transcrição do Battle Log ao final.
4. Preencher registro conforme formato em PLAYTEST_PLAN.md §Formato de Registro de Partidas Humanas.
5. Log da partida (automático em build de debug, `src/CardGame.Godot/ui/PlaytestLog.cs`): um arquivo por partida em
   `%APPDATA%\Godot\app_userdata\Card Game\logs\playtests\match_<data>_<hora>.log`; o caminho aparece no Battle Log no
   início da partida. Gravado linha a linha durante a partida (sobrevive a travamento ou fechamento). Contém commit,
   versão do catálogo, seed, jogador inicial, mãos completas, cada comando (aceito ou rejeitado com motivo), eventos com
   valores, snapshot do estado após cada comando aceito, cliques/modos da UI, prévias de fusão (linhas `FUSÃO`: materiais,
   destino, validade, resultado ou motivo, e se foi confirmada ou cancelada) e erros/exceções do motor. Desligar com
   `CARDGAME_MATCH_LOG=0`. Na análise, usar o log como evidência principal (seção 6) e a seed + sequência de comandos
   para reprodução (seção 5).
   Reprodução automática: `CARDGAME_REPLAY_LOG=<caminho do log> godot --headless --path src/CardGame.Godot
   res://e2e/playtest_replay.tscn` recria a partida pela seed e reenvia os comandos ao Core com a GameScene carregada
   (`e2e/MatchLogReplay.cs`). Logs usados como evidência de bug ficam versionados em `reports/playtests/logs/`.

## 4 — Coleta de métricas

Por partida (automatizada ou manual), registrar no mínimo:

| Campo | Descrição |
|---|---|
| `run_id` | Identificador único da execução |
| `game_version` | v0.1.0-alpha ou versão corrente |
| `catalog_version` | `catalogVersion` de cards.json |
| `git_commit` | Hash curto do commit |
| `seed` | Valor do seed usado |
| `policy_p1` / `policy_p2` | Política ou "humano" |
| `first_player` | P1 ou P2 |
| `faction_p1` / `faction_p2` | Facção de cada jogador |
| `result` | vitória_p1 \| vitória_p2 \| empate \| interrompida |
| `end_condition` | vida_zero \| deck_vazio \| interrompida \| empate_simultaneo |
| `turns` | Número de turnos |
| `fusions` | Total de fusões realizadas |
| `abilities_triggered` | Contagem por tipo |
| `errors` | Lista de erros/exceções |

## 5 — Reprodução de falhas

1. Identificar seed e sequência de ações que reproduzem o bug.
2. Preferir teste unitário no Core que isola o comportamento; como alternativa, roteiro passo a passo no Godot.
3. Registrar em KNOWN_ISSUES.md com: ID, severidade, classificação, versão afetada, passos, evidência e referência de regra.
4. Não corrigir o bug até autorização. Não marcar como resolvido sem evidência. Preservar evidências de reprodução.

## 6 — Organização de evidências

- Nomear arquivos de resultado: `results_<run_id>_<data>.json/.csv/.md`.
- Manter evidências de reprodução de falhas vinculadas ao ID do KNOWN_ISSUES.
- Não deletar resultados anteriores; versionar ou arquivar quando necessário.
- Screenshots e logs de Bug: nomear `bug_KI-NNN_<descrição>.png/log`.

## 7 — Encerramento da sessão

- Atualizar PLAYTEST_PLAN.md com resultados reais (seções de registro).
- Atualizar KNOWN_ISSUES.md com novos achados.
- Se métricas indicarem desequilíbrio, acionar analyze-balance antes de qualquer proposta.
- Não alterar BALANCE_BASELINE.md, GAME_RULES nem CARD_CATALOG sem aprovação do Game Designer.
- Não declarar playtest concluído sem evidências ou confirmação do Game Designer (DEC-PT-003).
