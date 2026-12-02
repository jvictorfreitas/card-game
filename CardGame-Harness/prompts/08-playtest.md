# Etapa 08 — Playtest & Validation

Siga AGENTS.md e o workflow obrigatório do Harness.

Trabalhe exclusivamente na etapa 08, considerando as etapas 00 a 07 concluídas.

Utilize os agentes qa-engineer, game-developer e balance-designer.

Utilize as Skills run-tests.md, run-playtest.md, analyze-balance.md e validate-ui.md.

## Objetivo

Validar tecnicamente o MVP, executar simulações reproduzíveis, coletar evidências de playtests, identificar problemas e preparar a primeira versão estável do jogo.

## 08A — Auditoria técnica

Compare a implementação existente com a documentação aprovada.

Revise:

- Arquitetura.
- Invariantes do Game Core.
- Economia de ações.
- Fusões.
- Combate.
- Habilidades.
- Catálogo.
- Decks iniciais.
- Interface Godot.
- Privacidade Hot Seat.
- Cobertura de testes.
- Decisões pendentes.

Execute os testes existentes e registre o baseline.

Classifique divergências como bugs, inconsistências documentais ou decisões de negócio pendentes.

## 08B — Simulação automatizada

Implemente uma ferramenta console de simulação em C# independente do Godot.

Reutilize o Game Core, o catálogo JSON, os decks iniciais e os mecanismos de randomização existentes.

Implemente políticas simples de seleção de ações:

- Random.
- Aggressive.
- FusionFocused.
- Defensive.
- Balanced.

As políticas devem consultar ações válidas e executar comandos reais do Game Core.

Não duplique regras de negócio.

Permita configurar quantidade de partidas, seeds, estratégias e limites de execução.

Limites de execução pertencem exclusivamente ao simulador e não devem alterar as regras de encerramento do jogo.

Registre partidas interrompidas separadamente de vitórias, derrotas e empates.

Garanta a reprodução de partidas a partir de seeds e registros de comandos.

Exporte resultados em JSON e CSV.

## 08C — Playtest manual

Utilize docs/PLAYTEST_PLAN.md.

Valide partidas completas através da interface Godot.

Inclua cenários de invocação, fusão, combate, habilidades, escolhas pendentes, passagem de turno e encerramento.

Registre bugs, problemas de usabilidade e observações de gameplay.

Não declare playtests humanos concluídos sem evidências ou confirmação do usuário.

## 08D — Análise de balanceamento

Analise os resultados das simulações e playtests.

Investigue:

- Vantagem do primeiro jogador.
- Duração das partidas.
- Frequência e relevância das fusões.
- Eficiência das cartas Base e Avançadas.
- Eficiência das Lendárias especializadas e híbridas.
- Utilização dos arquétipos.
- Impacto de Overflow.
- Impacto de Regenerar.
- Impacto de Atordoar.
- Impacto de Descartar.
- Estratégias dominantes.
- Condições de encerramento.

Apresente propostas fundamentadas, com evidências, hipóteses e impacto esperado.

Não altere o balanceamento sem autorização.

## 08E — Estabilização

Implemente exclusivamente correções e ajustes autorizados.

Atualize a documentação correspondente.

Regenere o catálogo JSON quando necessário.

Execute testes de regressão.

Valide novamente a interface.

Compare os resultados com o baseline quando aplicável.

Prepare a exportação desktop do MVP.

Utilize docs/RELEASE_CHECKLIST.md.

## Fora do escopo

- Novas mecânicas.
- Novos arquétipos.
- Novos elementos.
- Novas facções.
- Novas coleções.
- Multiplayer online.
- Inteligência artificial adversária para o produto.
- Editor de decks.
- Arte definitiva.
- Monetização.
- Progressão.

## Critérios específicos de aceitação

- Auditoria técnica concluída.
- Divergências registradas.
- Simulador independente do Godot.
- Partidas reproduzíveis.
- Métricas coletadas corretamente.
- Partidas interrompidas identificadas.
- Relatórios exportados.
- Playtests manuais documentados.
- Propostas de balanceamento fundamentadas.
- Nenhuma alteração de regras sem aprovação.
- Bugs bloqueantes e críticos resolvidos.
- Testes de regressão aprovados.
- Catálogo e documentação sincronizados.
- Exportação desktop validada.
- Release Checklist atendido.

Apresente o planejamento antes de modificar o código.

Organize a execução nos incrementos 08A até 08E.

Não considere a etapa concluída enquanto existirem critérios obrigatórios sem validação.

Siga docs/DEFINITION_OF_DONE.md.

Não inicie funcionalidades pós-MVP automaticamente.