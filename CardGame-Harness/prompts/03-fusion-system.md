# Etapa 03 — Fusion System

Siga AGENTS.md e o workflow obrigatório do Harness v1.1.

Trabalhe exclusivamente na etapa 03, considerando as etapas 00, 01 e 02 concluídas.

## Objetivo

Implementar o sistema de fusões no CardGame.Core, integrado ao Game State, às zonas de cartas e à economia de ações do Turn System.

## 1. Validação de fusões

Implemente um FusionResolver capaz de validar e resolver as combinações descritas em docs/FUSION_RULES.md.

Considere:

- Base + Base: mesmo arquétipo e elemento, produzindo uma carta Avançada.
- Avançado + Base: produzindo uma Lendária especializada, com predominância dos atributos da carta Avançada.
- Avançado + Avançado: produzindo uma Lendária com a união dos arquétipos e elementos dos materiais, sem duplicação de atributos.
- Mesma facção obrigatória.
- Compatibilidade elemental conforme a matriz aprovada.
- Lendárias não podem ser materiais.
- Duas instâncias distintas da mesma definição podem ser fundidas.
- Uma instância não pode ser utilizada como ambos os materiais.

A ordem de seleção dos materiais não deve alterar a validade ou a identidade da carta resultante.

Separe a consulta de validade da execução efetiva da fusão. A consulta não deve modificar o estado da partida.

## 2. Identidade da carta resultante

Utilize uma identidade canônica baseada em:

- Nível.
- Conjunto de arquétipos.
- Conjunto de elementos.
- Facção.

Receitas diferentes que produzam os mesmos atributos devem resolver para a mesma definição de carta.

Poder inicial:

- Avançada: 4.
- Lendária especializada: 6.
- Lendária híbrida: 7.

Uma Lendária é especializada quando possui um único arquétipo e híbrida quando possui dois arquétipos.

Prepare a resolução da definição resultante para integração com o futuro catálogo, sem gerar as 432 cartas nesta etapa.

A definição da habilidade deve corresponder ao arquétipo ou à combinação de arquétipos resultante, conforme docs/ABILITIES.md.

## 3. Origem e destino dos materiais

Suporte:

- Mão + Mão.
- Mão + Tabuleiro.
- Tabuleiro + Tabuleiro.

Valide a propriedade dos materiais, suas zonas, a posição de destino e a disponibilidade da ação compartilhada de invocação ou fusão.

Consulte docs/FUSION_RULES.md e docs/OPEN_DECISIONS.md para as regras de posicionamento.

As regras de posicionamento estão aprovadas: sem restrição de distância entre materiais em campo (DEC-FUS-001); fusão campo+campo limita o destino às posições originais dos materiais, terceira posição é rejeitada mesmo vazia (DEC-FUS-002).

## 4. Execução da fusão

Implemente o FuseCommand e seu handler, adaptando os nomes à arquitetura existente.

Uma fusão válida deve:

1. Validar integralmente os materiais, a combinação e o destino.
2. Resolver a definição da carta resultante.
3. Transferir os materiais para a zona de fusão.
4. Criar uma nova instância da carta resultante.
5. Posicionar a nova unidade no tabuleiro.
6. Configurar sua disponibilidade de ações.
7. Consumir a ação compartilhada de invocação ou fusão.
8. Registrar os eventos de domínio correspondentes.

A nova unidade não deve herdar dano acumulado, buffs ou debuffs dos materiais.

Atordoamento não impede fusão e não é herdado pelo resultado (DEC-FUS-003). A nova instância não herda dano acumulado, buffs, debuffs, atordoamento nem identificador de instância dos materiais; Poder base integral (DEC-FUS-004). Habilidades de prevenção de destruição de utilização única (Regenerar e equivalentes) iniciam disponíveis na nova instância; estados de utilização dos materiais não são transferidos (DEC-FUS-005).

Fusões realizadas exclusivamente com cartas da mão seguem as restrições de entrada de uma unidade recém-invocada.

Fusões que utilizam pelo menos uma unidade do tabuleiro produzem uma unidade que não pode mover nem atacar naquele turno.

A operação deve preservar a atomicidade definida nos Guardrails.

## 5. Integrações

Reutilize:

- CardDefinition e CardInstance.
- GameState e PlayerState.
- Board e BoardPosition.
- Operações de transferência entre zonas.
- Economia compartilhada de invocação e fusão.
- Abstrações de comandos e eventos existentes.

Prepare um ponto de integração para os efeitos OnEnter da unidade resultante.

Não execute as habilidades nesta etapa.

Não introduza um segundo mecanismo de controle de ações ou de transferência de cartas.

## 6. Fora do escopo

- Execução efetiva de movimentos e ataques.
- Resolução de habilidades.
- Geração completa do catálogo e das receitas.
- Interface gráfica e animações de fusão.
- Alterações de balanceamento.

## 7. Critérios específicos de aceitação

### Compatibilidade

- Os três caminhos de fusão funcionam.
- Base + Base rejeita arquétipos ou elementos diferentes.
- Fusões entre facções diferentes são rejeitadas.
- Elementos opostos são rejeitados.
- Elementos iguais e adjacentes são aceitos nas fusões lendárias.
- Lendárias são rejeitadas como materiais.
- Instâncias distintas da mesma definição são aceitas.
- A mesma instância não pode ser utilizada duas vezes.

### Identidade

- Inverter a ordem dos materiais não altera o resultado.
- Avançado + Base preserva os atributos da Avançada.
- Avançado + Avançado combina atributos sem duplicações.
- Lendárias de um arquétipo possuem Poder 6.
- Lendárias de dois arquétipos possuem Poder 7.
- Receitas equivalentes produzem a mesma identidade canônica.
- A definição resultante possui a referência de habilidade correspondente.

### Estado da partida

- As três combinações de zonas são suportadas.
- Materiais adversários ou provenientes de zonas inválidas são rejeitados.
- Os materiais consumidos passam exclusivamente para a zona de fusão.
- O resultado possui uma identidade de instância inédita.
- O resultado não herda dano, buffs ou debuffs.
- O resultado não herda atordoamento (DEC-FUS-003, DEC-FUS-004).
- Materiais atordoados podem ser utilizados, inclusive dois simultaneamente (DEC-FUS-003).
- Fusão campo+campo: posição destino restrita às posições originais dos materiais; terceira posição é rejeitada mesmo que vazia (DEC-FUS-002).
- Sem restrição de distância entre materiais em campo (DEC-FUS-001).
- Regenerar e habilidades equivalentes de utilização única iniciam disponíveis na nova instância; estados dos materiais não são transferidos (DEC-FUS-005).
- A disponibilidade de ações respeita a origem dos materiais.
- Invocar impede fundir no mesmo turno.
- Fundir impede invocar ou fundir novamente no mesmo turno.
- O jogador inativo não pode realizar fusões.
- Partidas encerradas não aceitam fusões.

### Atomicidade

- Fusões inválidas não consomem materiais ou ações.
- Consultar uma possível fusão não modifica o estado.
- Falhas na resolução da definição resultante não provocam alterações parciais.
- Falhas de posicionamento não provocam alterações parciais.
- Nenhuma instância fica duplicada entre zonas.

Utilize testes parametrizados para cobrir a matriz elemental, os níveis e a simetria das combinações.

Inclua testes de integração com o Turn System.

## 8. Decisões pendentes

Consulte docs/OPEN_DECISIONS.md antes de apresentar o planejamento.

As seguintes decisões específicas de fusão estão aprovadas e não requerem confirmação:

- DEC-FUS-001: sem restrição de distância entre materiais em campo.
- DEC-FUS-002: posição destino campo+campo restrita às posições originais dos materiais.
- DEC-FUS-003: materiais atordoados podem ser usados; resultado não herda atordoamento.
- DEC-FUS-004: nova instância sem herança de dano, buffs, debuffs, atordoamento ou InstanceId.
- DEC-FUS-005: Regenerar e habilidades equivalentes de utilização única iniciam disponíveis.

Para decisões ainda pendentes (retaliação, alvos de entrada, Drenagem Vital, ordem de resolução, OnKill, interface), consulte a seção Pendentes de docs/OPEN_DECISIONS.md e solicite confirmação antes de implementar.

A conclusão da etapa deve seguir docs/DEFINITION_OF_DONE.md e as Skills do Harness.

Não avance para a etapa 04.