# Etapa 01 — Game Core

Atue como um Software Engineer sênior especializado em C#, .NET, Domain Modeling e desenvolvimento de jogos orientado a testes.

A etapa 00 — Bootstrap está concluída. Nesta sessão, trabalharemos exclusivamente na etapa 01 — Game Core.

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
- prompts/01-game-core.md

Analise também a estrutura de código existente, criada durante a etapa 00.

Não recrie projetos ou arquivos que já estejam corretamente configurados.

## 2. Planejamento

Antes de implementar:

- Analise a arquitetura existente.
- Identifique os modelos de domínio necessários.
- Identifique decisões abertas que possam afetar esta etapa.
- Apresente a estrutura de arquivos proposta.
- Apresente os testes que serão implementados.
- Aguarde minha aprovação do plano.

## 3. Objetivo

Implementar a fundação do domínio do jogo no projeto CardGame.Core, mantendo total independência do Godot.

### 3.1. Tipos e atributos

Representar os seguintes conceitos:

- Archetype: Warrior, Mage, Dragon, Zombie, Fairy, Demon.
- Element: Water, Earth, Fire, Air.
- Faction: Order, Destruction.
- CardLevel: Base, Advanced, Legendary.
- CardZone: Deck, Hand, Board, Graveyard, FusionZone, RemovedFromGame.
- TurnPhase: Initial, Action, Final.
- Estado e resultado da partida.

Os identificadores do código devem estar em inglês. Os textos apresentados ao jogador poderão estar em português.

### 3.2. CardDefinition

Representar os dados imutáveis de uma carta:

- Identificador da definição.
- Nome.
- Nível.
- Um ou dois arquétipos.
- Um ou dois elementos.
- Facção.
- Poder base.
- Referência à definição da habilidade.

O modelo deve suportar cartas lendárias híbridas e especializadas.

Não gerar o catálogo completo nesta etapa.

### 3.3. CardInstance

Representar uma instância individual de uma carta durante uma partida:

- Identificador único da instância.
- Referência à definição.
- Proprietário.
- Dano acumulado.
- Modificadores positivos e negativos de Poder.
- Poder atual calculado.
- Estado de atordoamento.
- Estado de utilização de Regenerar.
- Disponibilidade de movimento.
- Disponibilidade de ataque.

Duas instâncias da mesma definição devem possuir estados independentes.

O Poder atual deve considerar o Poder base, os modificadores e o dano acumulado.

Não implementar a resolução de habilidades ou combate nesta etapa.

### 3.4. Board e BoardPosition

Representar o tabuleiro de cada jogador, contendo duas linhas e cinco colunas.

Implementar:

- Validação de coordenadas.
- Identificação de