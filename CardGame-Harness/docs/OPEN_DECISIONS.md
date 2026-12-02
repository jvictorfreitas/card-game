# Decisões complementares

## Aprovadas

- DEC-FUS-001: Fusão campo+campo sem exigência de adjacência ou proximidade; qualquer posição do tabuleiro do jogador ativo é válida como material.
- DEC-FUS-002: Fusão campo+campo: posição destino limitada a uma das duas posições originais dos materiais; terceira posição não é permitida mesmo que esteja vazia.
- DEC-FUS-003: Atordoamento não impede fusão; materiais atordoados podem ser utilizados, inclusive dois simultaneamente.
- DEC-FUS-004: A nova instância resultante não herda dano acumulado, buffs, debuffs, atordoamento nem identificador de instância dos materiais; Poder base integral.
- DEC-FUS-005: Habilidades de prevenção de destruição de utilização única (Regenerar e equivalentes) iniciam disponíveis na nova instância; estados de utilização dos materiais não são transferidos.
- DEC-ABL-001: Curar da Fada convencional não permite selecionar a própria unidade de origem; apenas outras unidades aliadas. Não sobrescreve habilidades híbridas com autocura explícita (ex.: Guardião Sagrado).
- DEC-ABL-002: Quando uma habilidade exige N alvos e existem menos válidos, utiliza a quantidade disponível (mínimo entre N e alvos válidos). Zero alvos: efeito dependente não executado; partida não bloqueada.
- DEC-ABL-003: Habilidades obrigatórias não podem ser ignoradas quando existem alvos válidos; jogador deve selecionar a quantidade efetiva. Escolhas pendentes bloqueiam comandos de gameplay incompatíveis.
- DEC-ABL-004: OnKill ativa quando uma unidade causa a destruição efetiva de outra em combate, mesmo que a unidade responsável seja destruída simultaneamente. Sobrevivência não é condição de OnKill. Destruições prevenidas não ativam OnKill.
- DEC-ABL-005: Consumir materiais em fusão não constitui destruição. Materiais vão à zona de fusão; não ativam BeforeDestroy, OnDestroyed nem OnKill. OnEnter da unidade resultante ativa normalmente.
- DEC-ABL-006: Prioridade de gatilhos após resolução simultânea de dano, prevenção e destruição: 1. OnDestroyed; 2. OnKill; 3. AfterCombat. Resultado definitivo da partida avaliado ao concluir a resolução aplicável, não antes.
- DEC-ABL-007: Dentro da mesma categoria de gatilho, atacante resolve antes do defensor. Ordem completa: OnDestroyed atacante → OnDestroyed defensor → OnKill atacante → OnKill defensor → AfterCombat atacante → AfterCombat defensor. Gatilhos com condições não satisfeitas são ignorados. Ordem preservada durante escolhas pendentes.
- DEC-ABL-008: Drenagem Vital — dano efetivo = min(dano nominal, Poder positivo do alvo imediatamente antes do dano); Regenerar não altera esse cálculo; cura aliado selecionado = min(dano efetivo, dano acumulado do aliado); não produz Overflow.
- DEC-ABL-009: Atordoar em unidade já atordoada renova duração sem acumular múltiplas instâncias. Remoção ou expiração de Atordoar não restaura ações consumidas nem elimina restrições de invocação ou fusão.
- DEC-CAT-001: Catálogo persistido em JSON com gerador determinístico em C#. O gerador (tools/CardGame.CatalogGenerator) é o único produtor autorizado de cards.json e decks.json. O runtime carrega esses artefatos como embedded resources durante a inicialização e os mantém imutáveis em memória. Nenhum fallback silencioso. JSON não editado manualmente. Ambos os artefatos versionados no Git. schemaVersion controla a estrutura; catalogVersion controla o conteúdo. Decks iniciais: Ordem e Destruição espelhados, 40 cartas, 28 Base (14 def × 2 cópias) e 12 Avançadas (2 por arquétipo × 1 cópia). Nomenclatura técnica em inglês. Game Core permanente independente do Godot.
- DEC-UI-001: Identidade visual Dark Fantasy minimalista. Fundos escuros, contraste adequado, elementos decorativos discretos, hierarquia visual clara, legibilidade das informações, consistência entre componentes, diferenciação visual de níveis, facções e estados. Representações provisórias para cartas; sem arte individual para as 432 definições. Cores, tipografia, espaçamentos e estilos centralizados em recursos Theme do Godot. Paleta exata e demais Design Tokens apresentados como proposta em docs/UI_DESIGN.md e sujeitos à aprovação.
- DEC-UI-002: Resolução de referência 1920x1080, proporção 16:9. Redimensionamento proporcional preservando proporções, legibilidade, posicionamento e áreas de interação. Utilizar nós Control, Containers, anchors e mecanismos de escalonamento do Godot. Não distorcer componentes para proporções diferentes. Validar em 1920x1080 e 1280x720.
- DEC-UI-003: Interação por cliques e botões de ação. Sem drag and drop no MVP. Cancelar seleção visual não cancela habilidade obrigatória nem desfaz comandos já resolvidos pelo Game Core.
- DEC-UI-004: Jogador ativo na parte inferior da tela; adversário na parte superior. Linha de frente orientada para o centro. Mudança de perspectiva exclusivamente visual; mecanismo centralizado de transformação de coordenadas; sem alteração de regras do Game Core.
- DEC-UI-005: Tela intermediária de passagem de controle Hot Seat. Ocultar informações privadas antes da confirmação. Inclui escolhas pendentes do jogador não ativo. Transferência temporária de controle para habilidade não altera jogador ativo nem executa mudança de turno.
- DEC-UI-006: Prévia obrigatória antes de toda fusão. Exibe materiais, compatibilidade, carta resultante completa e destinos válidos. Consultas exclusivamente ao Game Core. Prévia não modifica estado da partida. Cancelar prévia não consome recursos. Preserva DEC-FUS-001 a DEC-FUS-005.
- DEC-UI-007: Feedback visual simples. Permitidos: destaques de seleção, destaque de alvos válidos, indicadores de estados, alterações visuais de Poder e HP, mensagens de erro e sucesso, transições simples, Battle Log. Sem animações complexas nem partículas elaboradas. Nenhum efeito visual determina resultados de gameplay.

## Pendentes (revisar antes de implementar)

- Retaliação: verificar alcance e proteção a partir do defensor; ignorar Provocar e disponibilidade de ação voluntária, mas respeitar atordoamento. Defensor convencional na retaguarda não retalia. Dragão na retaguarda pode retaliar se alvo alcançável.

Estas decisões pendentes não foram explicitamente aprovadas; agente deve pedir confirmação antes de implementar comportamento afetado.
