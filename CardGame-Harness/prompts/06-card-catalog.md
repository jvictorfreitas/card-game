# Etapa 06 — Card Catalog

Siga AGENTS.md e o workflow obrigatório do Harness v1.1.

Trabalhe exclusivamente na etapa 06, considerando as etapas 00 a 05 concluídas.

## Objetivo

Implementar o catálogo completo de cartas do MVP, validar a cobertura das receitas de fusão e disponibilizar os decks iniciais para partidas completas.

Utilize as Skills create-card.md e validate-fusion.md.

## 1. Geração do catálogo

Implemente um gerador determinístico em C#, utilizando os atributos e regras aprovados em docs/CARD_CATALOG.md, docs/FUSION_RULES.md e docs/ABILITIES.md.

O catálogo deve possuir exatamente:

- 48 cartas Base.
- 48 cartas Avançadas.
- 96 cartas Lendárias especializadas.
- 240 cartas Lendárias híbridas.
- 432 definições únicas.

Cada facção deve possuir 216 definições.

Utilize os seis arquétipos, quatro elementos e duas facções aprovados.

Não crie manualmente as 432 definições.

## 2. Identidade das cartas

Reutilize o mecanismo de identidade canônica implementado no Fusion System.

A identidade deve considerar:

- Nível.
- Conjunto de arquétipos.
- Conjunto de elementos.
- Facção.

A ordem dos atributos não pode alterar a identidade.

Separe o identificador técnico do nome de exibição.

Identificadores devem permanecer estáveis entre gerações equivalentes do catálogo.

Não utilize nomes de exibição como chaves de domínio.

## 3. Poder e habilidades

Respeite os valores aprovados:

- Base: Poder 2.
- Avançada: Poder 4.
- Lendária especializada: Poder 6.
- Lendária híbrida: Poder 7.

Associe cada definição à habilidade correspondente, reutilizando as implementações da etapa 05.

Habilidades convencionais devem utilizar os parâmetros do nível correspondente.

Habilidades híbridas devem corresponder à combinação canônica dos dois arquétipos.

Não atribua automaticamente habilidades convencionais adicionais às cartas híbridas.

Não altere parâmetros de balanceamento.

## 4. Integridade do catálogo

Valide:

- Identificadores únicos.
- Definições canônicas únicas.
- Quantidade esperada por nível e facção.
- Arquétipos e elementos permitidos.
- Compatibilidade elemental.
- Poder correspondente ao nível.
- Existência das habilidades referenciadas.
- Parâmetros válidos para cada habilidade.
- Ausência de definições inválidas.

A geração deve ser independente de randomização.

A representação persistida, quando aprovada, deve ser produzida pelo gerador e não mantida como uma segunda fonte manual de verdade.

## 5. Cobertura das fusões

Valide exaustivamente as combinações possíveis entre definições elegíveis.

Quantidade esperada de receitas válidas, sem duplicar a ordem dos materiais:

- Base + Base: 48.
- Avançada + Base: 864.
- Avançada + Avançada: 456.
- Total: 1.368.

Receitas envolvendo duas cópias da mesma definição devem ser consideradas.

Reutilize o FusionResolver existente para validar compatibilidade e resolver a identidade resultante.

Todas as receitas válidas devem resolver para uma definição existente no catálogo.

Todas as definições Avançadas e Lendárias devem ser alcançáveis por pelo menos uma receita válida.

Não duplique definições para receitas equivalentes.

Não crie um segundo mecanismo de compatibilidade de fusão.

## 6. Validação de decks

Reutilize ou complete o DeckValidator existente.

Um deck válido deve:

- Possuir exatamente 40 cartas.
- Possuir no máximo três cópias de uma definição.
- Conter exclusivamente cartas Base e Avançadas.
- Referenciar apenas definições existentes no catálogo.

A distribuição de 28 cartas Base e 12 Avançadas é específica dos decks iniciais do MVP, não uma restrição universal de construção de decks.

Não introduza restrições gerais de facção única sem aprovação.

## 7. Decks iniciais

Disponibilize dois decks predefinidos:

- Deck da Ordem.
- Deck da Destruição.

Cada deck deve possuir:

- 40 cartas.
- 28 cartas Base.
- 12 cartas Avançadas.
- Nenhuma carta Lendária.
- No máximo três cópias por definição.

Consulte as decisões aprovadas sobre distribuição de arquétipos, elementos, facções, repetição de cartas e espelhamento.

Garanta que os decks ofereçam oportunidades reais de fusão Base + Base, Avançada + Base e Avançada + Avançada.

A composição deve ser determinística.

O embaralhamento permanece responsabilidade do mecanismo existente de inicialização da partida.

## 8. Integração

Integre o catálogo ao:

- GameInitializer.
- FusionResolver.
- Ability System.
- DeckValidator.

Substitua dependências provisórias de produção utilizadas nas etapas anteriores, quando necessário.

Preserve fixtures isoladas nos testes que não dependem do catálogo completo.

Disponibilize consultas somente leitura por identificador, nível, arquétipo, elemento e facção, conforme as necessidades concretas da futura interface.

Não introduza dependência do Godot no Game Core.

## 9. Fora do escopo

- Arte definitiva das cartas.
- Interface gráfica.
- Editor de decks.
- Novas habilidades.
- Novos arquétipos, elementos ou facções.
- Alterações de balanceamento.
- Persistência de partidas.
- Multiplayer.
- Inteligência artificial adversária.

## 10. Critérios específicos de aceitação

### Catálogo

- Existem exatamente 432 definições únicas.
- As quantidades por nível e facção correspondem à especificação.
- Existem exatamente 96 definições elegíveis para decks.
- Existem exatamente 336 definições Lendárias.
- Não existem identificadores duplicados.
- Não existem combinações elementais inválidas.
- Todas as habilidades referenciadas existem.
- Os parâmetros das habilidades correspondem ao nível.
- Gerações equivalentes produzem o mesmo catálogo.

### Fusões

- Existem exatamente 1.368 receitas válidas.
- Todas as receitas válidas possuem uma definição resultante.
- Todas as cartas Avançadas e Lendárias são alcançáveis.
- Inverter a ordem dos materiais preserva a identidade resultante.
- Receitas equivalentes não criam definições duplicadas.
- Combinações inválidas continuam sendo rejeitadas.

### Decks

- Ambos os decks iniciais possuem 40 cartas.
- Cada deck inicial possui 28 Base e 12 Avançadas.
- Nenhum deck contém cartas Lendárias.
- Nenhuma definição ultrapassa três cópias.
- Todas as referências apontam para definições existentes.
- Os decks respeitam as decisões de composição aprovadas.
- Os três caminhos de fusão possuem combinações possíveis nos decks.

### Integração

- Uma partida pode ser inicializada com os decks reais.
- O Fusion System resolve definições utilizando o catálogo real.
- As cartas geradas possuem habilidades funcionais.
- Uma partida pode executar invocações, fusões, movimentações, combates e habilidades sem depender de definições provisórias de produção.
- Todos os testes das etapas anteriores continuam funcionando.

## 11. Decisões pendentes

Consulte docs/OPEN_DECISIONS.md.

Verifique especialmente:

- Nomenclatura das cartas.
- Representação persistida do catálogo.
- Composição dos decks iniciais.
- Distribuição de arquétipos e elementos.
- Quantidade de cópias repetidas.
- Decisões remanescentes das etapas 04 e 05 que afetem a integração.

Não assuma que propostas representam decisões aprovadas.

A conclusão da etapa deve seguir docs/DEFINITION_OF_DONE.md e as Skills do Harness.

Não avance para a etapa 07.