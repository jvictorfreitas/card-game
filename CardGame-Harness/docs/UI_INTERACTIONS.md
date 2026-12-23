# UI Interactions — Card Game MVP

Fluxos de interação aprovados. Decisões: DEC-UI-003, DEC-UI-004, DEC-UI-005, DEC-UI-006, DEC-UI-007.
Este documento descreve apenas o comportamento da interface; regras de negócio residem exclusivamente no Game Core.

---

## 1. Princípios gerais

- Toda ação de gameplay é enviada como `GameCommand` ao `TurnEngine`; a UI nunca implementa regras.
- Prévias e consultas de validade utilizam `FusionResolver.Validate` ou `CombatResolver.GetValidTargets` **sem mutar o estado**.
- Cancelar uma seleção visual desfaz apenas a seleção na UI; não reverte comandos já executados.
- Cancelar uma habilidade obrigatória com alvos válidos não é permitido (DEC-UI-003, DEC-ABL-003).
- A perspectiva visual é transformada pelo mecanismo centralizado de coordenadas (DEC-UI-004); o domínio permanece inalterado.

---

## 2. Fluxo de seleção

```
Estado: nenhuma seleção ativa

1. Jogador clica em carta da mão ou unidade do tabuleiro
   → Carta entra no estado "Selecionado"
   → ActionPanel exibe ações disponíveis para aquela carta
   → DetailPanel exibe informações completas: ilustração inteira (issue #40), nome, nível,
     facção, arquétipo(s), elemento(s), Poder atual e base, habilidade com o que ela faz
     (texto curto em PT-BR com os valores da própria carta, issue #39) e estado de ações

2. Jogador clica em outra carta
   → Seleção anterior é cancelada
   → Nova carta entra no estado "Selecionado"

3. Jogador clica no botão "Cancelar" ou clica em área vazia
   → Seleção é cancelada
   → Interface retorna ao estado neutro
```

---

## 3. Fluxo de invocação

```
Pré-condição: fase Action, SummonOrFuseActionAvailable == true, carta na mão

1. Jogador seleciona carta da mão (Base ou Advanced)
   → ActionPanel exibe botão "Invocar"
   → Células válidas (retaguarda própria, vazias) recebem destaque "destino válido"

2. Jogador clica em célula válida
   → UI envia SummonCommand(Player, InstanceId, BoardPosition)
   → Se CommandResult.IsSuccess:
       - CardView aparece na célula
       - Carta removida da mão
       - SummonOrFuseActionAvailable desabilitado no HUD
       - Battle Log registra invocação
       - Eventos OnEnter processados (escolhas pendentes, se houver)
   → Se CommandResult.Fail:
       - Mensagem de erro exibida brevemente
       - Estado da interface não alterado

3. Jogador pode clicar em "Cancelar" antes de selecionar a célula
   → Seleção cancelada; carta retorna ao estado normal na mão
```

---

## 4. Fluxo de fusão (DEC-UI-006)

```
Pré-condição: fase Action, SummonOrFuseActionAvailable == true

4A. Seleção dos materiais
    1. Jogador seleciona primeira carta (mão ou unidade do tabuleiro)
       → ActionPanel exibe botão "Selecionar para Fusão"
    2. Jogador clica em "Selecionar para Fusão"
       → Carta entra no estado "Material 1"
    3. Jogador seleciona segunda carta
       → ActionPanel exibe botão "Pré-visualizar Fusão"
    4. Jogador clica em "Pré-visualizar Fusão"
       → FusionResolver.Validate consultado (sem mutar estado)

4B. Prévia obrigatória (DEC-UI-006)
    → Se incompatível:
        - FusionPreview exibe mensagem de incompatibilidade
        - Botão "Confirmar Fusão" desabilitado
    → Se compatível:
        - FusionPreview exibe Material 1, Material 2, carta resultante completa
        - Coluna "Detalhes do resultado" (issue #39): nome, nível, facção, arquétipo(s),
          elemento(s), Poder, habilidade e o que ela faz — mesmo conteúdo do DetailPanel (§2),
          sem ilustração (a carta já aparece) e sem estado de ações
        - Células de destino válidas destacadas
    → Se Base+Base com arquétipos diferentes (DEC-FUS-006):
        - FusionPreview exibe as duas Avançadas possíveis lado a lado ("Resultado — escolha um")
        - "Confirmar Fusão" fica desabilitado até o jogador clicar em uma delas
        - A escolha é revalidada no Game Core; a não escolhida fica esmaecida
        - A escolha segue para a seleção do destino (4C) e para o FuseCommand (ResultArchetype)
        - Detalhes do resultado (issue #39): passar o mouse sobre uma opção mostra os detalhes
          dela; sem opção sob o mouse, mostra a escolhida ou, antes da escolha, a orientação
          "Passe o mouse sobre uma opção para ver os detalhes."
    → Se incompatível: a coluna de detalhes não é exibida

4C. Seleção do destino (quando necessário)
    - Fusão mão+mão: destino é qualquer célula vazia na retaguarda (DEC-UI-009)
        → a prévia (4B) é validada com a primeira posição livre da retaguarda,
          colunas 0 → 4, pulando posições ocupadas
        → após "Confirmar Fusão" o jogador clica no destino desejado;
          o Game Core revalida o comando no envio
        → sem posição livre: prévia inválida, confirmação desabilitada
    - Fusão campo+campo: jogador escolhe uma das duas posições originais (DEC-FUS-002, DEC-UI-010)
        → a prévia (4B) é validada com a posição do Material 1 (sempre válida)
        → após "Confirmar Fusão" as duas posições dos materiais ficam destacadas
          e o jogador clica em uma delas; qualquer outra célula é ignorada
    - Fusão mão+campo: destino é a posição do material em campo
    → Jogador clica na célula de destino desejada
    → Célula entra no estado "Destino selecionado"

4D. Confirmação
    → Jogador clica em "Confirmar Fusão"
    → UI envia FuseCommand(Player, Material1, Material2, Target)
    → Se CommandResult.IsSuccess:
        - Materiais removidos das origens
        - Carta resultante aparece no destino
        - SummonOrFuseActionAvailable desabilitado
        - Battle Log registra fusão
        - Eventos OnEnter processados
    → Se CommandResult.Fail:
        - Mensagem de erro (não deve ocorrer se prévia foi consultada)

4E. Cancelamento
    - Em qualquer ponto antes de "Confirmar Fusão":
      → Clique em "Cancelar" desfaz seleções de material e destino
      → Estado da partida não alterado; ação não consumida
```

---

## 5. Fluxo de movimentação

```
Pré-condição: fase Action, unidade com CanMove == true

1. Jogador seleciona unidade do tabuleiro
   → ActionPanel exibe botão "Mover"
   → Células válidas (adjacentes ortogonalmente, vazias, território próprio) destacadas

2. Jogador clica em célula válida
   → UI envia MoveCommand(Player, From, To)
   → Se CommandResult.IsSuccess:
       - CardView movido para nova célula
       - CanMove da unidade marcado como false (atualizar visualmente)
       - Battle Log registra movimento
   → Se CommandResult.Fail:
       - Mensagem de erro; estado visual não alterado

3. Cancelar antes de selecionar destino
   → Seleção cancelada; destaques removidos
```

---

## 6. Fluxo de combate (ataque contra unidade)

```
Pré-condição: fase Action, unidade na linha de frente, CanAttack == true, não Atordoada

1. Jogador seleciona unidade atacante
   → ActionPanel exibe botão "Atacar"
   → Alvos válidos obtidos de CombatResolver.GetValidTargets (sem mutar)
   → Células de alvos válidos destacadas (borda inimiga)
   → Unidade atordoada ou que já atacou (decisão do Game Designer, 2026-12-16):
     alvos exibidos como destaque informativo, para planejar o próximo turno;
     clicar neles não envia ataque (o Game Core também rejeita)

2. Jogador clica em unidade inimiga válida
   → UI envia AttackCommand(Player, AttackerPos, TargetPos)
   → Se CommandResult.IsSuccess:
       - Eventos processados em ordem:
           CardAttackedEvent → animar/atualizar tabuleiro
           DamageDealtToPlayerEvent → atualizar HUD de HP
           CardDestroyedEvent → remover CardView
           UnitStunnedEvent → aplicar indicador visual
           UnitHealedEvent → atualizar Poder da carta
           GameEndedEvent → abrir GameEndPanel
       - Battle Log registra cada evento relevante
       - CanAttack marcado como false na unidade
   → Se CommandResult.Fail:
       - Mensagem de erro
```

---

## 7. Fluxo de ataque direto

```
Pré-condição: coluna do adversário vazia, nenhuma unidade Provocar acessível

1. Jogador seleciona unidade atacante na linha de frente
   → CombatResolver.IsDirectAttackAvailable consultado (sem mutar)
   → Se disponível: célula da vanguarda do adversário na coluna do atacante
     destacada como alvo direto (confirmado pelo Game Designer, 2026-12-16)

2. Jogador clica na célula do adversário (sem unidade)
   → UI envia AttackCommand(Player, AttackerPos, DirectTargetPos)
   → Mesmo tratamento de eventos do fluxo de combate
```

---

## 8. Fluxo de escolhas pendentes

```
Trigger: CommandResult retorna eventos que definem state.PendingChoice != null

1. PendingChoicePanel é exibido:
   - Nome da habilidade ativa
   - Instrução: "Selecione N alvo(s)"
   - Alvos válidos destacados no tabuleiro ou na mão
   - Contagem de seleções realizadas / necessárias

2. Jogador clica em alvo válido
   → Alvo adicionado à seleção temporária
   → Contador atualizado
   → Clicar em alvo já selecionado o desmarca
   → Seleção cheia (aprovado pelo Game Designer em 2026-12-17, KI-014):
       - escolha de 1 alvo: clicar em outro alvo válido troca a seleção
       - escolha de N alvos: o clique é ignorado e o ActionPanel exibe
         "Seleção completa: desmarque um alvo antes de escolher outro."
   → Nunca há mais alvos selecionados que o exigido

3. Quando contagem efetiva atingida:
   → Botão "Confirmar Seleção" habilitado
   → Jogador confirma
   → UI envia SelectTargetCommand(Player, SelectedTargets)
   → Se Valid:
       - Eventos processados (stun, cura, dano, descarte)
       - PendingChoice limpa; PendingChoicePanel oculto
       - Se nova PendingChoice gerada (ex.: Drenagem Vital 2ª etapa):
           repetir a partir do passo 1
   → Se Invalid (alvo fora da lista válida):
       - Mensagem de erro; seleção não consumida

4. Escolha pertencente ao jogador não ativo (DEC-UI-005):
   → Hot Seat Overlay ativado para o jogador correto antes de exibir o painel
```

---

## 9. Fluxo de passagem de turno e Hot Seat (DEC-UI-005)

```
Trigger: jogador clica em "Encerrar Turno"

1. UI envia EndPhaseCommand(CurrentPlayer)
2. Se CommandResult.Fail (escolha pendente ativa):
   → Mensagem de erro; turno não encerrado

3. Se CommandResult.IsSuccess:
   a. Informações privadas do jogador anterior ocultadas imediatamente
      (mão removida da view, DetailPanel limpo)
   b. HotSeatOverlay exibido:
      "Vez de [NomeProximoJogador]. Confirme que o jogador anterior se afastou."
   c. Aguarda clique em "Confirmar"
   d. Perspectiva visual invertida para o próximo jogador (DEC-UI-004)
      → Transformação de coordenadas atualizada
   e. Mão do próximo jogador revelada
   f. HUD e ActionPanel atualizados para o novo jogador ativo
   g. Battle Log registra início de turno
```

---

## 10. Fluxo de encerramento e reinício

```
Trigger: CommandResult contém GameEndedEvent

1. GameEndPanel exibido com resultado:
   - "Vitória de [Jogador]" ou "Empate"
2. Opções:
   a. "Nova Partida":
      → GameState anterior destruído
      → Inscrições de eventos removidas (evitar duplicações)
      → Nova partida inicializada com cardálogo e decks reais
      → Retorno ao estado inicial de jogo
   b. "Menu Principal":
      → Retorno ao MainMenu
      → GameState destruído
```

### 10A. Desistir da partida (DEC-GAM-001)

```
1. Jogador da vez clica "Desistir" (ActionPanel, sempre visível)
2. SurrenderConfirmPanel: "Jogador N, desistir da partida? Você perderá a partida."
   a. "Voltar" → painel fechado; nada é enviado ao Game Core
   b. "Desistir" → UI envia SurrenderCommand(CurrentPlayer)
3. Game Core: descarta escolha pendente e fila (se houver);
   emite PlayerSurrenderedEvent + GameEndedEvent (adversário vence)
4. Battle Log: "Jogador N desistiu."; GameEndPanel igual ao da vitória normal (§10)
```

Permitido durante escolha pendente: o botão continua disponível e a escolha é descartada.

---

## 11. Cancelamento de seleções

| Situação | Comportamento |
|---|---|
| Cancelar seleção de carta da mão | Carta desmarcada; ActionPanel limpo |
| Cancelar seleção de unidade | Unidade desmarcada; destaques removidos |
| Cancelar material de fusão | Material desmarcado; prévia fechada |
| Cancelar seleção de destino de fusão | Destino desmarcado; prévia mantida aberta |
| Cancelar prévia de fusão | Materiais desmarcados; ação não consumida |
| Cancelar durante escolha pendente obrigatória | **Não permitido** se existem alvos válidos (DEC-ABL-003) |
| Cancelar seleção de alvo de ataque | Destaques removidos; unidade permanece selecionada |

---

## 12. Tratamento de comandos rejeitados

- `CommandResult.Fail` nunca altera o estado visual da partida.
- Exibir mensagem de erro brevemente (ex.: Label de feedback ou notificação no ActionPanel).
- Registrar no Battle Log apenas se o erro for relevante para o jogador (ex.: "Ação já utilizada").
- Não exibir erros técnicos internos para o jogador final.

---

## 13. Privacidade das informações (DEC-UI-005)

| Informação | Visível para o adversário |
|---|---|
| Cartas na mão | Não — apenas contagem |
| Unidades no tabuleiro | Sim — tudo visível |
| HP do adversário | Sim |
| Histórico do Battle Log | Sim (acontecimentos públicos) |
| Habilidade em resolução | Sim (após ser ativada) |
| Destino da fusão antes da confirmação | Não revelado na prévia do adversário |

O painel de detalhes não deve exibir informações de cartas na mão do adversário.
O Battle Log não deve revelar quais cartas específicas foram compradas ou descartadas da mão adversária antes de ser público.

---

## 14. Fila de animações (DEC-UI-012)

```
1. Comando enviado → Game Core resolve tudo na hora (estado final já definido)
2. Cada GameEvent do resultado vira um passo da fila, na ordem dos eventos:
   a. Início: atualização imediata da tela
   b. Animação (opcional, Fases 3–4: §14A e §14B)
   c. Fim: o que só acontece depois da animação
3. Depois do último evento do lote: verificação de escolha pendente
```

| Situação | Comportamento |
|---|---|
| Animação tocando | Camada transparente cobre a tela: comandos bloqueados |
| Clique durante a animação | Pula a animação atual (vai ao fim); o próximo passo começa normalmente |
| Eventos novos durante a animação | Entram no fim da fila (inclusive resolução automática de escolha sem alvos) |
| Troca de turno | A tela de passagem do Hot Seat só aparece depois das animações anteriores |
| Velocidade | `user://settings.cfg`, seção `[animacao]`, chave `velocidade`: 1 = normal, 2 = dobro, 0 = instantâneo |
| Testes automáticos (E2E) | Velocidade 0: a fila esvazia na hora, sem esperar quadros |
| Log da partida | Linhas `ANIM`: início, pulo e fim de cada animação |

A animação nunca decide nada: só mostra o que o Game Core já resolveu.

### 14A. Animações das ações (Fase 3, issue #34)

| Evento | Animação | Duração |
|---|---|---|
| `CardSummonedEvent` | A carta sai da posição que ocupava na mão e pousa na casa | 0,35 s |
| `CardMovedEvent` | A carta desliza da casa de origem para a de destino | 0,25 s |
| `CardAttackedEvent` | Investida até 60% do caminho; no impacto: corte e impacto, tremor e número de Poder perdido no alvo; volta; se o atacante perdeu Poder: impacto, tremor e número nele (retaliação) | ≈0,85 s |
| `DamageDealtToPlayerEvent` | O HUD do jogador atingido treme e mostra o dano | 0,45 s |
| `CardDestroyedEvent` | A carta encolhe e some sobre uma nuvem de fumaça; só então sai da casa | 0,5 s |
| Compra no início do turno | Depois de "Estou pronto", cada carta comprada sai do monte (verso) e entra na mão, uma após a outra | 0,35 s + 0,08 s por carta |

- O número sobre a carta é o **Poder perdido** (Poder antes − Poder depois; 0 se a unidade saiu do tabuleiro). Combate não tem evento de dano por unidade (KI-006).
- Efeitos, números e cartas fantasma ficam numa camada própria acima do tabuleiro e não bloqueiam cliques; a carta em movimento passa por cima das casas vizinhas.
- Cada passo termina no estado final do Core mesmo se for pulado ou instantâneo (velocidade 0).

### 14B. Animações de habilidades e estados (Fase 4, issue #36)

| Evento | Animação | Duração |
|---|---|---|
| `AbilityTriggeredEvent` | A carta de origem pulsa e o nome da habilidade flutua acima dela | 0,35 s |
| `UnitStunnedEvent` | Anel violeta e "Atordoado" sobre a carta, que pulsa; enquanto atordoada, um anel gira sobre a carta (some quando o atordoamento expira) | 0,45 s |
| `UnitHealedEvent` | Brilho de cura e "+N" em verde; o Poder é atualizado no brilho | 0,5 s |
| `AbilityDamageDealtEvent` | Explosão no elemento da carta de origem (Fogo, Água, Terra, Ar), "−N" e tremor; o Poder é atualizado no impacto | 0,45 s |
| `CardFusedEvent` | Os materiais (de onde estavam, mão ou tabuleiro) convergem para o destino e somem numa espiral; o resultado surge com um "pop" | ≈0,8 s |
| `CardDiscardedByAbilityEvent` | A carta descartada queima e some: a arte dela, se a mão é a do jogador da vez; o verso da facção junto à contagem da mão do oponente, se a mão está oculta | 0,5 s |
| Início do turno | Depois de "Estou pronto": faixa "Turno N — Jogador X" atravessa a tela; depois, a compra (§14A) | 1,1 s |
| `GameEndedEvent` | A tela de fim de jogo aparece em fade | 0,6 s |

- O dano de habilidade não informa a origem: a UI usa a habilidade que está sendo resolvida (último `AbilityTriggeredEvent` ou `TargetSelectedEvent`). Sem origem conhecida, usa o efeito de impacto.
- O descarte do oponente não revela a carta (DEC-UI-005).
- Log da partida: `ANIM   faixa "Turno N — Jogador X"` ao confirmar a passagem do Hot Seat.

## 15. Receitas de fusão — Fusion Atlas (Etapa 09C, DEC-ATL-001 a 005)

Tela exclusivamente informativa: nenhuma ação envia `GameCommand`, nenhuma altera partida, catálogo ou regras.

1. **Abrir e sair:** "Receitas de fusão" no menu principal abre a tela na facção Ordem, com o mapa inteiro enquadrado. "← Voltar ao menu" volta ao menu principal.
2. **Facção:** [Ordem] / [Destruição] mostram uma facção por vez. Ao trocar, mapa, filtros, busca e painel são recalculados; a seleção da outra facção é removida. A câmera é mantida (as duas facções têm o mesmo formato).
3. **Navegação:** roda do mouse aproxima/afasta na direção do cursor; arrastar com o botão esquerdo (ou do meio) move o mapa; "−"/"+" mudam o zoom no centro; "Restaurar vista" volta ao enquadramento inicial; "Centralizar" leva a câmera à seleção. Arrastar mais de 5 px não conta como clique.
4. **Seleção:** clicar numa carta a seleciona e destaca as receitas que a produzem com seus ingredientes, as receitas que a usam com o outro ingrediente e o resultado (DEC-ATL-005), e esmaece o resto. Clicar numa receita (losango, visível a partir do zoom intermediário ou quando destacada) destaca os dois ingredientes e o resultado. Clicar no fundo, "Limpar seleção" ou Esc limpa a seleção.
5. **Painel lateral:** cada nome de carta é um link que seleciona a carta e centraliza a câmera nela; o losango no início da linha seleciona a receita. Receitas de duas cópias mostram "×2"; Base+Base mista mostra "(escolha)".
6. **Busca:** ao digitar, até 12 cartas da facção e dos filtros atuais que contêm todas as palavras (nome, arquétipo, elemento, nível, tipo de Lendária, habilidade; sem acento nem maiúsculas). Clicar num resultado ou Enter (primeiro resultado) seleciona e centraliza. Esc fecha a lista.
7. **Filtros:** marcar opções mostra só o que passa (nada marcado = todos). Uma receita só aparece com os dois ingredientes e o resultado visíveis. Se a seleção ficar oculta, ela é limpa.
8. **Dica ao passar o mouse:** nome, nível, arquétipos, elementos e Poder da carta; tipo, ingredientes e resultado da receita.
