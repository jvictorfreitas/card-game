# Etapa 04 — Combat System

Siga AGENTS.md e o workflow obrigatório do Harness v1.1.

Trabalhe exclusivamente na etapa 04, considerando as etapas 00 a 03 concluídas.

## Objetivo

Implementar movimentação, ataques contra unidades, ataques diretos, retaliação, dano persistente, dano excedente e resolução de destruição, integrados ao Game Core, Turn System e Fusion System.

## 1. Movement System

Implemente o MoveCommand e sua resolução conforme docs/GAME_RULES.md.

A movimentação deve respeitar:

- Uma ação de movimento por unidade por turno.
- Deslocamento de uma posição ortogonal.
- Limites do próprio tabuleiro.
- Destino desocupado.
- Propriedade da unidade.
- Disponibilidade de movimento.
- Restrições de atordoamento.
- Restrições decorrentes de invocação e fusão.

Permita movimentação antes ou depois de um ataque, desde que a ação correspondente esteja disponível.

Uma movimentação válida consome exclusivamente a ação de movimento.

## 2. Validação de ataques

Implemente o AttackCommand e a validação de alvos.

Considere:

- Disponibilidade da ação de ataque.
- Propriedade da unidade atacante.
- Posicionamento na linha de frente.
- Alcance lateral de uma coluna.
- Proteção da retaguarda pela linha de frente da respectiva coluna.
- Restrições de atordoamento.
- Restrições decorrentes de invocação e fusão.

Separe a consulta de alvos válidos da execução do ataque.

Prepare pontos de integração para Alcance e Provocar, sem implementar suas habilidades nesta etapa.

## 3. Retaliação

Implemente a validação de retaliação conforme as decisões aprovadas em docs/GAME_RULES.md e docs/OPEN_DECISIONS.md.

Retaliação é uma resposta automática ao ataque contra uma unidade.

Não deve consumir uma ação de ataque.

Unidades atordoadas não podem retaliar.

Não imponha limites adicionais de retaliação sem autorização.

## 4. Combat Resolver

Implemente a resolução de combate convencional utilizando o Poder atual das unidades.

Fluxo esperado:

1. Validar integralmente o ataque.
2. Determinar a elegibilidade de retaliação.
3. Capturar o Poder atual das unidades envolvidas.
4. Calcular o dano de ataque e de retaliação.
5. Calcular o dano excedente de cada participante.
6. Aplicar simultaneamente os danos calculados.
7. Preparar os pontos de integração para prevenção de destruição.
8. Resolver a destruição das unidades elegíveis.
9. Aplicar os danos excedentes aos jogadores.
10. Consumir a ação de ataque.
11. Registrar os eventos de domínio.
12. Avaliar o resultado da partida após a resolução completa.

A ordem interna poderá ser adaptada à arquitetura existente, desde que preserve a semântica de simultaneidade e atomicidade.

O dano acumulado permanece nas unidades sobreviventes.

Não recalcule o dano de retaliação utilizando o Poder reduzido após o ataque.

## 5. Dano excedente

O dano excedente corresponde à diferença positiva entre o dano de combate causado e o Poder atual da unidade atingida antes da aplicação do dano.

Aplique o dano excedente ao controlador da unidade atingida.

A regra vale tanto para o atacante quanto para o defensor que retaliar.

Prepare a integração com efeitos futuros de prevenção de destruição, preservando a regra de que Regenerar não impede o dano excedente.

Danos não provenientes de combate não devem gerar dano excedente.

## 6. Ataque direto

Permita ataques diretos quando:

- O atacante estiver na linha de frente.
- A unidade possuir disponibilidade de ataque.
- Ambas as posições da coluna correspondente no tabuleiro adversário estiverem vazias.
- Nenhuma outra restrição aprovada impedir o ataque.

O dano direto corresponde ao Poder atual do atacante.

Ataques diretos não possuem retaliação.

Prepare a integração futura com Provocar.

## 7. Destruição e encerramento

Unidades com Poder atual igual ou inferior a zero devem ser transferidas para o cemitério do proprietário, salvo efeitos futuros de prevenção de destruição.

Reutilize o mecanismo de transferência entre zonas.

Reutilize o mecanismo centralizado de encerramento da partida.

Não determine o vencedor antes de concluir a resolução simultânea.

## 8. Integração com Ability System

Prepare pontos de integração compatíveis com os gatilhos documentados em docs/ABILITIES.md:

- OnAttack.
- BeforeDestroy.
- AfterCombat.
- OnKill.
- OnDestroyed.
- Efeitos contínuos que modificam alcance e seleção de alvos.

Não implemente os handlers das habilidades nesta etapa.

Não crie um framework genérico de habilidades antecipadamente.

## 9. Fora do escopo

- Implementação efetiva das habilidades.
- Catálogo definitivo de cartas.
- Alterações de balanceamento.
- Interface gráfica.
- Animações de movimento ou combate.
- Inteligência artificial adversária.

## 10. Critérios específicos de aceitação

### Movimentação

- Movimentos ortogonais válidos são executados.
- Movimentos diagonais, distantes ou fora do tabuleiro são rejeitados.
- Posições ocupadas rejeitam movimentação.
- Uma unidade não pode mover duas vezes no mesmo turno.
- Movimento não consome a ação de ataque.
- Movimento após ataque é permitido quando disponível.
- Restrições de invocação, fusão e atordoamento são respeitadas.

### Seleção de alvos

- Ataques na mesma coluna são permitidos.
- Ataques em colunas adjacentes são permitidos.
- Ataques fora do alcance são rejeitados.
- Unidades convencionais na retaguarda não podem iniciar ataques.
- A linha de frente protege a retaguarda correspondente.
- Unidades da retaguarda podem ser atacadas quando não estiverem protegidas.
- Consultar alvos válidos não modifica o estado.

### Resolução de combate

- Atacante mais forte sobrevive com Poder reduzido.
- Defensor mais forte sobrevive com Poder reduzido.
- Unidades com Poder igual são destruídas simultaneamente quando ambas causam dano.
- Dano persistente é preservado após o combate.
- Dano de retaliação utiliza o Poder capturado antes do combate.
- Defensor inelegível não causa dano de retaliação.
- Dano excedente é aplicado corretamente em ambas as direções.
- Unidades destruídas são transferidas exclusivamente para o cemitério.

### Ataque direto

- Coluna adversária completamente vazia permite ataque direto.
- Unidade adversária na frente impede ataque direto.
- Unidade adversária na retaguarda impede ataque direto.
- Ataque direto causa dano equivalente ao Poder atual.
- Ataque direto consome a ação de ataque.
- Ataque direto não produz retaliação.

### Integração

- Uma unidade não pode atacar duas vezes no mesmo turno.
- Movimento e ataque possuem disponibilidades independentes.
- Restrições de unidades recém-invocadas são preservadas.
- Restrições de unidades resultantes de fusão são preservadas.
- A disponibilidade de ações é restaurada pelo Turn System.
- Retaliação respeita as decisões aprovadas.
- Ataques inválidos não consomem ações nem modificam o estado.
- A derrota por pontos de vida é resolvida corretamente.
- A resolução simultânea preserva a possibilidade de empate.

Utilize testes parametrizados para validar alcance, posicionamento, Poder, dano excedente e retaliação.

Inclua testes de integração com os sistemas das etapas anteriores.

## 11. Decisões pendentes

Consulte docs/OPEN_DECISIONS.md antes de apresentar o planejamento.

Verifique especialmente as decisões relacionadas à geometria da retaliação, proteção da retaguarda, disponibilidade de ações e interação futura com Provocar.

Não implemente comportamentos ainda não aprovados.

A conclusão da etapa deve seguir docs/DEFINITION_OF_DONE.md e as Skills do Harness.

Não avance para a etapa 05.