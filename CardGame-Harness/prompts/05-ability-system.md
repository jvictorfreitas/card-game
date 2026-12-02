# Etapa 05 — Ability System

Siga AGENTS.md e o workflow obrigatório do Harness v1.1.

Trabalhe exclusivamente na etapa 05, considerando as etapas 00 a 04 concluídas.

## Objetivo

Implementar as seis famílias de habilidades convencionais e as quinze habilidades híbridas documentadas em docs/ABILITIES.md, integrando-as aos sistemas existentes.

## 1. Arquitetura de habilidades

Implemente um sistema orientado a dados, utilizando definições parametrizadas e handlers tipados em C#.

Separe as responsabilidades de:

- Identificação da habilidade.
- Resolução de gatilhos.
- Validação e seleção de alvos.
- Execução de efeitos.
- Gerenciamento de estados temporários.
- Prevenção de destruição.
- Escolhas pendentes do jogador.

Reutilize os pontos de integração existentes no Game Core, Turn System, Fusion System e Combat System.

Não crie uma implementação específica para cada definição de carta.

Não introduza uma DSL, interpretador de scripts ou framework genérico desnecessário.

## 2. Gatilhos

Implemente os gatilhos documentados:

- Continuous.
- OnEnter.
- OnAttack.
- BeforeDestroy.
- AfterCombat.
- OnKill.
- OnDestroyed.

Integre a expiração de estados ao Turn System.

A ordem de resolução deve respeitar as decisões aprovadas nos documentos de domínio.

Gatilhos contínuos devem participar das consultas e validações sem modificar indevidamente o estado da partida.

## 3. Operações de efeitos

Implemente operações reutilizáveis para:

- Heal.
- Damage.
- Stun.
- RemoveStun.
- Discard.
- Regenerate.
- ModifyCombatDamage.
- Taunt.
- Range.

Centralize as regras compartilhadas de dano, cura, destruição, transferência entre zonas e disponibilidade de ações.

Dano proveniente de habilidades não gera Overflow.

## 4. Habilidades convencionais

Implemente conforme docs/ABILITIES.md:

- Guerreiro: Provocar.
- Mago: Atordoar (DEC-ABL-009: renovação de duração).
- Dragão: Alcance.
- Zumbi: Regenerar.
- Fada: Curar (DEC-ABL-001: sem autocura na habilidade convencional).
- Demônio: Descartar.

Respeite os parâmetros definidos para os níveis Base, Avançado e Lendário especializado.

## 5. Habilidades híbridas

Implemente as quinze habilidades aprovadas:

- Guardião Arcano.
- Fúria Dracônica.
- Última Resistência.
- Guardião Sagrado.
- Terror Marcial.
- Sopro Arcano.
- Maldição Eterna.
- Purificação Arcana.
- Ruptura Mental.
- Sopro da Morte.
- Sopro Vital.
- Chamas Abissais.
- Ciclo da Vida.
- Pacto Profano.
- Drenagem Vital (DEC-ABL-008: dano efetivo e cálculo de cura aprovados).

Utilize docs/ABILITIES.md como fonte de verdade para gatilhos, parâmetros, alvos e comportamentos.

A identidade da habilidade híbrida deve ser independente da ordem dos arquétipos.

Não altere os valores de balanceamento.

## 6. Seleção de alvos

Implemente um mecanismo de PendingChoice e SelectTargetCommand, adaptado à arquitetura existente.

O mecanismo deve representar:

- Jogador responsável pela escolha.
- Habilidade de origem.
- Alvos válidos.
- Quantidade de alvos exigidos.
- Seleções realizadas.
- Contexto necessário para continuar a resolução.

Enquanto existir uma escolha pendente, bloqueie comandos de gameplay incompatíveis.

Uma seleção inválida não deve consumir a escolha ou modificar o estado.

Suporte habilidades com múltiplos alvos e habilidades com múltiplos efeitos.

Respeite as decisões aprovadas para ausência de alvos (DEC-ABL-002), escolhas obrigatórias (DEC-ABL-003) e resolução parcial.

Não dependa da interface do Godot para executar ou testar escolhas.

## 7. Integração com combate

Integre:

- Provocar à validação de alvos e ataques diretos.
- Alcance às regras de ataque e retaliação.
- Atordoamento às restrições de movimento, ataque e retaliação.
- Modificadores de dano ao cálculo de combate.
- Regenerar à prevenção de destruição.
- OnKill, OnDestroyed e AfterCombat à resolução de combate, respeitando a prioridade e a ordem atacante/defensor aprovadas (DEC-ABL-006, DEC-ABL-007).
- OnKill conforme DEC-ABL-004: ativa mesmo quando a origem é destruída simultaneamente; destruições prevenidas não ativam.

Preserve a simultaneidade do dano convencional.

Regenerar não impede o Overflow previamente calculado.

Uma unidade cuja destruição foi prevenida não deve ser considerada efetivamente destruída.

## 8. Integração com fusões

Habilidades OnEnter devem ser resolvidas após uma fusão válida.

Preserve as decisões DEC-FUS-001 até DEC-FUS-005.

A nova unidade possui estados independentes dos materiais.

Habilidades de prevenção de destruição com utilização única devem começar disponíveis quando pertencentes à definição resultante.

Consumo de materiais em fusão não é destruição; não ativa BeforeDestroy, OnDestroyed nem OnKill (DEC-ABL-005).

## 9. Integração com turnos

Implemente o controle da duração de Atordoar conforme as regras aprovadas.

A expiração deve considerar o turno do controlador da unidade afetada, não simplesmente o número global de turnos.

Remover atordoamento não deve restaurar ações já consumidas ou eliminar restrições decorrentes de invocação e fusão. Atordoar em unidade já atordoada renova duração sem acumular (DEC-ABL-009).

## 10. Resolução de efeitos encadeados

Suporte habilidades que causam destruição e produzem novos gatilhos.

Preserve uma ordem de resolução determinística.

O contexto de resolução deve ser preservado quando uma habilidade exigir uma escolha pendente.

Não permita que uma escolha seja processada mais de uma vez.

Não encerre a partida prematuramente durante uma resolução atômica.

Identifique riscos de recursão, duplicação de eventos e ciclos de efeitos.

Não introduza limites arbitrários que alterem as regras do jogo sem aprovação.

## 11. Fora do escopo

- Novas habilidades não aprovadas.
- Geração completa do catálogo.
- Alterações de balanceamento.
- Interface gráfica.
- Animações.
- Inteligência artificial adversária.

## 12. Critérios específicos de aceitação

### Habilidades convencionais

- Todas as seis famílias funcionam nos três níveis aplicáveis.
- Provocar restringe apenas alvos conforme as regras aprovadas.
- Alcance não ignora proteção da linha de frente.
- Atordoar impede movimento, ataque e retaliação.
- Atordoar expira no momento correto.
- Regenerar funciona uma única vez por instância.
- Curar remove dano sem aumentar o Poder base.
- Descartar utiliza randomização injetável.
- Cartas descartadas são removidas permanentemente.

### Habilidades híbridas

- As quinze habilidades possuem testes específicos.
- Gatilhos são executados apenas nas condições previstas.
- Efeitos de área respeitam coluna e adjacência.
- Habilidades compostas executam corretamente seus efeitos.
- A identidade da habilidade independe da ordem dos arquétipos.

### Escolhas pendentes

- Apenas o jogador autorizado pode responder.
- Alvos inválidos são rejeitados.
- Seleções duplicadas são rejeitadas.
- Outros comandos incompatíveis são bloqueados.
- A resolução continua corretamente após a escolha.
- Ausência de alvos não deixa a partida bloqueada.

### Interações

- Fúria Dracônica interage corretamente com Overflow.
- Regenerar não impede Overflow.
- Prevenção de destruição não ativa gatilhos de destruição efetiva.
- Habilidades de dano não geram Overflow.
- Unidades resultantes de fusão não herdam estados dos materiais.
- OnEnter funciona em invocações e fusões.
- Efeitos encadeados são resolvidos de maneira determinística.
- O resultado da partida é avaliado no momento correto.
- Remover atordoamento não concede ações adicionais indevidas.

### Decisões DEC-ABL

- Curar convencional rejeita seleção da própria origem; Guardião Sagrado aceita autocura (DEC-ABL-001).
- Habilidade de dois alvos com apenas um disponível usa o disponível; zero alvos não bloqueia partida (DEC-ABL-002).
- Habilidade obrigatória com alvo válido não pode ser ignorada; bloqueia comandos incompatíveis (DEC-ABL-003).
- OnKill executa quando origem e alvo são destruídos simultaneamente (DEC-ABL-004).
- OnKill não executa quando destruição é prevenida por Regenerar ou equivalente (DEC-ABL-004).
- Consumo de materiais em fusão não ativa BeforeDestroy, OnDestroyed nem OnKill (DEC-ABL-005).
- Prioridade OnDestroyed → OnKill → AfterCombat verificada em cenário de destruição dupla (DEC-ABL-006).
- Atacante resolve gatilhos antes do defensor na mesma categoria; ordem preservada após escolha pendente (DEC-ABL-007).
- Drenagem Vital: dano efetivo = min(nominal, Poder positivo antes do dano) com alvo de Poder inferior ao dano (DEC-ABL-008).
- Drenagem Vital: cálculo independente de Regenerar; cura limitada ao dano acumulado do aliado (DEC-ABL-008).
- Atordoar aplicado duas vezes renova duração sem acumular (DEC-ABL-009).
- Remoção de Atordoar preserva restrições de invocação/fusão e não restaura ações (DEC-ABL-009).

## 13. Organização da implementação

Divida o planejamento em incrementos internos:

- 05A: infraestrutura de habilidades, gatilhos e operações.
- 05B: habilidades convencionais.
- 05C: seleção de alvos e escolhas pendentes.
- 05D: habilidades híbridas.
- 05E: integração, interações e regressão.

A ordem poderá ser ajustada conforme as dependências reais, desde que justificada no planejamento.

Esses incrementos não substituem as etapas oficiais de TASKS.md.

## 14. Decisões aprovadas incorporadas

As seguintes decisões estão aprovadas e devem ser implementadas conforme docs/OPEN_DECISIONS.md e docs/ABILITIES.md:

- DEC-ABL-001 a DEC-ABL-009: autocura, alvos insuficientes, obrigatoriedade, OnKill, fusão não é destruição, prioridade de gatilhos, desempate, Drenagem Vital, renovação de Atordoar.

Decisão ainda pendente que afeta esta etapa:

- Retaliação: geometria back-row por arquétipo (Dragão vs. convencional) ainda não aprovada; implemente somente a regra base (não-atordoada em alcance retalia).

Consulte docs/OPEN_DECISIONS.md antes de implementar qualquer comportamento não coberto pelas decisões acima.

Não implemente comportamentos ainda não aprovados.

A conclusão da etapa deve seguir docs/DEFINITION_OF_DONE.md e as Skills do Harness.

Não avance para a etapa 06.