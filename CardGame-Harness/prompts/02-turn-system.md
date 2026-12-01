# Etapa 02 — Turn System

Atue como um Software Engineer sênior especializado em C#, .NET, Domain Modeling, Game State Management e desenvolvimento orientado a testes.

As etapas 00 — Bootstrap e 01 — Game Core foram concluídas.

Nesta sessão, trabalhe exclusivamente na etapa 02 — Turn System.

## 1. Carregamento de contexto

Antes de realizar qualquer alteração, leia:

- AGENTS.md
- TASKS.md
- docs/GAME_DESIGN.md
- docs/GAME_RULES.md
- docs/FUSION_RULES.md
- docs/ABILITIES.md
- docs/CARD_CATALOG.md
- docs/ARCHITECTURE.md
- docs/MVP_SCOPE.md
- docs/ACCEPTANCE_CRITERIA.md
- docs/OPEN_DECISIONS.md
- .ai/agents/game-developer.md
- .ai/agents/qa-engineer.md
- .ai/skills/implement-feature.md
- .ai/skills/run-tests.md
- .ai/rules/coding-standards.md
- .ai/rules/guardrails.md
- prompts/02-turn-system.md

Analise o código e os testes existentes, especialmente os modelos implementados durante a etapa 01.

Reutilize as abstrações existentes. Não recrie modelos, interfaces ou serviços que já atendam aos requisitos.

Caso exista alguma divergência entre este prompt e as regras documentadas, apresente a divergência antes de implementar.

## 2. Planejamento

Antes de modificar arquivos:

- Analise a implementação atual do Game Core.
- Execute os testes existentes para estabelecer uma baseline.
- Identifique os componentes necessários para implementar o sistema de turnos.
- Identifique decisões abertas que possam afetar esta etapa.
- Apresente os arquivos que pretende criar ou modificar.
- Apresente os cenários de testes.
- Aguarde minha aprovação.

## 3. Inicialização da partida

Implemente um mecanismo responsável por iniciar uma nova partida.

A partida deverá possuir:

- Exatamente dois jogadores.
- 20 pontos de vida para cada jogador.
- Um deck de 40 cartas para cada jogador.
- Cinco cartas na mão inicial de cada jogador.
- Tabuleiros inicialmente vazios.
- Cemitérios inicialmente vazios.
- Zonas de fusão inicialmente vazias.
- Zonas de cartas removidas inicialmente vazias.
- Primeiro jogador escolhido aleatoriamente.
- Estado inicial de partida em andamento.

Os decks devem respeitar:

- Exatamente 40 cartas.
- 28 cartas Base e 12 cartas Avançadas para os decks predefinidos do MVP.
- No máximo três cópias da mesma definição.
- Nenhuma carta Lendária.

Utilize definições de cartas de teste nesta etapa. Não implemente o catálogo completo ou os decks definitivos da etapa 06.

A inicialização deverá criar instâncias independentes das cartas e embaralhar os decks utilizando a abstração de randomização existente.

A escolha do primeiro jogador e o embaralhamento devem permitir testes reproduzíveis.

## 4. Sistema de compra

Implemente uma operação de compra de cartas que transfira instâncias do deck para a mão do jogador.

Regras:

- O limite máximo da mão é cinco cartas.
- Na fase inicial, o jogador ativo compra até completar cinco cartas.
- Se possuir cinco cartas, não deverá comprar.
- Se possuir quatro cartas, deverá comprar uma.
- Se possuir duas cartas, deverá comprar três.
- Se possuir zero cartas, deverá comprar cinco.
- O jogador perde quando precisa comprar uma carta e não existem cartas disponíveis no deck.
- Um deck vazio, isoladamente, não causa derrota.
- Uma compra inválida não pode duplicar instâncias ou corromper as zonas.

Se uma sequência de compras esgotar o deck antes de completar a mão, preserve as compras válidas já realizadas e encerre a partida quando ocorrer a tentativa de compra sem cartas.

Não implemente efeitos de habilidades relacionados à compra ou descarte nesta etapa.

## 5. Turn Engine

Implemente o ciclo de turnos utilizando as três fases aprovadas.

### 5.1. Initial Phase

Ao iniciar o turno:

1. Identifique o jogador ativo.
2. Restaure a disponibilidade da ação compartilhada de invocação ou fusão.
3. Restaure a disponibilidade de movimento e ataque das unidades elegíveis do jogador ativo.
4. Execute a compra até completar cinco cartas.
5. Verifique se ocorreu derrota por tentativa de compra com deck vazio.
6. Prepare o ponto de integração para efeitos de início de turno.
7. Transicione para a fase de ação, caso a partida continue em andamento.

Não restaure ações das unidades do jogador inativo.

Não remova automaticamente efeitos persistentes ou estados negativos ao restaurar ações.

### 5.2. Action Phase

Durante esta fase, o jogador ativo poderá executar ações em ordem livre.

O sistema deverá suportar a validação da disponibilidade de:

- Summon.
- Fuse.
- Move.
- Attack.
- EndTurn.

Nesta etapa, implemente efetivamente apenas Summon e EndTurn, além do controle de disponibilidade das ações futuras.

Não implemente os resolvers de fusão, movimentação, combate ou habilidades.

O jogador poderá encerrar o turno mesmo que ainda possua ações disponíveis.

### 5.3. Final Phase

Ao encerrar o turno:

1. Valide se o comando pertence ao jogador ativo.
2. Transicione para a fase final.
3. Prepare o ponto de integração para efeitos de fim de turno.
4. Prepare o ponto de integração para expiração de estados temporários.
5. Verifique se a partida foi encerrada.
6. Alterne o jogador ativo, caso a partida continue.
7. Atualize o número do turno.
8. Inicie o próximo turno.

As fases inicial e final deverão ser processadas automaticamente, sem exigir comandos adicionais do jogador.

Não implemente um framework genérico de eventos ou um sistema completo de habilidades apenas para preparar esses pontos de integração.

## 6. Economia de ações

Implemente o controle das ações disponíveis durante um turno.

### 6.1. Ação compartilhada de invocação e fusão

Cada jogador possui uma ação de invocação ou fusão por turno.

Regras:

- Invocar uma unidade consome essa ação.
- Realizar uma fusão consumirá essa mesma ação na etapa 03.
- Não existem ações independentes de invocação e fusão.
- Uma invocação inválida não consome a ação.
- A disponibilidade é restaurada no início do próximo turno do jogador.

Prepare uma interface ou operação simples para que o futuro Fusion Resolver utilize a mesma economia de ações.

### 6.2. Ações individuais das unidades

Cada unidade possui:

- Uma ação de movimento por turno.
- Uma ação de ataque por turno.

Uma unidade recém-invocada:

- Pode movimentar-se imediatamente.
- Não pode atacar durante o turno em que entrou.

Uma unidade que já estava no tabuleiro antes do início do turno recupera suas ações, respeitando restrições de estados como atordoamento.

Atordoamento não deve ser removido simplesmente porque um novo turno começou.

O sistema deverá estar preparado para representar futuramente uma unidade resultante de fusão com materiais do tabuleiro, que não poderá atacar nem mover naquele turno.

Não implemente a execução efetiva dessas ações futuras.

## 7. Sistema de invocação

Implemente o comando e o handler necessários para invocar uma carta da mão.

Uma invocação válida deverá:

1. Verificar se a partida está em andamento.
2. Verificar se o solicitante é o jogador ativo.
3. Verificar se a fase atual é Action.
4. Verificar se a ação compartilhada de invocação ou fusão está disponível.
5. Verificar se a instância pertence à mão do jogador.
6. Verificar se a carta pode ser invocada diretamente.
7. Verificar se a posição pertence ao tabuleiro do jogador.
8. Verificar se a posição está na linha traseira.
9. Verificar se a posição está vazia.
10. Transferir a instância da mão para o tabuleiro.
11. Configurar a disponibilidade de movimento e ataque.
12. Consumir a ação compartilhada.
13. Registrar o evento de invocação.
14. Disponibilizar um ponto de integração para futuros efeitos OnEnter.

Cartas Base e Avançadas podem ser invocadas diretamente.

Cartas Lendárias não podem ser invocadas diretamente, pois são obtidas exclusivamente por fusão.

A operação deve ser atômica: caso qualquer validação falhe, o estado da partida deve permanecer inalterado.

Não implemente a resolução de OnEnter nesta etapa.

## 8. Encerramento da partida

Implemente ou reutilize um mecanismo centralizado para representar o resultado da partida.

Condições:

- Um jogador perde ao chegar a zero ou menos pontos de vida.
- Um jogador perde ao tentar comprar uma carta com o deck vazio.
- Se ambos os jogadores chegarem a zero ou menos pontos de vida na mesma resolução atômica, a partida termina empatada.
- Uma partida encerrada não aceita novos comandos de gameplay.
- Nenhum novo turno deverá começar após o encerramento.

A condição de derrota por compra deve funcionar integralmente nesta etapa.

A verificação de pontos de vida deverá estar preparada para integração com o futuro Combat Resolver.

Não implemente o combate ou a aplicação de dano nesta etapa.

## 9. Eventos de domínio

Reutilize as abstrações de eventos criadas na etapa 01.

Considere eventos equivalentes a:

- GameStarted.
- TurnStarted.
- PhaseChanged.
- CardDrawn.
- UnitSummoned.
- TurnEnded.
- GameEnded.

Os nomes poderão ser adaptados à arquitetura existente.

Os eventos devem representar alterações efetivamente realizadas no domínio.

Não introduza RabbitMQ, MediatR, Event Sourcing, serviços externos ou infraestrutura de mensageria.

## 10. Testes automatizados

Utilize xUnit.

### Inicialização

- A partida começa com dois jogadores.
- Ambos possuem 20 pontos de vida.
- Ambos recebem cinco cartas.
- Cada deck possui 35 cartas após a distribuição inicial.
- Os tabuleiros começam vazios.
- O primeiro jogador pode ser determinado de forma reproduzível nos testes.
- Decks inválidos são rejeitados.
- As instâncias das cartas são independentes.

### Compra

- Mão vazia compra cinco cartas.
- Mão com duas cartas compra três.
- Mão com quatro cartas compra uma.
- Mão cheia não compra cartas.
- O limite de cinco cartas é respeitado.
- Deck vazio com mão cheia não causa derrota.
- Deck vazio com necessidade de compra causa derrota.
- Comprar a última carta sem precisar comprar outra não causa derrota.
- Deck insuficiente para completar a mão causa derrota na tentativa de compra seguinte.
- Cartas compradas deixam o deck e passam a existir exclusivamente na mão.

### Turnos e fases

- O turno percorre as fases na ordem correta.
- O jogador ativo pode encerrar o turno.
- O jogador inativo não pode encerrar o turno adversário.
- Encerrar o turno alterna corretamente o jogador ativo.
- A numeração dos turnos é atualizada.
- A ação compartilhada é restaurada no início do turno.
- As ações das unidades elegíveis são restauradas.
- As ações das unidades do jogador inativo não são restauradas.
- O primeiro turno não possui restrições adicionais.
- Uma partida encerrada não inicia novos turnos.

### Invocação

- Uma carta Base pode ser invocada.
- Uma carta Avançada pode ser invocada.
- Uma carta Lendária não pode ser invocada diretamente.
- A invocação ocorre exclusivamente na linha traseira.
- Uma posição ocupada rejeita a invocação.
- Uma posição inválida rejeita a invocação.
- Uma carta fora da mão não pode ser invocada.
- O jogador inativo não pode invocar.
- Uma invocação válida consome a ação compartilhada.
- Uma segunda invocação no mesmo turno é rejeitada.
- Uma invocação inválida não consome ações.
- A unidade recém-invocada pode mover, mas não atacar.
- A unidade recupera a disponibilidade de ataque no próximo turno de seu controlador, caso não esteja impedida por outro estado.

### Encerramento

- Um jogador com zero PV perde.
- Ambos os jogadores com zero PV na mesma resolução resultam em empate.
- A derrota por tentativa de compra é registrada corretamente.
- Comandos de gameplay são rejeitados após o encerramento.
- Operações inválidas não alteram o estado da partida.

Execute também todos os testes implementados na etapa 01 para identificar regressões.

## 11. Restrições obrigatórias

- Não invente regras de negócio.
- Não resolva decisões abertas sem autorização.
- Não altere regras previamente aprovadas.
- Não implemente a etapa 03 ou posteriores.
- Não implemente a interface do Godot.
- Não implemente a resolução de fusões.
- Não implemente movimentação efetiva.
- Não implemente combate.
- Não implemente as habilidades.
- Não gere o catálogo completo.
- Não introduza dependências desnecessárias.
- Não acople o Game Core ao Godot.
- Não recrie componentes existentes sem justificativa.
- Não altere testes existentes apenas para ocultar falhas.
- Não realize commits automaticamente.

Priorize simplicidade, encapsulamento, determinismo, atomicidade e testabilidade.

## 12. Validação final

Após a implementação autorizada:

1. Execute dotnet build.
2. Execute dotnet test.
3. Analise erros e warnings.
4. Revise o diff das alterações.
5. Confirme os critérios de aceitação.
6. Confirme que não houve implementação fora do escopo.
7. Confirme que os testes anteriores continuam passando.

Somente marque a etapa 02 como concluída em TASKS.md se todos os critérios de aceitação forem atendidos e os testes forem executados com sucesso.

## 13. Relatório final

Apresente:

- Resumo da implementação.
- Arquivos criados e modificados.
- Decisões arquiteturais.
- Fluxo implementado para inicialização e alternância de turnos.
- Quantidade de testes novos.
- Quantidade total de testes executados.
- Testes aprovados e reprovados.
- Resultado real da compilação.
- Problemas encontrados.
- Decisões que ainda precisam de aprovação.
- Pontos de integração preparados para a etapa 03.
- Estado atualizado de TASKS.md.

Não avance automaticamente para a etapa 03 — Fusion System.

Aguarde minha aprovação.