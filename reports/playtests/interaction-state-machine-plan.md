# Etapa 08C — Plano: Interaction State Machine e regressões de combate

- Data: 2026-12-03
- Base: commit `7ff266f` + working tree (F1, F2, P1–P3, testes de regressão do Atordoar)
- Baseline: `dotnet build CardGame.slnx` exit 0, 0 warnings · `dotnet test` **326/326** · E2E `res://e2e/stun_flow.tscn` **34/34**
- Escopo desta entrega: **diagnóstico e plano**. Nenhum código de produção, teste ou documento de regra foi alterado nesta sessão; as reproduções rodaram em cópias no scratchpad.
- Complementa `reports/playtests/interaction-audit.md` (S1–S10, F1–F9, §11–§12).

---

## 1. Diagnóstico da arquitetura atual

### 1.1 Responsáveis pela interação hoje

| Responsabilidade | Onde está | Problema |
|---|---|---|
| Estado de interação | `ui/SelectionController.cs`: `enum Mode` (7 modos) + 9 campos soltos | Transições espalhadas em ~15 atribuições a `_mode`; nenhuma tabela de transições; guardas pontuais (P2) em vez de uma regra global |
| Decisão de qual comando enviar | `SelectionController` lendo `BoardCell.CurrentHighlight` | A cor de destaque da célula é uma segunda fonte de verdade (S7) |
| Consultas de regras para a UI | `GameManager.GetValidSummonPositions` e `GetValidMoveDestinations` (reimplementadas); `GetValidAttackTargets` → `CombatResolver.GetValidTargets` (sem elegibilidade do atacante); `IsDirectAttackAvailable` (nunca usado) | Regras duplicadas na UI e consultas incompletas (S5) |
| Envio de comandos | `SelectionController` (Summon/Move/Attack, resultado ignorado), `GameScene` (Fuse/SelectTarget, com feedback), `ActionPanel` (EndPhase, com feedback) | Três caminhos de envio, tratamento de rejeição inconsistente (S4) |
| Fluxo de PendingChoice | `GameScene.CheckPendingChoice` + `SelectionController.BeginPendingChoice` | Prioridade aplicada só após eventos de sucesso; inclui um "auto-resolve" com lista vazia que o Core sempre rejeita |
| Troca de turno / Hot Seat | `GameScene.ProcessEvent(TurnStartedEvent)` + `HotSeatOverlay` | Fora do controlador; o modo de interação não reflete "transição de turno" |
| Fim de jogo | `GameScene.ProcessEvent(GameEndedEvent)` → `GameEndPanel` | O controlador continua aceitando cliques por baixo do painel (protegido apenas pelo `mouse_filter` do overlay) |
| Atualização visual | `GameScene.ProcessEvent` incremental por tipo de evento | Cobertura parcial: `CardAttackedEvent` e o Regenerar não re-renderizam o tabuleiro (S6, causa do PT-013) |
| Fonte de verdade do jogo | `GameManager.State` (Core) | Correta: única. A UI não guarda estado de jogo próprio, apenas estado de interação |

### 1.2 Conclusão

O defeito estrutural não está no Core. A camada de interação mistura quatro responsabilidades num único arquivo acoplado ao Godot:
- estado de interação;
- consulta de regras;
- envio de comandos;
- sincronização visual.

Nada disso tem teste automatizado fora do runner E2E. Por isso as correções pontuais continuam gerando regressões.

---

## 2. Causas por ocorrência

Legenda: **C** = confirmada por execução · **L** = confirmada por leitura de código · **H** = hipótese · **NR** = não reproduzida.

Evidências desta sessão:
- **X1:** probe do Core via `TurnEngine` (catálogo real).
- **X2:** jogo real headless numa cópia no scratchpad, cliques no centro dos controles, trace F1.

### BUG-PT-008 — Regressão de ataques (reabre KI-006)

| Camada | Resultado | Evidência |
|---|---|---|
| Regra (Core) | Correta para atacante elegível: dano, destruição, excesso, consumo do ataque | X1, X2 |
| Consulta | **Defeito L:** `GetValidTargets` não considera `CanAttack`, `IsStunned`, dono, fase nem PendingChoice. A UI destaca alvos para atacante inelegível (recém-invocado, recém-fundido, que já atacou, atordoado) | X2: unidade atordoada com 1 alvo destacado |
| Interface | **Defeito L:** rejeição silenciosa (`SelectionController` ignora o `CommandResult`) | código |
| Interface | **Defeito C:** sem ataque direto (PT-010) e sem Alcance da retaguarda (PT-009) | X2 |
| Interface | **Defeito C:** o Poder exibido não muda após o combate (PT-013), então um ataque bem-sucedido parece não ter efeito | X2 |
| Regra (percepção) | **H:** os decks iniciais têm muitos Guerreiros com Provocar, que restringem alvos e bloqueiam ataque direto; regra correta, mas sem explicação na UI | X1 (direto bloqueado por Guerreiro adjacente) |

**Causa provável da "regressão":** a combinação de destaques enganosos, rejeição silenciosa e Poder desatualizado (todos C/L). Ataques com atacante elegível funcionam (X2).

**Pedido:** na próxima sessão manual, rodar com `-- --trace-interaction` para identificar o caso exato.

### BUG-PT-009 — Alcance (Dragão)

**C — Core diverge da regra escrita** (X1):

| Caso | Core atual | ABILITIES ("atacar unidades da retaguarda, sem ampliar alcance lateral nem ignorar proteção; não permite ataque direto da retaguarda") + escopo desta etapa |
|---|---|---|
| Dragão na **própria retaguarda** ataca | `GetValidTargets` → 0 alvos; `ResolveAttack` → "Only units in the front row can attack." | Deve poder atacar |
| Dragão na frente, alvo na retaguarda **protegida** | `GetValidTargets` inclui o alvo; o ataque é aceito | Proteção não pode ser ignorada |
| Ataque direto a partir da retaguarda | rejeitado (correto) | Deve continuar rejeitado |

A consulta considera o efeito contínuo (`HasRange`), mas com a semântica errada.

**Decisão necessária (D-3):** confirmar a interpretação "Alcance = atacar a partir da própria retaguarda, com os mesmos alvos e a mesma proteção da linha de frente; sem ataque direto da retaguarda". Isso remove o comportamento atual de ignorar a proteção. Retaliação do Dragão na retaguarda continua pendente em KI-001 e não será alterada.

### BUG-PT-010 — Ataque direto

- **Core correto (C, X1):** coluna vazia → `IsDirectAttackAvailable` = true. O ataque reduz o PV pelo Poder atual (20 → 18) e consome `CanAttack`. Unidades em outras colunas não bloqueiam. Guerreiro com Provocar ao alcance bloqueia (correto).
- **Interface (C, X2):** nenhuma célula é destacada e o clique na coluna vazia inimiga cancela a seleção. `IsDirectAttackAvailable` nunca é chamado pela UI.

### BUG-PT-011 — Ataque contra unidade atordoada

- **NR com atacante elegível (X1 e X2):** o ataque é aceito, o defensor recebe dano e não retalia (dano no atacante = 0). O Core não aplica restrições do atacante ao alvo.
- **H:** mesmas causas do PT-008: atacante inelegível com alvo destacado e rejeição silenciosa; o Poder desatualizado esconde o dano (X2: UI mostra 4, Core 2).

### BUG-PT-012 — Dano simultâneo

- **Core correto (C, X1 e X2):** Poder 2 contra Poder 6 → atacante destruído, defensor com dano 2 e Poder atual **4**, jogador atacante 20 → **16**, defensor sem dano de excesso.
- **Interface (C, X2):** a carta do defensor continua mostrando **6**. O problema é de apresentação (PT-013).

### BUG-PT-013 — Poder atual desatualizado

- `CardView.Bind` já usa `instance.CurrentPower`, o valor do Core, sem recalcular.
- **Causa C/L:** `Bind` só é chamado em invocação, movimento, fusão, troca de turno e em eventos de atordoamento, cura e dano de habilidade. **Combate** (`CardAttackedEvent` sem handler; sobreviventes não são reatualizados) e **Regenerar** (só emite `AbilityTriggeredEvent` + `UnitHealedEvent` em casos específicos) não atualizam a carta.
- `CardDetailsPanel` mostra "Poder: X (base Y)" calculado no momento da seleção e também não é atualizado.
- A `CardView` não exibe o Poder base.

### BUG-PT-014 — Travamento após fusão Dragão Ar Base + Demônio Água Avançado

| Verificação | Resultado |
|---|---|
| Resultado | `leg-Order-Demon-Water`, Poder 6, `ability-demon` (C, X1 e X2) |
| PendingChoice criada indevidamente? | **Não** (C): descarte aleatório sem escolha, `pending=none` |
| Travamento na UI | **NR** em 6 variantes (mão+mão com 0, 1, 2 e 5 cartas na mão adversária; campo+mão; mão+campo; as duas ordens de seleção). A partida continua e "Encerrar Turno" é aceito |
| **Defeito de regra (C + L)** | O Demônio descarta **1/2/3** por nível (`AbilityResolver` usa `AbilityRegistry.GetConventionalParam`); ABILITIES define **1/1/2**. Com 3+ cartas na mão adversária, o Lendário descarta **3**. O teste existente `AbilityResolverTests.Discard_Legendary_Discards2` afirma o valor incorreto (3) apesar do próprio nome |
| Hipóteses do travamento | **H1:** fusão com material em campo produz unidade sem movimento nem ataque (regra) e a ação de invocação/fusão é consumida; sem feedback, pode parecer travado. **H2:** no fluxo mão+mão atual, clicar numa carta da mão no passo de destino abandona a fusão sem aviso (KI-005 causa C). **H3:** materiais de facções diferentes → prévia inválida com confirmação desabilitada. Pedido: trace da sessão real |

A zona de remoção definitiva (`RemovedFromGame`) está preservada (C).

### UX-PT-006 — Quantidade de cartas no deck

`PlayerHUD.Refresh` não mostra o deck. `PlayerState.Deck.Count` está disponível no `GameState`. A contagem é pública; o conteúdo e a ordem não serão expostos.

### Pendências da última validação

| Item | Situação |
|---|---|
| Bloqueio de retaliação | Core C (X1, teste xUnit existente); E2E do combate o cobrirá |
| Habilidades sem alvos | Core C (`Mage_NoValidTargets_NoChoice_GameContinues`); falta o E2E |
| Habilidades com múltiplos alvos | Core C + E2E (Mago Lendário, `stun_flow`) |
| Partida completa sem bloqueios | Sem teste. Proposto em §7 (monkey test da máquina de estados + smoke E2E) |

---

## 3. Máquina de estados proposta

### 3.1 Princípios

1. **Separação de estados.** O *estado de domínio* (`GameState`: zonas, posições, ações, PendingChoice, turno, resultado) pertence só ao Core. O *estado de interação* (o que o jogador está selecionando) pertence só à máquina, que guarda **identificadores** (`InstanceId`, `BoardPosition`) e nunca cópias de regras.
2. **Core como autoridade.** Toda elegibilidade, alvo, destino e validação de fusão vem de uma **nova consulta somente leitura do Core** (`ActionQueries`, §5). A máquina não decide legalidade; só pergunta.
3. **Um único mecanismo.** A máquina substitui o `SelectionController`. Ao fim da migração, `SelectionController` e as consultas de `GameManager` são removidos.
4. **Testável sem Godot.** Biblioteca .NET pura `src/CardGame.Interaction` (depende só de `CardGame.Core`). O Godot vira um adaptador fino: traduz cliques em eventos de entrada e desenha um `InteractionView`.
5. **Sincronização determinística.** Após todo comando: re-render completo a partir do `GameState` e derivação do próximo estado por prioridade fixa (§3.5).

### 3.2 Estados (nomes adaptados ao fluxo validado)

O fluxo validado seleciona e mostra destinos no mesmo clique: carta da mão → destinos de invocação; unidade → destinos de movimento **e** alvos de ataque. Para preservar isso, `CardSelected` foi fundido com os estados de destino:

| Estado | Equivale a (pedido) | Contexto |
|---|---|---|
| `Idle` | Idle | — |
| `HandCardSelected` | CardSelected + SelectingSummonDestination | `HandCardId`, `SummonPositions` (Core) |
| `UnitSelected` | CardSelected + SelectingMoveDestination + SelectingAttackTarget | `UnitPos`, `MoveDestinations`, `AttackTargets`, `DirectAttackTarget?` (Core) |
| `SelectingFusionMaterial` | SelectingFusionMaterial | `Material1?` (id + origem), `Candidates` |
| `ShowingFusionPreview` | ShowingFusionPreview | `Material1`, `Material2`, `FusionValidation`, `ProvisionalTarget`, `DestinationOptions` |
| `SelectingFusionDestination` | SelectingFusionDestination | `Material1`, `Material2`, `DestinationOptions` (DEC-UI-009/010) |
| `SelectingAbilityTargets` | SelectingAbilityTargets | snapshot da `PendingChoice` (dono, habilidade, alvos válidos, quantidade), `Selected` (lista) |
| `ResolvingCommand` | ResolvingCommand | `Command`, `ReturnState` (para recuperação) |
| `TurnTransition` | TurnTransition | `NextPlayer`, `Reason` (troca de turno \| PendingChoice do jogador não ativo) |
| `GameOver` | GameOver | `GameResult` |

### 3.3 Diagrama

```
                         ┌──────────────────────── Cancel / clique vazio ────────────────────────┐
                         ▼                                                                       │
   ┌──────────────►  [Idle] ──ClickHand──► [HandCardSelected] ──ClickCell(destino)──┐           │
   │                  │  ▲                    │  ClickFuse                           │           │
   │        ClickUnit │  │ Cancel             ▼                                      │           │
   │                  ▼  │           [SelectingFusionMaterial]◄──ClickFuse (Idle)    │           │
   │           [UnitSelected] ─ClickFuse──►   │ material 2                           │           │
   │                  │ ClickCell(mover│atacar│direto)                               │           │
   │                  │                      ▼                                      │           │
   │                  │            [ShowingFusionPreview] ──Confirm (destino único)──┤           │
   │                  │                      │ Confirm (escolha necessária)          │           │
   │                  │                      ▼                                      │           │
   │                  │          [SelectingFusionDestination] ──ClickCell(destino)───┤           │
   │                  │                                                              ▼           │
   │                  └─────────────────────────────────────────────────►[ResolvingCommand]      │
   │                                                                     │ Ok        │ Fail      │
   │                                         Sync (prioridade §3.5) ◄────┘           └──► ReturnState
   │                                          │      │         │                    (reconsultado) ┘
   │            ┌─────────────────────────────┘      │         └───────────────┐
   │            ▼                                    ▼                         ▼
   │  [SelectingAbilityTargets] ─ConfirmTargets─► [ResolvingCommand]   [TurnTransition] ──Ready──┐
   │            ▲  (Cancel bloqueado se há alvos)                              │                  │
   │            └──── PendingChoice de outro jogador: TurnTransition primeiro ─┘                  │
   └─────────────────────────────────────────────────────────────────────────────────────────────┘
   Qualquer estado ── GameEnded ──► [GameOver] ── Restart/Menu ──► (nova partida) Idle
```

### 3.4 Eventos de entrada

`ClickHandCard(id)` · `ClickCell(pos)` · `ClickEmpty` · `ClickFuse` · `ClickCancel` · `ClickConfirmFusion` · `ClickCancelPreview` · `ClickConfirmTargets` · `ClickEndTurn` · `ClickReady` · `ClickRestart` · `ClickMainMenu` · internos: `CommandCompleted(result)`, `Synced`.

### 3.5 Sincronização e prioridade (após todo `CommandCompleted`)

1. **Re-render completo** a partir do `GameState`: tabuleiro, mão do jogador visível, HUDs com PV, mão e deck, painel de detalhes da seleção. O Battle Log continua sendo alimentado pelos eventos.
2. Próximo estado, nesta ordem:
   - `state.Result != Ongoing` → `GameOver`
   - `state.PendingChoice != null` → `SelectingAbilityTargets`; se o dono não for o jogador visível, `TurnTransition(Reason=PendingChoice)` antes (DEC-UI-005)
   - houve `TurnStartedEvent` → `TurnTransition(Reason=Turn)`
   - comando rejeitado → `ReturnState`, com o contexto reconsultado no Core; se a seleção deixou de existir ou não tem mais opções → `Idle`
   - caso contrário → `Idle`
3. **Invariante:** com `PendingChoice` ativa, nenhum evento de entrada além de `ClickCell` em alvo válido, `ClickConfirmTargets` e `ClickReady` (no handoff) produz efeito.

### 3.6 Entrada, saída, cancelamento e invalidação

| Estado | Ao entrar | Ao sair | Cancelamento |
|---|---|---|---|
| `HandCardSelected` | consulta `SummonPositions`; destaca destinos; detalhes da carta | limpa destaques | → `Idle` |
| `UnitSelected` | consulta movimento, ataque e direto; destaca | limpa | → `Idle` |
| `SelectingFusionMaterial` | destaca candidatos (mão e campo do jogador) | limpa | → `Idle` |
| `ShowingFusionPreview` | `FusionResolver.Validate` com destino provisório (DEC-UI-009); abre o modal | fecha o modal | → `Idle` (nenhuma ação consumida) |
| `SelectingFusionDestination` | destaca `DestinationOptions`; instrução visível | limpa | → `ShowingFusionPreview` (UI_INTERACTIONS §11: "Cancelar seleção de destino de fusão → prévia mantida") |
| `SelectingAbilityTargets` | mostra o painel e os alvos | oculta | **bloqueado** se há alvos válidos (DEC-ABL-003); clique em alvo selecionado desmarca; limite em `RequiredCount` |
| `ResolvingCommand` | envia o comando; bloqueia toda entrada | — | não cancelável |
| `TurnTransition` | oculta a mão e os detalhes; perspectiva (DEC-UI-004); overlay | revela a mão do jogador indicado | não cancelável |
| `GameOver` | `GameEndPanel` | — | só Restart/Menu |

**Invalidação após troca de turno:** `TurnTransition` descarta todo o contexto (ids, posições, materiais, destaques). Nenhum id da seleção anterior sobrevive.

**Recuperação após rejeição:** mensagem do `CommandResult.Error` traduzida no `ActionPanel`, sem alterar o tabuleiro, e retorno a `ReturnState` reconsultado.

### 3.7 Matriz de transições

| De \ Evento | ClickHandCard | ClickCell | ClickFuse | ClickCancel | ConfirmFusion | ConfirmTargets | ClickEndTurn | CommandCompleted |
|---|---|---|---|---|---|---|---|---|
| **Idle** | →HandCardSelected | unidade própria →UnitSelected; outra: — | →SelectingFusionMaterial | — | — | — | →Resolving(EndPhase) | — |
| **HandCardSelected** | mesma: →Idle; outra: →HandCardSelected | destino válido →Resolving(Summon); unidade própria →UnitSelected; outro →Idle | →SelectingFusionMaterial(M1=carta) (DEC-UI-008) | →Idle | — | — | →Resolving(EndPhase) | — |
| **UnitSelected** | →HandCardSelected | movimento →Resolving(Move); alvo →Resolving(Attack); direto →Resolving(Attack direto); outra unidade própria →UnitSelected; mesma →Idle; outro →Idle | →SelectingFusionMaterial(M1=unidade) | →Idle | — | — | →Resolving(EndPhase) | — |
| **SelectingFusionMaterial** | M1 vazio: M1=carta; M1 definido: mesma →Idle, outra →ShowingFusionPreview | unidade própria: idem; outro: — | →Idle | →Idle | — | — | — | — |
| **ShowingFusionPreview** | — | — | — | →Idle | válido + destino único →Resolving(Fuse); válido + escolha →SelectingFusionDestination; inválido: — | — | — | — |
| **SelectingFusionDestination** | — | destino válido →Resolving(Fuse); outro: — | — | →ShowingFusionPreview | — | — | — | — |
| **SelectingAbilityTargets** | — | alvo válido: seleciona/desmarca (limite) | — | — (bloqueado com alvos) | — | completo →Resolving(SelectTarget) | — (Core bloqueia) | — |
| **ResolvingCommand** | — | — | — | — | — | — | — | Ok →Sync(§3.5); Fail →ReturnState |
| **TurnTransition** | — | — | — | — | — | — | — | (ClickReady) →Idle ou SelectingAbilityTargets |
| **GameOver** | — | — | — | — | — | — | — | (Restart/Menu) |

"—" = ignorado: sem efeito, sem comando e registrado no trace. Todas as transições passam por `TransitionTo(next, reason)`.

---

## 4. Contrato com o Godot

- `InteractionView` (imutável, gerado pela máquina a cada transição):
  - destaques por `BoardPosition` (`Selected`, `ValidDestination`, `EnemyTarget`, `DirectAttack`, `FusionMaterial`, `PendingTarget`);
  - carta da mão selecionada;
  - painéis visíveis (prévia, escolha pendente, overlay, fim de jogo) com seus dados;
  - botões habilitados;
  - instrução textual;
  - mensagem de feedback.
- `IInteractionHost` (implementado no Godot): `Send(GameCommand) → CommandResult`, `State`, `Render(InteractionView)`.
- A `BoardCell` passa a ser só visual: o destaque vem do `InteractionView` e o clique é encaminhado como `ClickCell(DomainPos)`.

---

## 5. Arquivos afetados

| Arquivo | Mudança | Incremento |
|---|---|---|
| `src/CardGame.Core/Services/ActionQueries.cs` (novo) | Consulta somente leitura: `GetSummonPositions`, `GetMoveDestinations`, `GetAttackOptions` (alvos + direto, com elegibilidade e Alcance), `GetFusionDestinations` (DEC-UI-009/010). Reutiliza `CombatResolver.ValidateMove`/regras existentes, sem duplicar | B |
| `src/CardGame.Core/Services/CombatResolver.cs` | PT-009: ataque a partir da retaguarda com Alcance; sem ignorar proteção (após D-3) | B |
| `src/CardGame.Core/Services/AbilityResolver.cs` / `AbilityRegistry.cs` | Demônio 1/1/2 (PT-014) | B |
| `tests/CardGame.Core.Tests/Services/AbilityResolverTests.cs` | `Discard_Legendary_Discards2`: expectativa 3 → 2 (regra aprovada em ABILITIES; justificativa registrada) | B |
| `tests/CardGame.Core.Tests/Integration/CombatRegressionTests.cs` (novo) | PT-009…012 | A/B |
| `tests/CardGame.Core.Tests/Integration/DiscardRegressionTests.cs` (novo) | PT-014 | A/B |
| `tests/CardGame.Core.Tests/Services/ActionQueriesTests.cs` (novo) | equivalência consulta × comando | B |
| `src/CardGame.Interaction/` (novo projeto net9.0, ref. Core) | `InteractionStateMachine`, `InteractionState`, `InteractionInput`, `InteractionView`, `IInteractionHost` | C |
| `tests/CardGame.Interaction.Tests/` (novo, xUnit 2.9.3 já usado) | transições, integração com `TurnEngine` real, monkey test | C |
| `CardGame.slnx` | +2 projetos | C |
| `src/CardGame.Godot/CardGame.Godot.csproj` | `ProjectReference` para Interaction | C |
| `src/CardGame.Godot/scripts/GameScene.cs` | adaptador: encaminha cliques, aplica `InteractionView`, re-render completo | D/E |
| `src/CardGame.Godot/ui/SelectionController.cs` | **removido** ao fim de D | D |
| `src/CardGame.Godot/autoload/GameManager.cs` | remove `GetValid*`/`IsDirectAttackAvailable` (substituídos por `ActionQueries`) | D |
| `scripts/components/BoardCell.cs` | destaque `DirectAttack`; só visual | D |
| `scripts/components/ActionPanel.cs`, `FusionPreview.cs`, `PendingChoicePanel.cs`, `HotSeatOverlay.cs`, `GameEndPanel.cs` | eventos de entrada para a máquina; sem envio direto de comandos | D |
| `scripts/components/CardView.cs`, `CardDetailsPanel.cs` | Poder atual em destaque + base (PT-013) | E |
| `scripts/components/PlayerHUD.cs` (+ `.tscn`) | contagem do deck (UX-PT-006) | E |
| `ui/InteractionTrace.cs` | ganchos movidos para `TransitionTo` | C/D |
| `src/CardGame.Godot/e2e/*` | novos cenários E2E (§7) | A, D, F |

Nenhuma dependência externa nova.

---

## 6. Estratégia de migração

A migração é por fluxo. A cada passo existe **um único** dono da interação para aquele fluxo, e o `SelectionController` perde a responsabilidade correspondente no mesmo commit.

1. **C:** a máquina é construída e testada isoladamente, sem uso no jogo.
2. **D1:** o adaptador conecta a máquina para `Idle`/`HandCardSelected`/`UnitSelected` (invocação, movimento, ataque e direto); removem-se os ramos equivalentes do `SelectionController`.
3. **D2:** `SelectingAbilityTargets` (a mais crítica; o `stun_flow` existente vira a rede de segurança).
4. **D3:** fusão (`SelectingFusionMaterial` → `ShowingFusionPreview` → `SelectingFusionDestination`) com DEC-UI-009/010.
5. **D4:** `TurnTransition`, `GameOver` e reinício; remoção final do `SelectionController` e das consultas de `GameManager`.

Cada passo:
- mantém os E2E anteriores verdes;
- adiciona o E2E do fluxo migrado;
- passa por validação manual curta antes do próximo passo.

---

## 7. Testes de regressão

### 7.1 Core (xUnit) — incrementos A/B

| Teste | Situação esperada hoje |
|---|---|
| PT-012: 2 × 6 → atacante destruído, defensor Poder 4, atacante −4 PV, defensor 0 | passa (caracterização) |
| PT-011: atacar unidade atordoada → aceita, dano aplicado, sem retaliação | passa |
| PT-010: direto com coluna vazia; outras colunas ocupadas não bloqueiam; Provocar ao alcance bloqueia; PV − Poder atual; `CanAttack` consumido; retaguarda não ataca direto | passa |
| PT-009: Dragão na retaguarda ataca (mesma coluna e adjacentes); proteção respeitada; sem direto da retaguarda; atordoado/recém-invocado/já atacou não atacam | **falha hoje** → passa após B (com D-3) |
| PT-014: fusão real → `leg-Order-Demon-Water`, P6; descarte com 0/1/2/3/5 cartas → 0/1/2/2/2; sem PendingChoice; partida continua | **falha hoje** (3 descartes) → passa após B |
| `ActionQueries`: para estados aleatórios com seed, cada opção é aceita pelo comando correspondente e cada não-opção é rejeitada (movimento, ataque, direto, invocação) | novo, B |

### 7.2 Interaction State Machine (xUnit, sem Godot) — incremento C

Com `GameState` e `TurnEngine` reais e um host de teste:
- seleção e cancelamento;
- invocação;
- movimentação de múltiplas unidades;
- ataque convencional;
- ataque direto;
- Alcance;
- fusão válida e inválida;
- escolha de destino (mão+mão, campo+campo, mão+campo);
- habilidades com seleção obrigatória (Mago, Fada, Drenagem Vital em 2 etapas);
- habilidades sem alvos;
- habilidades com múltiplos alvos;
- comandos rejeitados (feedback + `ReturnState`);
- troca de turno (invalidação do contexto);
- PendingChoice do jogador não ativo;
- fim de jogo e reinício.

**Monkey test** (partida completa sem bloqueios): seeds fixas, entradas aleatórias escolhidas entre as opções do `InteractionView`, até `GameOver` ou limite de turnos. Invariantes verificadas a cada passo:
- nunca ficar sem entrada válida;
- PendingChoice sempre resolvível;
- nenhum comando enviado fora de `ResolvingCommand`.

### 7.3 Integração Godot (E2E headless) — incrementos A, D, F

| Cena | Cobertura |
|---|---|
| `stun_flow` (existente) | mantida em todos os incrementos |
| `combat_flow` | ataque convencional; Poder exibido = Core após o dano (PT-012/013); ataque a unidade atordoada sem retaliação (PT-011); ataque direto com destaque explícito (PT-010); Dragão na retaguarda (PT-009); atacante inelegível sem destaque + feedback |
| `fusion_flow` | mão+mão (prévia com primeira posição livre → destino), campo+campo (escolha entre as duas), mão+campo, inválida (✕), cancelamento; Demônio Lendário com 0/1/2/5 cartas; partida continua |
| `ability_flow` | sem alvos; múltiplos alvos; Drenagem Vital 2 etapas; escolha do jogador não ativo com HotSeat |
| `turn_flow` | troca de turno invalida a seleção; deck no HUD atualizado após a compra; privacidade (mão adversária oculta) |
| `match_smoke` | partida completa por cliques guiados pelo `InteractionView` até o fim, sem bloqueio; exit code |

**Em A:** os E2E de caracterização dos bugs atuais são criados marcados como "falha esperada" e passam a obrigatórios conforme cada correção entra.

---

## 8. Riscos técnicos

| Risco | Mitigação |
|---|---|
| Regressão em fluxos já validados (11 + 8 critérios) | migração por fluxo; E2E existentes obrigatórios; validação manual curta por passo |
| `ActionQueries` divergir de `ResolveAttack`/`ValidateMove` | reutilizar os mesmos validadores; teste de equivalência com seeds |
| PT-009 alterar semântica de combate | só após D-3; KI-001 (retaliação) intocado |
| Correção do Demônio afetar simulações (taxa de descarte) | é correção de bug contra regra aprovada, não balanceamento; registrar em KNOWN_ISSUES e reexecutar o simulador para atualizar a baseline |
| Mudança de expectativa em teste existente (`Discard_Legendary_Discards2`) | justificada pela regra aprovada em ABILITIES (G04); registrada no relatório |
| Re-render completo causar flicker ou custo | 20 células; reaproveitar `CardView` com `Bind` |
| Godot carregar o novo assembly `CardGame.Interaction` | mesmo padrão da referência ao Core (já funciona); validar com build Godot + E2E |
| Dois mecanismos convivendo durante D | cada fluxo migrado é removido do `SelectionController` no mesmo commit; checklist por passo |
| Causa do PT-014 ainda desconhecida | E2E `fusion_flow` + trace na próxima validação manual; KI permanece aberto |
| HotSeat para PendingChoice do jogador não ativo mudar o fluxo validado | coberto por E2E e validação manual específica |

---

## 9. Plano incremental

| Inc. | Conteúdo | Critério de aceitação | Evidência |
|---|---|---|---|
| **A** | Registrar em KNOWN_ISSUES: KI-006 reaberto (PT-008), novos KI para PT-009…PT-014 e UX-PT-006. Testes de caracterização Core (passam onde o Core está certo; PT-009/PT-014 marcados como falha conhecida) e E2E de caracterização | Cada bug com KI, causa (C/L/H/NR), reprodução e teste | `dotnet test`, E2E, trace |
| **B** | Core: Demônio 1/1/2; Alcance (após D-3); `ActionQueries` + testes de equivalência | Suíte completa verde; testes PT-009/PT-014 verdes; nenhuma outra expectativa alterada além de `Discard_Legendary_Discards2` | `dotnet test`; simulador reexecutado (registro) |
| **C** | `CardGame.Interaction` + testes de transição + monkey test | Todos os testes da §7.2 verdes; nenhum uso no jogo ainda | `dotnet test` dos dois projetos |
| **D1–D4** | Migração por fluxo (§6); remoção do `SelectionController` e das consultas de `GameManager` em D4 | E2E do fluxo + `stun_flow` verdes; validação manual curta por passo | E2E, trace, checklist manual |
| **E** | Re-render completo; Poder atual + base (`CardView`, `CardDetailsPanel`); deck no HUD; feedback de rejeição | `combat_flow` verifica Poder = Core; `turn_flow` verifica deck; validate-ui §1–§2 | E2E, screenshots manuais |
| **F** | Regressão completa: Core + Interaction + todos os E2E + `match_smoke`; validação manual pelo Game Designer | Tudo verde; KI movidos para "Aguardando validação manual"; nada encerrado sem confirmação | relatório final |

### Atualização documental proposta (aplicada após aprovação, por incremento)

| Documento | Proposta |
|---|---|
| `docs/ARCHITECTURE.md` | Projeto `CardGame.Interaction`; separação entre estado de domínio (Core) e estado de interação (máquina); `ActionQueries` como única fonte de opções legais |
| `docs/INTERACTION_STATE_MACHINE.md` (novo) | §3 deste plano: estados, contexto, entradas, matriz, sincronização, prioridade, invariantes |
| `docs/UI_INTERACTIONS.md` | Fluxos referenciando estados; ataque direto com alvo explícito; Alcance; destino de fusão (DEC-UI-009/010); feedback de rejeição |
| `docs/UI_DESIGN.md` | Poder atual + base na `CardView`; deck no HUD; destaque `DirectAttack` |
| `docs/KNOWN_ISSUES.md` | KI-006 reaberto (preservando o ID); novos KI-009…KI-014 (PT-009…PT-014) e KI-015 (UX-PT-006) |
| `docs/ACCEPTANCE_CRITERIA.md` | Critérios da etapa 08C: máquina de estados, E2E obrigatórios, partida completa sem bloqueio |
| `docs/CONTEXT_MAP.md` | `INTERACTION_STATE_MACHINE.md` nas etapas 07/08 e na regra transversal |
| `docs/OPEN_DECISIONS.md` | D-3 (Alcance), se aprovada |
| `.ai/skills/validate-gameplay-integration.md` | V3/V9 referenciando os estados da máquina; E2E obrigatórios por fluxo |
| `.ai/rules/guardrails.md` | G03: a UI não mantém estado de jogo nem regras; interação só via `CardGame.Interaction`; mudanças de interação exigem teste de transição + E2E |

---

## 10. Decisões necessárias antes de implementar

- **D-3 (PT-009, Alcance):** confirmar "Dragão com Alcance pode atacar a partir da própria retaguarda, com os mesmos alvos e a mesma proteção da linha de frente; não ignora proteção; sem ataque direto da retaguarda". Implica remover o comportamento atual de atacar a retaguarda protegida a partir da frente.
- **D-4 (PT-014, Demônio):** confirmar que a correção 1/1/2 segue ABILITIES (bug, não balanceamento) e autorizar a mudança da expectativa de `Discard_Legendary_Discards2` (3 → 2).
- **D-5 (estrutura):** autorizar os novos projetos `src/CardGame.Interaction` e `tests/CardGame.Interaction.Tests` na solução (sem dependências externas).
- **D-6 (HotSeat da PendingChoice do jogador não ativo):** incluir em D2 (recomendado, DEC-UI-005) ou adiar.

---

## 11. Decisões do Game Designer (2026-12-03)

- **D-3 aprovada → DEC-ABL-010** (Alcance a partir da própria retaguarda, com proteção; sem ataque direto da retaguarda).
- **D-4 aprovada → DEC-ABL-011** (Demônio 1/1/2 é correção de bug). Hipótese do Game Designer: o travamento pode vir de tentar descartar mais cartas do que a mão adversária tem. Situação: `ExecuteDiscard` já limita a `min(quantidade, mão)`, e as execuções X1/X2 com 0, 1, 2, 3 e 5 cartas não travaram. A hipótese continua aberta para o registro de diagnóstico da próxima sessão manual, e os testes do incremento A cobrem exatamente esses casos.
- **D-5 aprovada → DEC-ARQ-001.**
- **D-6 adiada → DEC-UI-011** (fora de D2).
- Início da implementação (incremento A em diante): aguardando autorização explícita.
