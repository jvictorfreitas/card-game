# Auditoria de integração Godot UI ↔ Game Core — Etapa 08C (3ª rodada)

- Data: 2026-12-03
- Commit auditado: `7ff266f` (working tree com `src/CardGame.Godot/scenes/MainMenu.tscn` modificado fora desta sessão; não inspecionado nem alterado)
- Godot 4.7.2 mono · .NET 9 · catálogo embarcado (432 cartas)
- Skills aplicadas: implement-feature (passos 1–3), run-tests, validate-gameplay-integration, validate-ui §9, validate-ability-interactions §7
- Escopo: **somente diagnóstico**. Nenhuma correção, refatoração, alteração de regra ou de teste foi feita. Etapa 08C **não** concluída.

## 0. Baseline e evidências coletadas

| Evidência | Tipo | Resultado |
|---|---|---|
| `dotnet build CardGame.slnx` | automatizada | exit 0 · 0 erros · 3 warnings preexistentes |
| `dotnet build src/CardGame.Godot/CardGame.Godot.csproj` | automatizada | exit 0 · 0 erros |
| `dotnet test tests/CardGame.Core.Tests` | automatizada | exit 0 · **314/314 aprovados** |
| **E1** — Probe Godot headless de roteamento de clique (projeto isolado no scratchpad, hierarquia idêntica a `BoardCell > CardView > MarginContainer > VBox > Label`, cliques injetados via `Viewport.PushInput`) | automatizada (Godot 4.7.2 real) | ver §0.1 |
| **E2** — Probe de Core (console no scratchpad referenciando `CardGame.Core`, `TurnEngine` real, `SeededRng(42)`, catálogo real) executando REG-001…REG-008 | automatizada | **todas as verificações aprovadas** — ver §0.2 |
| **E3** — Leitura e rastreamento de código (arquivos e métodos citados por linha) | estática | ver §1–§2 |
| Playtest manual após esta auditoria | manual | **não executado** — roteiros em §4 |

### 0.1 E1 — Resultado do probe de input (Godot real)

```
PanelContainer default mouse_filter=0 (0=STOP,1=PASS,2=IGNORE)
MarginContainer default mouse_filter=1 Label=2 Panel=0
click at (56, 76)  -> received by: ["CardView"]     ← centro da carta
click at (56, 40)  -> received by: ["CardView"]     ← topo da carta
click at (2, 76)   -> received by: ["BoardCell"]    ← margem de 4 px
```

Conclusão: com uma `CardView` dentro da célula, **a `BoardCell` só recebe clique na faixa de 4 px ao redor da carta**. O clique sobre a carta é consumido pela `CardView` (raiz `PanelContainer`, `mouse_filter = STOP` por padrão) e o sinal `CardClicked` das cartas do tabuleiro **não está conectado a nada**.

Script do probe (reproduzível; `godot --headless --path <dir>`):

```gdscript
var cell := Panel.new(); cell.size = Vector2(112,152); add_child(cell)
cell.gui_input.connect(func(e): if e is InputEventMouseButton and e.pressed: log.append("BoardCell"))
var cv := PanelContainer.new(); cell.add_child(cv)
cv.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
cv.offset_left = 4; cv.offset_top = 4; cv.offset_right = -4; cv.offset_bottom = -4
cv.gui_input.connect(func(e): if e is InputEventMouseButton and e.pressed: log.append("CardView"))
# + MarginContainer > VBoxContainer > Label ; cliques injetados com get_viewport().push_input(ev)
```

### 0.2 E2 — Resultado do probe do Core (resumo)

| Cenário | Resultado no Core |
|---|---|
| REG-001 invocar e mover no mesmo turno | OK (`CardSummoned`, `CardMoved`; só a unidade movida perde `CanMove`) |
| REG-002 mover duas unidades no mesmo turno | OK (B mantém `CanMove` após mover A) |
| REG-003 trocar turnos e mover unidade existente | OK (`CanMove`/`CanAttack` restaurados no turno 3) |
| REG-004 mover e atacar | OK; ataque direto OK quando `IsDirectAttackAvailable`; recém-invocada rejeitada ao atacar (regra GAME_RULES §3) |
| REG-005 fusão mão+mão (destino escolhido), campo+campo | OK |
| REG-006 Mago → PendingChoice → alvo inválido rejeitado (escolha mantida) → alvo válido → `UnitStunned` | OK |
| REG-007 continuar após a resolução (mover, encerrar turno) | OK |
| REG-008 fusão → movimento → combate → troca de turno | OK |

Conclusão: **o Game Core não é a origem de nenhum dos quatro bugs.** A falha está na camada de interação Godot.

---

## 1. Ocorrências

### BUG-PT-003 — Movimentação e seleção de unidades

**Causa raiz — CONFIRMADA (E1 + E3):** o clique sobre uma unidade não chega à `BoardCell`.
- `scripts/components/BoardCell.cs` `_GuiInput` é a única porta de entrada do tabuleiro → `SelectionController.OnCellClicked`.
- `scripts/GameScene.cs` `PlaceCardOnBoardAt` instancia `CardView` com `IsHandCard = false` cobrindo a célula (offsets 4 px) e **não conecta** `CardClicked`.
- `scenes/components/CardView.tscn`: raiz `PanelContainer` sem `mouse_filter` → `STOP`.
- Efeito: `TrySelectBoardCard` (modo `Idle`) quase nunca é chamado para células ocupadas. Destinos vazios funcionam (não têm `CardView`), por isso invocação e o *destino* do movimento funcionam.
- "A primeira unidade moveu": compatível com clique acidental na margem de 4 px, reforçado pelo deslocamento vertical do KI-002 (cliques registrados abaixo do ponto visual). **Hipótese** para o caráter intermitente; a causa do bloqueio está confirmada.

**Itens investigados e descartados (com evidência):**

| Item | Situação |
|---|---|
| Disponibilidade individual de movimento | Correta no Core (E2 REG-002). `ResolveMove` só altera `card.CanMove`. |
| Renovação por turno próprio | Correta (`TurnEngine.ExecuteEndPhase`, E2 REG-003). |
| Estado de seleção após troca de turno | `TurnStartedEvent` → `_selection.Cancel()`; modo volta a `Idle`. OK, exceto se em `PendingChoice` (ver PT-004). |
| Reconstrução do tabuleiro | `RebuildBoardPerspective` reatribui `DomainPos` e recria `CardView`; as `BoardCell` persistem, logo `CellClicked` permanece conectado. OK. |
| Referências obsoletas | Seleção de tabuleiro usa `BoardPosition` (não instância); `GameManager.State` é sempre lido no momento. OK. |
| Sinais duplicados | `CellClicked` conectado uma vez por célula; mão recriada com `QueueFree`; `EventsDispatched` removido em `_ExitTree`/`ClearSubscriptions`. Sem duplicação encontrada. |
| Bloqueio global | Nenhum no Core além de `PendingChoice`. Overlays ocultos não capturam input. |

**Problemas secundários (confirmados por leitura):**
- `SelectionController.HandleBoardTargetClicked` / `HandleSummonAttempt` descartam o `CommandResult` de `GameManager.Send` e chamam `Cancel()` → **rejeição silenciosa** (viola UI_INTERACTIONS §12).
- `GameManager.GetValidMoveDestinations` **reimplementa a regra de movimento** na UI (não verifica dono, fase nem `PendingChoice`).
- `CardView.Bind` escurece por `CanMove || CanAttack` e ignora `IsStunned` → unidade atordoada parece disponível.

**Por que a correção anterior foi insuficiente:** o commit `7ff266f` declarou PT-003 "resolvido como efeito colateral de PT-004" sem reproduzir o bug no Godot e sem teste da camada de interação. A suposição (bloqueio por `PendingChoice`) não explica o caso sem Mago em campo.

**Regressões necessárias:** REG-001, REG-002, REG-003 (§4). **Correção proposta:** F2, F3, F6 (§7). **Impacto:** a mesma causa afeta ataque, fusão com material em campo e seleção de alvos.

---

### BUG-PT-004 — Atordoamento não resolvido (bloqueante)

**Rastreamento ponto a ponto:**

| # | Etapa | Arquivo / método | Situação |
|---|---|---|---|
| 1 | OnEnter | `TurnEngine.ExecuteSummon` → `AbilityResolver.OnEnter` | OK (E2) |
| 2 | PendingChoice criada | `AbilityResolver.CreateStunChoice` | OK (E2: 1 alvo, `RequiredCount = 1`, dono P1) |
| 3 | UI detecta a escolha | `GameScene.OnEventsDispatched` → `CheckPendingChoice` → `PendingChoicePanel.Present` + `SelectionController.BeginPendingChoice` | OK (leitura) |
| 4 | **Seleção do alvo** | clique na unidade inimiga → **consumido pela `CardView`** → `HandlePendingChoiceClick` nunca executa | **INTERROMPIDO — confirmado (E1)** |
| 5 | Confirmação | `PendingChoicePanel` habilita "Confirmar" só com progresso = 1 → permanece desabilitado | consequência de 4 |
| 6–10 | Comando → validação → efeito → conclusão → GameState | `CommitPendingChoice` → `TurnEngine.ExecuteSelectTarget` → `ResolveSelection` → `ApplyStun` | OK quando alcançado (E2) |
| 11 | UI | `UnitStunnedEvent` → `UpdateBoardCard` | OK (leitura) |

**Ponto exato da interrupção:** etapa 4 (entrada de clique), antes de qualquer lógica de seleção.

**Segunda via de travamento — CONFIRMADA por leitura (`SelectionController.OnHandCardClicked`, ramo `default`):**
1. Em modo `PendingChoice`, o jogador clica numa carta da mão.
2. O ramo `default` muda o modo para `HandCardSelected` sem checar a escolha pendente. `_pendingChoice` continua definido, mas o modo saiu de `PendingChoice`.
3. `Cancel()` passa a ser permitido e zera `_pendingChoice`. `CommitPendingChoice` retorna cedo (modo ≠ `PendingChoice`).
4. O Core mantém `state.PendingChoice` e rejeita todo comando. Rejeições não disparam `EventsDispatched`, logo `CheckPendingChoice` nunca reabre o painel.
5. Resultado: **deadlock** com o painel visível, "Confirmar" inoperante e "Encerrar turno" rejeitado.

**Problemas adicionais:**
- Não há limite de seleção em `RequiredCount` nem desseleção. Excesso → Core rejeita por contagem → painel reiniciado.
- Escolha do jogador não ativo (ex.: Maldição Eterna) não aciona HotSeatOverlay (DEC-UI-005, UI_INTERACTIONS §8.4).
- Destaque `PendingTarget` é desenhado na borda da célula, quase totalmente coberta pela carta.

**Por que a correção anterior foi insuficiente:** o botão "Confirmar Seleção" corrigiu o auto-envio, mas o clique no alvo nunca chega ao controlador; a correção não foi validada manualmente antes de ser declarada.

**Regressões:** REG-006, REG-007. **Correção:** F2 (entrada), F3 (guardas de modo e limite de seleção). A `PendingChoice` não deve ser limpa artificialmente; a correção mantém o Core como única fonte.

---

### BUG-PT-007 — Fusão não inicia a prévia

**Causas (três, combinadas):**

**A — CONFIRMADA (E1 + E3): material em campo não é selecionável.**
- Primeira carta em campo: o clique não chega, o modo continua `Idle`. "Fundir" cai no ramo `default` de `BeginFusion` → `FusionFirstMaterial`.
- A "segunda carta" clicada vira o **Material 1**, e nada mais acontece.
- Material 2 em campo: o clique é consumido e nada acontece.

**B — CONFIRMADA (leitura): fluxo mão+mão inverte a ordem aprovada.**
- `SelectionController.EmitFusionCommand` entra em `FusionAwaitDestination` antes de qualquer prévia.
- A UI não dá instrução: só as células vazias da retaguarda mudam de borda.
- UI_INTERACTIONS §4B–4C define **prévia primeiro e destino depois**. A inversão foi introduzida pela correção de BUG-PT-006.
- Para o jogador, "nenhuma prévia aparece" é o comportamento observado.

**C — CONFIRMADA (leitura): estados frágeis no fluxo.**
- Em `FusionAwaitDestination`, clicar numa carta da mão cai no `default` e abandona a fusão silenciosamente.
- Sem retaguarda vazia, o modo fica sem saída visível.
- `CardView.SetVisualState` **nunca é chamado**: carta da mão selecionada ou "Material 1" não tem indicação visual (DEC-UI-007).

**Divergência registrada (não é a causa):**
- Campo+campo fixa o destino em `_fusionMat1Pos`.
- UI_INTERACTIONS §4C prevê escolha entre as duas posições originais (DEC-FUS-002).
- Precisa de decisão; ver §7, D-2.

DEC-UI-008 (promoção da carta pré-selecionada) está implementado corretamente em `BeginFusion` e será preservado.

**Por que a correção anterior foi insuficiente:** PT-006 foi corrigido criando um modo novo sem reconciliar com §4B. O modo `FusionAwaitDestination` não foi incluído nas guardas de `OnHandCardClicked`. Não houve validação manual.

**Regressões:** REG-005, REG-008. **Correção:** F2 (causa A), F3 (causa C), F4 (causa B, depende de D-1).

---

### BUG-PT-008 — Ataques indisponíveis

| Camada | Verificação | Resultado |
|---|---|---|
| Core: disponibilidade de ataque | `CombatResolver.ResolveAttack` | OK (E2) |
| Restrição de invocação | recém-invocada não ataca (GAME_RULES §3) | OK, regra correta. A UI destaca alvos mesmo assim (abaixo). |
| Restrição de fusão | resultado nasce com `CanAttack = false` | Comportamento do Core; não alterado |
| Posicionamento | só linha de frente; invocação vai à retaguarda → precisa mover antes | OK, mas mover também está bloqueado (PT-003) |
| Alcance / proteção da frente / Provocar | `GetValidTargets`, `ResolveAttack` (cobertos pela suíte) | OK |
| Consulta de alvos (UI) | `GameManager.GetValidAttackTargets` → `GetValidTargets` **não considera `CanAttack`, `IsStunned` nem o dono** | **Defeito:** destaca alvos que o Core rejeita |
| **Seleção do atacante** | clique na unidade própria consumido pela `CardView` | **INTERROMPIDO — confirmado (E1)** |
| **Seleção do alvo** | alvos são células ocupadas → clique consumido | **INTERROMPIDO — confirmado (E1)** |
| **Ataque direto** | `IsDirectAttackAvailable` existe em `GameManager`, mas **nunca é usado**; `GetValidTargets` não devolve célula vazia; clicar na célula vazia inimiga → `Cancel()` | **Não implementado na UI** (UI_INTERACTIONS §7) — confirmado |
| Envio do comando | `HandleBoardTargetClicked` | Resultado ignorado → falha silenciosa |
| Resolução | Core | OK (E2) |
| Atualização da interface | `GameScene.ProcessEvent` não trata `CardAttackedEvent`; sobrevivente com dano e atacante com `CanAttack = false` **não são re-renderizados** até a próxima troca de turno | **Defeito:** visual diverge do Core |

**Causa raiz:** entrada de clique (confirmada), somada à ausência do ataque direto e às consultas de UI incompletas. Nenhuma regra de combate precisa ser flexibilizada.

**Regressões:** REG-004, REG-008. **Correção:** F2, F5, F6.

---

## 2. Arquitetura atual de interação

### 2.1 Mapa de componentes

| Papel pedido | Implementação atual | Observações |
|---|---|---|
| Game Controller | `scripts/GameScene.cs` | Monta a cena, conecta sinais, processa `GameEvent` de forma incremental, gerencia `PendingChoice` e overlays |
| Interaction Controller | `ui/SelectionController.cs` | `enum Mode` + 9 campos soltos; depende de `GameManager.Instance` (estático) e de `BoardCell` |
| Board View | `BoardCell` ×20 em `GridContainer`; `ui/BoardCoordinates.cs` | `BoardCell.CurrentHighlight` é **lido como regra de decisão** pelo controlador |
| Card View | `scripts/components/CardView.cs` | `CardClicked` só conectado na mão; `SetVisualState` sem uso |
| Action Panel | `ActionPanel.cs` | Envia `EndPhaseCommand` diretamente (com feedback); "Cancelar" e "Fundir" delegam ao controlador |
| Fusion Preview | `FusionPreview.cs` | Modal; valida via `GameManager.PreviewFusion` (sem mutação) |
| Pending Choice Panel | `PendingChoicePanel.cs` | Informativo + "Confirmar" |
| Command Handlers | `GameManager.Send` → `TurnEngine.Execute` → `CombatResolver` / `FusionResolver` / `AbilityResolver` | Core puro |
| GameState | `CardGame.Core/Domain/GameState.cs` | Fonte única de verdade; OK |
| Turn System | `TurnEngine.ExecuteEndPhase` | OK |
| Event Dispatcher | `GameManager.EventsDispatched` (evento C#, só em sucesso) | Rejeições não notificam ninguém |
| Consultas de regra na UI | `GameManager.GetValidSummonPositions`, `GetValidMoveDestinations` (reimplementadas); `GetValidAttackTargets`, `IsDirectAttackAvailable` (delegam ao Core) | Duplicação de regras |

### 2.2 Diagrama

```
 Mouse
   │
   ▼
 ┌───────────────── Godot GUI input ─────────────────┐
 │ HandArea: CardView ──CardClicked──► OnHandCardClicked
 │ Board:    BoardCell ──CellClicked─► OnCellClicked ◄── só na margem de 4 px
 │           └─ CardView (STOP) ──CardClicked──► (nada) ✖  ← clique morre aqui
 │ ActionPanel: Fundir / Cancelar / Encerrar turno
 │ PendingChoicePanel: Confirmar ──► CommitPendingChoice
 │ FusionPreview: Confirmar ──► GameScene.OnFusionConfirmed
 └───────────────────────────────────────────────────┘
   │
   ▼
 SelectionController (Mode + campos)      lê ► BoardCell.CurrentHighlight (estado na View)
   │  consultas ► GameManager.GetValid* (parte reimplementada na UI)
   │
   ├─ Summon/Move/Attack ──► GameManager.Send ──► resultado IGNORADO
   ├─ FuseCommand ──► evento ──► GameScene.ShowFusionPreview ──► Send (com feedback)
   └─ SelectTarget ──► evento ──► GameScene.OnSelectTargetCommandReady ──► Send (com feedback)
                                   │
                                   ▼
                          TurnEngine.Execute(State, cmd)   ← Core (fonte única)
                                   │ sucesso
                                   ▼
                  GameManager.EventsDispatched(events)
                                   │
                                   ▼
          GameScene.ProcessEvent (atualização incremental por tipo de evento)
          └─ CheckPendingChoice ──► Panel.Present + BeginPendingChoice
```

### 2.3 Fluxo atual de um comando (ex.: mover)

1. Clique → `BoardCell._GuiInput` → `CellClicked` → `OnCellClicked` (só fora da carta).
2. `Idle` → `TrySelectBoardCard` → destaques a partir das consultas de `GameManager`.
3. Clique no destino → `HandleBoardTargetClicked` decide pelo **destaque da célula** → `Send(MoveCommand)`.
4. Sucesso: `EventsDispatched` → `CardMovedEvent` → `Cancel()`, limpa a célula de origem e cria uma `CardView` no destino. Falha: nada é exibido.
5. `Cancel()` de novo → `Idle`.

---

## 3. Problemas estruturais

| ID | Problema | Bugs explicados |
|---|---|---|
| **S1** | Roteamento de input do tabuleiro depende só da `BoardCell`; a `CardView` com `STOP` engole o clique | PT-003, PT-004, PT-007 A, PT-008 |
| **S2** | O controlador de interação não é uma máquina de estados explícita: transições espalhadas e o ramo `default` de `OnHandCardClicked` escapa de qualquer modo, inclusive `PendingChoice` e `FusionAwaitDestination`; não há tabela de transições, invariantes nem ponto único de troca de modo | PT-004 (deadlock), PT-007 C |
| **S3** | `SelectionController` acoplado a Godot (`GameManager.Instance`, `BoardCell`) → impossível testar fora do Godot; as três rodadas de correção não tiveram teste da camada que falha | todos (causa da recorrência) |
| **S4** | `CommandResult` ignorado em Summon/Move/Attack; o dispatcher só notifica sucesso | PT-003, PT-008 (falhas silenciosas) |
| **S5** | Regras duplicadas ou incompletas na UI (`GetValidSummonPositions`, `GetValidMoveDestinations`, consulta de ataque sem elegibilidade, ataque direto ausente); o Core não expõe uma consulta única de "ações legais" | PT-008 |
| **S6** | Atualização visual incremental por evento com cobertura parcial (`CardAttackedEvent`, sobreviventes com dano, `CanAttack`) em vez de re-renderizar a partir do `GameState` | PT-008, divergência visual |
| **S7** | O destaque da `BoardCell` funciona como segunda fonte de verdade do estado de interação (decide qual comando enviar) | fragilidade geral |
| **S8** | Fluxo de fusão diverge de UI_INTERACTIONS §4B–4C; `PendingChoice` do jogador não ativo sem HotSeat | PT-007 B, DEC-UI-005 |
| **S9** | Sem instrumentação de diagnóstico | recorrência |
| **S10** | BUG-PT-002/003/004/006/007/008 não estão em `KNOWN_ISSUES.md`; foram declarados corrigidos sem validação manual (viola validate-ui §9) | processo |

### 3.1 Uma máquina de estados explícita é necessária?

**Sim, evoluindo a estrutura existente, sem criar uma paralela.** O `SelectionController` já é o embrião correto: a UI não guarda estado de jogo próprio, apenas o estado de interação. Proposta:
1. Ponto único `TransitionTo(mode, reason)` com tabela de transições permitidas e guarda global "`state.PendingChoice != null` ⇒ só `PendingChoice` é permitido".
2. O estado de interação vive só no controlador; a `BoardCell` recebe um modelo de destaques e não é consultada para decidir comandos (remove S7).
3. Dependências injetadas: consultas ao Core e um sink de comandos/destaques no lugar de `GameManager.Instance`/`BoardCell`, para permitir xUnit (resolve S3).
4. Toda informação de regra vem do Core, nunca de cópias na UI (S5). O `GameState` continua sendo a única fonte de verdade de jogo.

Uma refatoração ampla **não** é necessária para desbloquear o playtest: F1 + F2 + F3 resolvem os bloqueios. A extração para testabilidade (F7) é recomendada, mas fica condicionada a autorização.

---

## 4. Cenários de regressão determinísticos

Em todos os casos o Core já passa (E2). Esses testes protegem o Core contra regressões futuras, mas **não falhariam hoje**. Testes que falham antes da correção só existem nas camadas de interação (b) e de input Godot (c).

| ID | (a) Core xUnit | (b) Interação (controlador puro, xUnit) | (c) Input Godot headless | (d) Roteiro manual |
|---|---|---|---|---|
| REG-001 | `Summon` → `Move` no mesmo turno; só a unidade movida perde `CanMove` | clique na carta da mão → célula → clique na **unidade** → destino ⇒ emite `SummonCommand` e depois `MoveCommand` | clique no **centro** da `CardView` chega a `OnCellClicked` | Invocar, clicar no centro da carta invocada, mover para a frente |
| REG-002 | Mover A e depois B; B continua com `CanMove` | após o `MoveCommand` de A, o modo volta a `Idle` e clicar em B gera destinos | dois movimentos via cliques no centro | Mover duas unidades no mesmo turno |
| REG-003 | Mover, encerrar o turno duas vezes, mover a mesma unidade | após `TurnStarted`: `Idle`, células com `DomainPos` da nova perspectiva, unidade selecionável | ciclo completo com HotSeat | Mover, passar dois turnos, mover a mesma unidade |
| REG-004 | Mover para a frente e atacar; ataque direto em coluna vazia; recém-invocada rejeitada | atacante sem `CanAttack` não gera destaque de alvo; ataque direto gera destaque e `AttackCommand` na própria coluna | clique em alvo inimigo ocupado e em célula de ataque direto | Unidade do turno anterior: mover e atacar; coluna vazia: ataque direto |
| REG-005 | Fusões mão+mão (destino escolhido), mão+campo, campo+campo | com carta selecionada → `BeginFusion` → segunda carta (mão **e** campo) ⇒ `FusionCommandReady`/prévia aberta conforme D-1; clique na mão em `FusionAwaitDestination` não abandona a fusão | clique em material no tabuleiro | Quatro combinações de origem, incluindo pré-seleção (DEC-UI-008) |
| REG-006 | Mago → `PendingChoice` → alvo inválido rejeitado → alvo válido → `UnitStunned` | `BeginPendingChoice`; clique na mão **não** sai do modo; limite = `RequiredCount`; `Commit` emite o `SelectTargetCommand` correto | clique no centro da unidade inimiga incrementa o progresso | Invocar Mago com 1 e com 2 inimigos; selecionar e confirmar |
| REG-007 | Após a resolução: mover e encerrar o turno com sucesso | após `Commit` com sucesso: `Idle`, painel oculto, ações disponíveis | — | Após atordoar, mover outra unidade e passar o turno |
| REG-008 | Fusão → movimento → combate → `EndPhase` | sequência completa de intenções ⇒ comandos na ordem, modo restaurado em cada passo | partida roteirizada com seed fixa | Sequência completa num turno; verificar o tabuleiro após cada ação |

Viabilidade de (c): E1 demonstrou que `Viewport.PushInput` funciona no Godot 4.7.2 headless. Requer um ponto de entrada com seed controlada (`GameManager.StartNewGame` usa hoje `Environment.TickCount`) e uma cena de teste. Ambos são alterações de código e ficam sujeitos a aprovação.

Onde (b)/(c) não forem automatizados, o roteiro (d) é obrigatório, com matriz V1–V10 de validate-gameplay-integration §6.

---

## 5. Instrumentação temporária proposta (não implementada)

**Mecanismo:** classe `InteractionTrace` no projeto Godot, ativa só em build de debug **e** com o argumento `--trace-interaction` (ou project setting `debug/trace_interaction`). Escreve em `GD.Print` e em `user://logs/interaction_trace.log`. **Nunca aparece na interface do jogador.** Não existe mecanismo de diagnóstico prévio além de `GD.Print` no `GameManager`, que será reaproveitado.

**Pontos de coleta:**

| Ponto | Campos |
|---|---|
| `BoardCell._GuiInput` / `CardView._GuiInput` | componente que recebeu o clique, índice da célula, `DomainPos` (diagnóstico direto de S1) |
| Troca de modo do `SelectionController` (ponto único) | turno, jogador ativo, modo anterior → atual, motivo |
| Seleção | `InstanceId` curto (8 caracteres) e `BoardPosition` da unidade selecionada |
| `GameManager.Send` (antes/depois) | comando, parâmetros, `IsSuccess`, motivo da rejeição, lista de tipos de evento, `PendingChoice` antes/depois (habilidade, dono, alvos, quantidade) |
| Após cada comando | para unidades **do jogador ativo** no tabuleiro: `CanMove`, `CanAttack`, `IsStunned` |

**Privacidade:**
- Cartas da mão: só quantidade e `InstanceId` curto da carta usada pelo jogador ativo.
- Nenhum nome ou definição de carta da mão adversária.
- O log não é exibido no jogo.
- A instrumentação é removível num único commit.

---

## 6. Avaliação de refatoração

- **Necessária agora (pequena e localizada):**
  - Entrada de clique (F2).
  - Guardas de modo e tratamento de resultados (F3).
  - Ataque direto e consulta de elegibilidade (F5).
  - Re-render a partir do estado (F6).
- **Recomendada (autorização própria):** extração do controlador para uma biblioteca pura com testes (F7). Sem ela, a recorrência tende a continuar: as três rodadas falharam por falta de teste na camada defeituosa.
- **Não recomendada:** reescrever `GameScene`/componentes, trocar eventos C# por sinais ou criar um segundo modelo de estado de jogo.

---

## 7. Plano de correção incremental (aguardando aprovação; cada passo é aprovável isoladamente)

| Passo | Conteúdo | Arquivos | Valida | Risco |
|---|---|---|---|---|
| **F0** | Registrar BUG-PT-003/004/007/008 em `KNOWN_ISSUES.md` (status `Reaberto`/`Reproduzido`, histórico das correções anteriores, evidências E1–E3); registrar PT-002/006 como `Aguardando validação manual` | `docs/KNOWN_ISSUES.md` | — | nenhum |
| **F1** | Instrumentação §5 | novo `ui/InteractionTrace.cs`; ganchos em `BoardCell`, `CardView`, `SelectionController`, `GameManager.Send` | log manual | baixo (só debug) |
| **F2** | Entrada de clique: `CardView` do tabuleiro com `mouse_filter = IGNORE` (raiz e `MarginContainer`), mantendo a mão inalterada; o clique passa a chegar à `BoardCell`. Alternativa: conectar `CardClicked` do tabuleiro a `OnCellClicked` (descartada por criar dois caminhos de entrada). Revalidar com o probe E1 antes de aplicar | `GameScene.PlaceCardOnBoardAt` ou `CardView.Bind`; `CardView.tscn` | REG-001…004/006 (c,d) | baixo; efeito colateral: hover passa a ser da célula |
| **F3** | Máquina de estados mínima no controlador existente: `TransitionTo`; guarda de `PendingChoice` em **todas** as entradas (mão, Fundir, células); `FusionAwaitDestination` protegido; limite de seleção em `RequiredCount` com desseleção; resultados de `Send` propagados (`CommandRejected` → `ActionPanel.ShowFeedback`, estado de interação restaurado); `SetVisualState` para a carta selecionada e o Material 1 | `SelectionController.cs`, `GameScene.cs` | REG-005/006/007 (b,d) | médio |
| **F4** | Fluxo de fusão conforme §4B–4C (depende de D-1/D-2) | `SelectionController.cs`, `FusionPreview.cs`, `GameScene.cs` | REG-005 | médio |
| **F5** | Ataque: consulta de elegibilidade no Core (consulta pura que já considera `CanAttack`, `IsStunned`, dono e fase, e inclui alvo de ataque direto); destaque `DirectAttack`; remover as cópias de regra de `GameManager` (`GetValidMoveDestinations`/`GetValidSummonPositions` passam a delegar a consultas do Core) | `CombatResolver` (novas consultas **somente leitura**, sem mudança de regra) + testes Core; `GameManager`, `SelectionController`, `BoardCell` | REG-004 | médio; toca o Core: precisa de testes de equivalência com `ResolveAttack`/`ValidateMove` |
| **F6** | Sincronização visual: após cada `EventsDispatched`, `RefreshBoard()` + `RefreshHuds()` a partir do `GameState` (Battle Log continua por evento); escurecimento considera `IsStunned` | `GameScene.cs`, `CardView.cs` | V8 de todos os cenários | baixo |
| **F7** *(autorização própria)* | Extrair a lógica de interação para uma biblioteca .NET pura (ex.: `src/CardGame.Interaction`), com interfaces de consulta e de saída, e criar `tests/CardGame.Interaction.Tests` com REG (b) | novo projeto + `.slnx` | REG (b) como testes que falham antes da correção | médio; altera a estrutura de projetos |
| **F8** *(autorização própria)* | Runner Godot headless de REG (c) com seed controlada | `GameManager.StartNewGame(seed)`; cena de teste | REG (c) | baixo |
| **F9** | `PendingChoice` de jogador não ativo com HotSeatOverlay (DEC-UI-005) | `GameScene.CheckPendingChoice` | §8.4 | baixo |

Ordem recomendada: **F0 → F1 → F2 → validação manual curta → F3 → F6 → F5 → F4 → F7/F8 → F9**. Se F7 for autorizado, executá-lo antes de F3 permite escrever primeiro os testes (b) que falham.

### Decisões necessárias

- **D-1 (fusão mão+mão):** UI_INTERACTIONS §4B–4C pede prévia antes do destino, mas `FusionResolver.Validate` exige `Target`. Opções:
  - (a) Prévia validada com a primeira posição vazia da retaguarda e, após "Confirmar", escolha de destino com instrução visível e revalidação no envio.
  - (b) Destino escolhido dentro da própria prévia (miniatura da retaguarda no modal).
  - (c) Manter destino → prévia e atualizar UI_INTERACTIONS, com instrução visível.
  - Recomendação: (a), que mantém o documento e o BUG-PT-006 corrigidos.
- **D-2 (fusão campo+campo):** permitir ao jogador escolher entre as duas posições originais (UI_INTERACTIONS §4C, DEC-FUS-002) ou manter o automático (posição do Material 1) e documentar.

---

## 8. Riscos de regressão

| Risco | Mitigação |
|---|---|
| F2 quebrar o clique de cartas da mão (mesma cena `CardView`) | aplicar `IGNORE` só quando `!IsHandCard`; REG-001 (mão → célula) |
| F2 remover o hover da carta no tabuleiro | aceitar o hover da célula ou propagar o estado visualmente; validar com validate-ui §7 |
| F3 bloquear a saída legítima de `PendingChoice` sem alvos | manter a regra DEC-ABL-002 (escolha não é criada pelo Core) e o auto-resolve atual |
| F5 alterar a semântica de combate ao mover consultas para o Core | consultas somente leitura; testes de equivalência entre consulta e `ResolveAttack`/`ValidateMove` para todas as posições |
| F6 recriar `CardView` a cada comando (custo/flicker) | 20 células, custo desprezível; reaproveitar a view existente via `Bind` |
| KI-002 (offset de DPI) mascarar a validação manual | validar em Display Scaling 100% primeiro; usar o log F1 para separar input deslocado de input consumido |
| Declarar resolvido sem validação humana | validate-ui §9: status final `Aguardando validação manual` até confirmação do Game Designer |

---

## 9. Execução aprovada — F0, F1, F2 (2026-12-03)

Aprovados pelo Game Designer: F0, F1, F2; decisões D-1 → **DEC-UI-009**, D-2 → **DEC-UI-010** (registradas em `OPEN_DECISIONS.md` e `UI_INTERACTIONS.md` §4C). A implementação de DEC-UI-009/010 pertence a F4, ainda não autorizado.

| Passo | Alteração | Arquivos |
|---|---|---|
| F0 | KI-003…KI-008 registrados (BUG-PT-003/004/007/008/002/006), com histórico das correções anteriores | `docs/KNOWN_ISSUES.md` |
| F0 | DEC-UI-009 e DEC-UI-010; §4C atualizado | `docs/OPEN_DECISIONS.md`, `docs/UI_INTERACTIONS.md` |
| F1 | `InteractionTrace` (debug + `--trace-interaction` ou `CARDGAME_TRACE_INTERACTION=1`; console e `user://logs/interaction_trace.log`) | novo `ui/InteractionTrace.cs` |
| F1 | Ganchos: recebimento de clique em `BoardCell`/`CardView`; `GameManager.Send` antes/depois (comando, parâmetros, resultado, motivo, eventos, PendingChoice antes/depois, `CanMove`/`CanAttack`/`IsStunned` das unidades do jogador ativo); modo antes/depois em cada entrada pública do `SelectionController` (wrappers sem mudança de comportamento) | `BoardCell.cs`, `CardView.cs`, `GameManager.cs`, `SelectionController.cs` |
| F2 | `CardView` que não é de mão (tabuleiro, prévia) usa `mouse_filter = IGNORE` na raiz e em toda a subárvore; cartas da mão mantêm `STOP` e o sinal `CardClicked` | `CardView.cs` (`IsHandCard` → `ApplyInputRouting`) |

**Evidências:**

| ID | Tipo | Resultado |
|---|---|---|
| Build `CardGame.slnx` e `CardGame.Godot.csproj --no-incremental` | automatizada | exit 0 · 0 erros · 0 warnings |
| `dotnet test tests/CardGame.Core.Tests` | automatizada | 314/314 aprovados |
| E1' — probe de input com a abordagem F2 | automatizada (Godot headless) | clique no centro/topo/margem da carta do tabuleiro → `BoardCell`; clique na carta da mão → `CardView` |
| **E4 — jogo real headless** (cópia do projeto no scratchpad + driver GDScript que injeta cliques no **centro** dos controles reais; `CARDGAME_TRACE_INTERACTION=1`) | automatizada (Godot 4.7.2 real) | ver abaixo |
| Validação humana | manual | **pendente** |

E4 — mesmo roteiro (invocar → clicar no centro da unidade → mover → clicar no centro da unidade movida):

```
ANTES (CardView.cs @ 7ff266f)
E2E step2: click CENTER of the now-occupied cell 17 (select unit)
                       ← nenhum INPUT BoardCell: clique consumido pela CardView
E2E step3: click center of front-row cell 12 (move)
INPUT  BoardCell Cell_12 pos=P1[1,2] highlight=None occupied=False
MODE   CellClick ...: Idle = Idle                ← nada a mover

DEPOIS (F2)
E2E step2: click CENTER of the now-occupied cell 17 (select unit)
INPUT  BoardCell Cell_17 pos=P1[0,2] highlight=None occupied=True
MODE   CellClick ...: Idle → BoardCardSelected | board=P1[0,2]
E2E step3: click center of front-row cell 12 (move)
INPUT  BoardCell Cell_12 pos=P1[1,2] highlight=ValidDestination occupied=False
CMD >> turn=1 active=Player1 phase=Action Move(player=Player1 from=P1[0,2] to=P1[1,2]) | pending(before)=none
CMD << Move OK events=[CardMoved] | pending(after)=none | result=Ongoing
UNITS  Player1: P1[1,2]#991e257e(mv=0 atk=0 stun=0)
MODE   ... BoardCardSelected → Idle
E2E step4: click CENTER of moved unit at cell 12
MODE   CellClick ...: Idle → BoardCardSelected | board=P1[1,2]
```

Observação de método: no headless, os cliques precisam ser injetados com `push_input(ev, true)` (coordenadas locais do viewport). Com coordenadas de janela, nenhum controle recebia input. Isso é um artefato do tamanho de janela em modo headless e **não** foi tratado como evidência sobre KI-002.

**Efeito colateral conhecido de F2:** o hover da própria `CardView` no tabuleiro deixa de existir. O hover passa a ser o da `BoardCell` (borda da célula). Será verificado na validação manual com validate-ui §7.

**Ainda não coberto por F2:**
- KI-004 via 2: clique na mão durante a escolha pendente (F3).
- KI-005 causas B/C (F3/F4).
- KI-006: ataque direto, elegibilidade e atualização visual (F5/F6).
- Rejeições silenciosas (F3).

### Roteiro de validação manual (F2)

Pré-requisito: Windows Display Scaling 100% (evita confundir com KI-002). Executar com `-- --trace-interaction` para manter o log.

1. REG-001: invocar uma carta → clicar no **centro** da carta invocada → destinos verdes aparecem → mover para a vanguarda.
2. REG-002: com duas unidades próprias, mover uma e depois a outra no mesmo turno.
3. REG-003: encerrar o turno duas vezes → clicar no centro de uma unidade existente → mover.
4. REG-004: unidade na vanguarda desde o turno anterior, com inimigo em alcance → clicar no centro → alvo vermelho → clicar no centro do inimigo → combate resolvido. (Ataque direto ainda indisponível.)
5. REG-006: invocar Mago com inimigo em campo → clicar no centro do inimigo → contador 1/1 → "Confirmar Seleção" → unidade atordoada → mover outra unidade (REG-007). **Não** clicar em cartas da mão durante a escolha (via 2 ainda aberta).
6. Fusão com material em campo: selecionar uma unidade → "Fundir" → clicar numa carta da mão → prévia abre.
7. Cartas da mão continuam selecionáveis; botões do ActionPanel funcionam.

## 10. Status

- KI-003 (BUG-PT-003) e KI-007 (BUG-PT-002): **Validado** pelo Game Designer em 2026-12-03 (§11.1).
- KI-004 (BUG-PT-004): **Aguardando validação manual** — P1–P3 aplicadas; regressões automatizadas aprovadas (§12).
- KI-005 (BUG-PT-007) e KI-006 (BUG-PT-008): **Em correção**, com validação parcial (§11.1).
- KI-008 (BUG-PT-006): **Aguardando validação manual** (depende de DEC-UI-009).
- Nenhum KI marcado como Encerrado. Validações registradas apenas com confirmação explícita do Game Designer.
- Próximos passos dependentes de aprovação: F3, F6, F5, F4 (implementar DEC-UI-009/010), F7/F8, F9.
- Etapa 08C: **não concluída**.

---

## 11. Validação manual de 2026-12-03 e diagnóstico definitivo do BUG-PT-004

### 11.1 Registro da validação manual (Game Designer)

Resultado: **11 de 16 critérios aprovados.** Build validado: commit `7ff266f` + F1 + F2 (working tree).

| # | Critério aprovado | KI relacionado |
|---|---|---|
| 1 | Seleção de unidades após troca de turno | KI-003 |
| 2 | Movimentação imediatamente após invocação | KI-003 |
| 3 | Movimentação individual de múltiplas unidades | KI-003 |
| 4 | Limite individual de movimento | KI-003 |
| 5 | Renovação de movimento | KI-003 |
| 6 | Ataque com unidades elegíveis | KI-006 |
| 7 | Movimento e ataque no mesmo turno | KI-006 |
| 8 | Abertura automática da prévia de fusão | KI-005 |
| 9 | Confirmação e escolha de destino da fusão (fluxo atual: destino → prévia) | KI-005, KI-008 |
| 10 | Representação de fusão inválida com ✕ | KI-007 |
| 11 | Seleção e confirmação visual de alvo de Atordoar | KI-004 (C0) |

Não aprovado e reportado: aplicação efetiva do atordoamento, conclusão da PendingChoice e continuidade da partida (KI-004). Os outros quatro critérios não aprovados não foram detalhados no retorno e precisam ser listados para registro.

Status atualizados em `KNOWN_ISSUES.md`:
- KI-003 e KI-007: **Validado**.
- KI-008: permanece **Aguardando validação manual** (critério DEC-UI-009 pendente).
- KI-005 e KI-006: **Em correção**, com validação parcial registrada.
- KI-004: **Reproduzido**, com causa raiz confirmada.

Não havia trace F1 da sessão manual: `user://logs/interaction_trace.log` contém apenas execuções automatizadas, porque a sessão rodou sem `--trace-interaction`. As evidências abaixo foram geradas por execução automatizada do jogo real.

### 11.2 Rastreamento após a confirmação do alvo

Cenário determinístico (E5): Mago Base (`base-Order-Mage-Water`) na mão de P1; Guerreiro inimigo (`base-Destruction-Warrior-Water`) em P2[1,2]; aliado em P1[0,4]. Jogo real em Godot 4.7.2 headless, cliques injetados no centro dos controles, trace F1 ativo.

| Pergunta | Resposta | Evidência |
|---|---|---|
| O comando de resolução é enviado ao Core? | **Sim** | `CMD >> ... SelectTarget(...)` |
| Identificadores corretos? | Jogador (`Player1` = `ActivePlayer` da escolha) correto; **lista de alvos vazia** | `SelectTarget(player=Player1 targets=[])` |
| Aceito ou rejeitado? | **Rejeitado** | `REJECTED reason="Invalid target selection."` |
| O handler encaminha os alvos ao resolvedor? | `TurnEngine.ExecuteSelectTarget` → `AbilityResolver.ResolveSelection` encaminha o que recebe; recebe 0 alvos | código + trace |
| A operação Stun é executada? | Não: `ResolveSelection` rejeita antes de `Continue` (contagem ≠ `RequiredCount`) | `AbilityResolver.ResolveSelection` |
| Estado persistido na instância correta? | Não se aplica (não executa); com C1 corrigido: sim, `UnitStunned` na instância alvo, `expires=3` | E5 "depois" |
| A resolução é retomada após receber os alvos? | Com C1 corrigido: sim (`Continue` → `ApplyStun`; sem efeitos restantes para o Mago) | E5, E6 |
| A PendingChoice é concluída? | Antes: não (`pending(after)=ability-mage`). Depois: sim (`pending(after)=none`) | E5 |
| Efeitos ou escolhas adicionais na fila? | Mago: nenhum (`Next = null`). Drenagem Vital: 2ª etapa criada e concluída corretamente | E6 |
| A interface recebe e apresenta o estado? | Antes: painel reaberto em 0/1 + mensagem de erro. Depois: painel oculto, overlay de atordoamento visível, ações normais | E5 |

**Ponto exato da interrupção:** `SelectionController.CommitPendingChoiceImpl` (`src/CardGame.Godot/ui/SelectionController.cs`):

```csharp
var cmd = new SelectTargetCommand(_pendingChoice.ActivePlayer, _selectedTargets.AsReadOnly()); // view sobre a lista
_mode          = Mode.Idle;
_pendingChoice = null;
_selectedTargets.Clear();            // ← esvazia a lista que o comando referencia
ClearHighlights();
SelectTargetCommandReady?.Invoke(cmd); // Core recebe 0 alvos
```

`List<T>.AsReadOnly()` não copia: devolve um `ReadOnlyCollection<T>` que referencia a lista original. O defeito foi introduzido no `7ff266f`, junto com o botão "Confirmar Seleção". Ficava mascarado por C0, porque o clique no alvo nunca chegava ao controlador. A suíte do Core não podia detectá-lo: ela constrói `SelectTargetCommand` com arrays próprios, e o defeito está na camada Godot, que não tem testes automatizados (S3).

### 11.3 Trace E5 (antes × depois)

```
ANTES (working tree atual)
INPUT  BoardCell Cell_7 pos=P2[1,2] highlight=PendingTarget occupied=True
MODE   CellClick ...: PendingChoice = PendingChoice | pendingTargets=1/1
CMD >> turn=1 active=Player1 phase=Action SelectTarget(player=Player1 targets=[]) | pending(before)=ability-mage owner=Player1 required=1 targets=[P2[1,2]]
CMD << SelectTarget REJECTED reason="Invalid target selection." | pending(after)=ability-mage ...
MODE   BeginPendingChoice ability=ability-mage: Idle → PendingChoice | pendingTargets=0/1
E2E    after confirm: enemy stunned=False | panelVisible=true confirmDisabled=true | feedback='Invalid target selection.'
CMD >> ... EndPhase(player=Player1) | pending(before)=ability-mage ...
CMD << EndPhase REJECTED reason="A pending target selection must be resolved first."

DEPOIS (C1 corrigido apenas na cópia de teste: _selectedTargets.ToArray())
CMD >> turn=1 active=Player1 phase=Action SelectTarget(player=Player1 targets=[90517a4d]) | pending(before)=ability-mage ...
CMD << SelectTarget OK events=[TargetSelected,UnitStunned] | pending(after)=none
E2E    after confirm: enemy stunned=True expires=3 pending=none | panelVisible=false | feedback=''
E2E    enemy StunnedOverlay visible=true
CMD << Move OK events=[CardMoved]                                 ← partida continua
CMD << EndPhase OK events=[TurnEnded,TurnStarted]
UNITS  Player2: P2[1,2]#90517a4d(mv=1 atk=1 stun=1)
INPUT  BoardCell Cell_12 pos=P2[1,2] ... ; Cell_13 highlight=None  ← atordoada: nenhum destino oferecido
CMD << EndPhase OK events=[TurnEnded,StunExpired,CardDrawn×5,TurnStarted]
E2E 7) turn 3 (P1): enemy stunned=False expires=0
```

### 11.4 Verificação do Core (E6, `TurnEngine` real)

| Item | Resultado |
|---|---|
| 1–2 Invocar Mago, PendingChoice (dono P1, 1 alvo) | OK |
| 3–5 Selecionar, confirmar, processar | OK (`TargetSelected, UnitStunned`) |
| 6 Atordoamento na instância correta (`expires = 3`) | OK |
| 7 PendingChoice concluída | OK |
| 8 Ações normais retomadas | OK |
| 9 Movimento bloqueado (turno 2) | OK ("Stunned units cannot move.") |
| 10 Ataque bloqueado (turno 2) | OK ("Stunned units cannot attack.") |
| 11 Sem retaliação | OK (dano no atacante = 0) |
| 12 Expira ao fim do próximo turno do controlador do alvo | OK (`StunExpired` no `EndPhase` do turno 2) |
| 13 Elegibilidade restaurada (turno 4) | OK (`CardMoved`) |
| Mago Avançado | OK (1 alvo) |
| Lendário especializado `leg-Order-Mage-Water` | OK (2 alvos; 1 de 2 rejeitado; duplicado rejeitado) |
| Alvos insuficientes | OK (`RequiredCount = min(2,1) = 1`, DEC-ABL-002) |
| Sem alvos | OK (sem PendingChoice; partida segue) |
| Rejeições: lista vazia, aliado, jogador errado | OK (escolha mantida, estado intacto) |
| Renovação (DEC-ABL-009) | OK (renova `expires` sem acumular) |
| Fada, Ruptura Mental, Drenagem Vital (2 etapas) | OK |

Conclusão: **a causa está exclusivamente na camada de interação (C1, C2, C3).** Nenhuma alteração de Core, regra ou balanceamento é necessária.

### 11.5 Plano de correção localizado (aguardando aprovação)

Arquivo único de produção: `src/CardGame.Godot/ui/SelectionController.cs`. Não toca movimentação, combate nem fusão.

| ID | Alteração | Causa |
|---|---|---|
| P1 | `CommitPendingChoiceImpl`: criar o comando com cópia (`_selectedTargets.ToArray()`) antes de limpar o estado | C1 |
| P2 | `OnHandCardClickedImpl`: retornar sem efeito quando `_mode == PendingChoice` (a mão não interage durante escolha obrigatória, DEC-ABL-003) | C2 |
| P3 | `HandlePendingChoiceClick`: ignorar cliques além de `RequiredCount`; clicar num alvo já selecionado o desmarca (volta a `PendingTarget`, progresso atualizado) | C3 |

Não incluído: HotSeat para escolha do jogador não ativo (F9, DEC-UI-005). Não afeta o Mago, cuja escolha pertence sempre ao jogador ativo.

### 11.6 Testes de regressão propostos

1. **Core (xUnit):** `tests/CardGame.Core.Tests/Integration/StunFlowRegressionTests.cs`. Fluxo completo via `TurnEngine` com os 13 passos e as variações da §11.4, incluindo "lista vazia rejeitada mantém a escolha" (a manifestação do bug na fronteira do Core). Passa hoje e protege o Core contra regressões.
2. **Camada de interação (detecta C1/C2/C3):** o `SelectionController` não é testável em xUnit (S3). Opções:
   - **(a) recomendada:** runner Godot headless versionado (F8 reduzido): `src/CardGame.Godot/e2e/` com cenário determinístico (`E2EScenario.cs`, só em debug) e driver GDScript (o mesmo de E5). Asserções: `SelectTarget` com 1 alvo, `UnitStunned`, painel oculto, overlay visível, ações seguintes OK, clique na mão durante a escolha não sai do modo. Execução: `godot --headless --path src/CardGame.Godot res://e2e/stun_flow.tscn` (exit ≠ 0 em falha). Pasta excluída da exportação.
   - **(b)** extração do controlador para biblioteca pura com testes xUnit (F7, escopo maior).
   - **(c)** só roteiro manual (sem proteção automatizada da camada que falhou três vezes; não recomendado).
3. **Manual:** roteiro do critério de aceitação de KI-004.

---

## 12. Correção do BUG-PT-004 — P1, P2, P3 (aprovada em 2026-12-03)

### 12.1 Alterações

Arquivo de produção único: `src/CardGame.Godot/ui/SelectionController.cs`. Sem mudança em Core, regras, balanceamento, movimentação, combate ou fusão.

| ID | Método | Alteração |
|---|---|---|
| P1 | `CommitPendingChoiceImpl` | `SelectTargetCommand` criado com `_selectedTargets.ToArray()` (cópia), não com `AsReadOnly()` (*view* esvaziada pelo `Clear()` seguinte) |
| P2 | `OnHandCardClickedImpl` | retorna sem efeito em `Mode.PendingChoice`: não sai do modo nem apaga os destaques de alvo (DEC-ABL-003) |
| P3 | `HandlePendingChoiceClick` | clique em alvo já selecionado o desmarca; cliques além de `RequiredCount` são ignorados |

A PendingChoice continua sendo concluída apenas pelo Core (`ResolveSelection`); não há limpeza artificial nem simulação de atordoamento na UI.

### 12.2 Testes de regressão

| Camada | Arquivo | Conteúdo | Resultado |
|---|---|---|---|
| Core (xUnit) | `tests/CardGame.Core.Tests/Integration/StunFlowRegressionTests.cs` | 12 testes via `TurnEngine` com definições reais do catálogo: fluxo Mago Base (passos 1–13), PendingChoice bloqueia gameplay, seleção vazia rejeitada (manifestação do bug na fronteira do Core), rejeições (aliado, id inexistente, jogador errado, duplicado), Mago Avançado, Lendário especializado (2 alvos, parcial rejeitado), alvos insuficientes, sem alvos, renovação (DEC-ABL-009), Fada / Ruptura Mental / Drenagem Vital | 12/12 aprovados |
| Interação Godot (E2E headless) | `src/CardGame.Godot/e2e/stun_flow.tscn` + `stun_flow.gd` + `E2EScenario.cs` | GameScene real, cliques no centro dos controles, asserções no Core e na UI; cenários Mago Base e Mago Lendário especializado | **34/34**, exit 0 |
| Prova de detecção | mesma cena numa cópia com P1–P3 revertidos (scratchpad) | — | **18 falhas, exit 1** |

Execução do E2E:

```
godot --headless --path src/CardGame.Godot res://e2e/stun_flow.tscn      # exit 0 = pass, 1 = fail
# trace opcional: CARDGAME_TRACE_INTERACTION=1
```

`E2EScenario` é usado só pelas cenas `res://e2e/*`, recusa execução fora de build de debug e não é referenciado pelo jogo. Ainda não existe `export_presets.cfg`; ao criá-lo, excluir `e2e/*` da exportação.

Limitação registrada no próprio E2E: no turno do controlador, a UI ainda destaca alvo de ataque para a unidade atordoada (KI-006, F5). O teste verifica que o Core rejeita o ataque (sem dano) e imprime `[INFO]`; não depende do destaque.

### 12.3 Evidências de execução

| Comando | Resultado |
|---|---|
| `dotnet build CardGame.slnx` | exit 0 · 0 erros · 0 warnings |
| `dotnet test tests/CardGame.Core.Tests` | exit 0 · **326/326** (314 anteriores + 12 novos) |
| E2E `res://e2e/stun_flow.tscn` | exit 0 · 34/34 |
| E2E com P1–P3 revertidos | exit 1 · 18 falhas |

### 12.4 Roteiro de validação manual (KI-004)

Executar com `-- --trace-interaction`, em Display Scaling 100%.

1. Com inimigo em campo, invocar Mago Base.
2. Durante a escolha, clicar numa carta da mão → nada muda (painel e destaques permanecem).
3. Clicar no inimigo (1/1) → clicar de novo (0/1, desmarcado) → clicar de novo (1/1).
4. "Confirmar Seleção" → painel fecha; inimigo com indicador de atordoamento; Battle Log "Unidade atordoada."
5. Mover outra unidade; encerrar o turno.
6. No turno do adversário, a unidade atordoada não oferece destinos. Um ataque com ela é rejeitado; a UI ainda destaca o alvo (KI-006).
7. Atacar a unidade atordoada no turno 1 (com unidade elegível) → sem retaliação.
8. Encerrar o turno do adversário → atordoamento removido no turno 3.
9. Se houver Mago Lendário disponível, verificar o limite de 2 alvos.

Status: KI-004 **Aguardando validação manual**. Não encerrado.
