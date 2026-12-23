# Known Issues

Registro de bugs, anomalias e comportamentos pendentes de classificação.
Atualizar via run-playtest §5. Não corrigir sem autorização; não fechar sem evidência.
Bugs de interface, entrada do mouse, renderização e interação com Godot exigem validação manual explícita do Game Designer — build verde e testes unitários não são evidência suficiente para encerramento.

## Formato de registro

```
### KI-NNN — <Título>
- Classificação: bug | decisão de design pendente | hipótese de balanceamento
- Severidade: bloqueante | crítico | moderado | cosmético
- Status: Reportado | Reproduzido | Em correção | Aguardando validação manual | Validado | Encerrado | Reaberto
- Versão afetada: <ex.: v0.1.0-alpha, commit abc1234>
- Detectado em: <sessão ID, run ID ou teste unitário>
- Descrição: <comportamento observado vs. comportamento esperado segundo a regra>
- Passos de reprodução: <seed, política/jogador, sequência de ações, resultado>
- Evidência: <caminho de screenshot / log / teste unitário>
- Referência de regra: <documento e seção>
- Histórico de correções: <quando Reaberto: listar tentativas anteriores com data/commit e resultado>
- Resolução: <quando Validado ou Encerrado: commit/config aplicada + confirmação explícita do Game Designer>
```

**Classificação:**
- `bug`: viola uma regra aprovada em GAME_RULES, FUSION_RULES ou ABILITIES.
- `decisão de design pendente`: comportamento previsto pelas regras atual, mas candidato a revisão.
- `hipótese de balanceamento`: funciona corretamente, mas pode representar desequilíbrio.

**Severidade:**
- `bloqueante`: impede partida de ser concluída ou reproduzida.
- `crítico`: viola invariante de jogo ou regra central.
- `moderado`: comportamento incorreto mas contornável.
- `cosmético`: visual ou de log apenas.

**Status — ciclo de vida:**
- `Reportado`: problema identificado e registrado; aguarda reprodução ou análise.
- `Reproduzido`: comportamento confirmado como reproduzível; causa raiz em análise.
- `Em correção`: correção em andamento; código-fonte ou configuração sendo modificado.
- `Aguardando validação manual`: correção aplicada; requer confirmação por execução visual ou interação humana. Bugs de interface, entrada do mouse, renderização e interação com Godot **não avançam para Validado ou Encerrado sem esta etapa**. Build verde e testes unitários não substituem validação manual.
- `Validado`: Game Designer confirmou explicitamente que o problema não se reproduz após a correção.
- `Encerrado`: problema resolvido com evidência registrada; entrada movida para §Histórico resolvido.
- `Reaberto`: problema ressurgiu após correção anterior. **Preservar o identificador KI-NNN original; não criar novo KI.** Registrar tentativa anterior em §Histórico de correções; reabrir com nova análise de causa raiz.

**Regras de transição:**
- Apenas o Game Designer pode confirmar a transição para `Validado` ou `Encerrado`.
- Correção aplicada avança de `Em correção` para `Aguardando validação manual`; nunca direto para `Validado`.
- Bugs de interface, entrada do mouse, renderização e interação com Godot: `Aguardando validação manual` é obrigatório mesmo com build verde e testes unitários passando.
- Se o problema persistir ou regredir após uma correção: status → `Reaberto`; documentar a tentativa anterior no campo `Histórico de correções`.

---

## Decisões pendentes conhecidas

### KI-001 — Retaliação: alcance e proteção para defensor convencional na retaguarda
- Classificação: decisão de design pendente → decidida em 2026-12-16 (DEC-ABL-014)
- Severidade: moderado
- Status: Aguardando validação manual — decisão aprovada e correção aplicada no Core em 2026-12-16 (issue GitHub #2); testes unitários e E2E headless aprovados
- Versão afetada: v0.1.0-alpha, commit b8b2996
- Detectado em: análise de regras pré-implementação
- Descrição: A regra não especificava se defensor convencional na retaguarda pode retaliar. O Core permitia que qualquer defensor não atordoado na mesma coluna ou adjacente retaliasse, inclusive na retaguarda, sem verificar a linha do defensor nem a proteção do atacante. Esperado (DEC-ABL-014): o defensor só retalia se alcançar o atacante como num ataque — da linha de frente, ou da retaguarda com Alcance; mesma coluna ou adjacente; atacante não protegido.
- Passos de reprodução: atacante Poder 2 na frente P1[1,2]; defensor convencional Poder 5 em P2[0,2] com P2[1,2] vazio; atacar. Antes: atacante destruído por retaliação e excesso 3 ao P1. Esperado: atacante sem dano.
- Evidência: `CombatResolverTests` §"Retaliation — row and reach" (falham no código anterior, aprovados após a correção).
- Referência de regra: GAME_RULES.md ("Retaliação ... exceto atordoadas ou fora do alcance"); DEC-ABL-010; DEC-ABL-014.
- Histórico de correções:
  - 2026-12-16 (branch `fix/ki-001-retaliacao-alcance`): `CombatResolver.ExecuteUnitAttack` calcula a retaliação com `CanAttackFromPosition` + `IsReachable` a partir do defensor. Testes: `Retaliation_BackRowConventionalDefender_DoesNotRetaliate`, `Retaliation_BackRowRangeDefender_Retaliates`, `Retaliation_BackRowRangeDefender_AdjacentColumn_Retaliates`, `Retaliation_BackRowRangeDefender_Stunned_DoesNotRetaliate`, `Retaliation_AgainstUnprotectedBackRowAttacker_DefenderRetaliates`, `Retaliation_AgainstProtectedBackRowAttacker_NoRetaliation`, `Retaliation_ProtectedBackRowAttacker_AdjacentColumnProtectorCounts`, `Retaliation_BackRowDragonVsBackRowDragon_Retaliates`, `Retaliation_DefenderThatCannotAttackThisTurn_StillRetaliates`.
- Critérios de aceitação: em partida, atacar defensor convencional exposto na retaguarda não causa dano ao atacante; atacar Dragão na retaguarda causa retaliação; Dragão atacando da retaguarda protegido por aliado não sofre retaliação; confirmação do Game Designer.
- Resolução: —

---

## Bugs confirmados

### KI-002 — Desalinhamento vertical entre área visual e área de interação do mouse
- Classificação: bug
- Severidade: bloqueante (impede uso da interface durante playtest humano)
- Status: Encerrado — Game Designer, 2026-12-17 (issue GitHub #3): o critério de validação por resolução, escala do Windows e modo standalone não se aplica mais. Correções A+B em `project.godot` mantidas; nos playtests de 2026-12-16 e 2026-12-17 (cerca de 400 cliques) nenhum clique fora da posição visual
- Versão afetada: v0.1.0-alpha (Godot 4.7, commit atual)
- Detectado em: etapa 08C — Preflight Check / Playtest humano
- Descrição: Ao posicionar o cursor diretamente sobre um botão, o clique não é registrado. Posicionando o cursor **abaixo** do botão, a interação funciona. Indica deslocamento positivo no eixo Y entre coordenadas visuais e coordenadas de entrada: a área de detecção de clique está abaixo da área renderizada.
- Passos de reprodução: (1) Abrir projeto no Godot Editor 4.7. (2) Executar o jogo no modo embutido (F5). (3) Posicionar cursor diretamente sobre qualquer botão da MainMenu ou ActionPanel. (4) Observar que o clique não registra. (5) Mover cursor ~20–60px abaixo do botão e clicar — interação registrada.
- Evidência: observação direta durante playtest; sem screenshot disponível.
- Referência de regra: —
- Resolução: Opções A e B aplicadas em `project.godot`: `window/stretch/aspect="keep"` e `window/dpi/allow_hidpi=true`. Opção C (CanvasLayer→Control em MainMenu) em avaliação se persistir após validação.

**Análise técnica:**

Arquivos inspecionados:
- `src/CardGame.Godot/project.godot`
- `src/CardGame.Godot/scenes/MainMenu.tscn`
- `src/CardGame.Godot/scripts/MainMenu.cs`
- `src/CardGame.Godot/scenes/GameScene.tscn`

Configurações identificadas:
| Parâmetro | Valor | Status |
|---|---|---|
| `window/stretch/mode` | `"canvas_items"` | Definido |
| `window/stretch/aspect` | *(ausente)* | **Omitido — padrão implícito `"keep"`** |
| `display/window/dpi/allow_hidpi` | *(ausente)* | **Omitido — DPI não declarado** |
| `window/size/viewport_width` | `1920` | Definido |
| `window/size/viewport_height` | `1080` | Definido |
| Root de `MainMenu.tscn` | `CanvasLayer` | **Atípico — ver hipótese 2** |
| Root de `GameScene.tscn` | `Control` | Correto |

**Hipótese principal (alta confiança): Windows Display Scaling + modo embutido do Editor**

No Windows 11 com escala de exibição ≥ 125%, o Godot Editor executa em modo HiDPI (pixels físicos). Ao rodar o jogo embutido no editor:

1. O tamanho do viewport de jogo é informado ao motor em **pixels físicos** (ex.: 1280 × 720 físicos).
2. O canvas transform do modo `canvas_items` é calculado com base nesses pixels físicos: `Scale(1280/1920, 720/1080) = Scale(0,667, 0,667)`.
3. Porém, os eventos de mouse chegam via `WM_MOUSEMOVE` em **coordenadas lógicas** do Windows (pixels físicos ÷ fator DPI, ex.: 1024 × 576 para DPI=125%).
4. Godot aplica o inverso do canvas transform sobre a coordenada lógica recebida: `y_lógico_jogo = y_lógico_windows / 0,667`.

Resultado: para um botão com centro em `y_lógico_jogo = 540`:
- Posição visual (física): `540 × 0,667 = 360 px`
- Coordenada lógica Windows necessária para input: `540 × 0,667 = 360 px`
- Coordenada física correspondente no cursor: `360 × 1,25 (DPI) = 450 px`
- Offset = `450 − 360 = 90 px abaixo da posição visual` → "cursor abaixo funciona" ✓

A direção do offset é consistente com `DPI > 1,0` (escala > 100%): quanto maior o DPI, maior o deslocamento.

**Hipótese secundária (média confiança): `window/stretch/aspect` não declarado**

Com `mode="canvas_items"` e `aspect` omitido, o padrão em Godot 4.7 é `"keep"`. No modo embutido do editor, o painel de jogo raramente é exatamente 16:9 (barras de ferramentas do editor reduzem a altura disponível). Isso introduz **letterboxing vertical** (barras pretas no topo e na base). Se o sistema de input não contabilizar corretamente o offset do letterbox, ocorre desalinhamento adicional no eixo Y.

**Hipótese terciária (baixa confiança): `CanvasLayer` como root de `MainMenu.tscn`**

`MainMenu.cs` estende `CanvasLayer` (layer=1, `follow_viewport_enabled=false` por padrão). Embora o Godot 4.7 aplique o canvas transform do viewport uniformemente a todos os layers para renderização e input, a ausência de `follow_viewport_enabled=true` significa que o layer não acompanha transformações do viewport. Essa combinação pode manifestar edge cases na coordenação de input com `canvas_items`. Independentemente do impacto no bug atual, a arquitetura CanvasLayer como root é atípica e recomenda-se substituir por `Control`.

**Mecanismo de diagnóstico proposto (não aplicar sem aprovação):**

Adicionar temporariamente ao `MainMenu.cs` (ou como nó filho descartável) o seguinte código de diagnóstico:

```csharp
// Diagnóstico KI-002 — REMOVER após confirmação da causa raiz
public override void _Process(double delta)
{
    var vp     = GetViewport();
    var vpMouse  = vp.GetMousePosition();         // posição no espaço canvas do viewport
    var scrMouse = DisplayServer.MouseGetPosition(); // posição física absoluta na tela
    var vt       = vp.GetFinalTransform();          // transform completo aplicado ao viewport
    var vsz      = vp.GetVisibleRect();             // rect visível do viewport

    GD.Print($"[KI-002] VP mouse={vpMouse} | Screen mouse={scrMouse} | VP size={vsz.Size} | Transform={vt}");
}
```

Executar no editor e clicar sobre um botão. Comparar:
- `VP mouse` ao passar o cursor sobre o centro visual do botão com `button.GetGlobalRect().GetCenter()`
- Se `VP mouse` ≠ centro do botão quando o cursor está visivelmente sobre ele → confirma desalinhamento de transform
- Registrar o valor de `Transform` para calcular o fator DPI efetivo

**Plano de correção proposto (candidatos — aguardando aprovação):**

| Opção | Arquivo | Alteração | Risco |
|---|---|---|---|
| **A** (primeira tentativa) | `project.godot` | Adicionar `display/window/dpi/allow_hidpi=true` | Baixo — project setting |
| **B** (complementar) | `project.godot` | Adicionar `window/stretch/aspect="keep"` | Baixo — elimina ambiguidade |
| **C** (arquitetural) | `MainMenu.tscn` + `MainMenu.cs` | Root: `CanvasLayer` → `Control`; `MainMenu : CanvasLayer` → `MainMenu : Control` | Médio — requer ajuste de script e cena |

Ordem recomendada: aplicar A e B simultaneamente; verificar em standalone e embedded. Se persistir, aplicar C.

**Critérios de aceitação para fechar KI-002:**
- Hover e clique corretos em 1920×1080 e 1280×720 no modo embutido do editor.
- Hover e clique corretos no modo standalone (janela independente).
- Comportamento consistente após redimensionamento da janela.
- Validação com Windows Display Scaling em 100%, 125% e 150%.
- Nenhuma regra do Game Core alterada.

---

> **Causa estrutural comum de KI-003 a KI-006 (S1, `reports/playtests/interaction-audit.md`):** a `CardView` de cartas do tabuleiro (raiz `PanelContainer`, `mouse_filter = STOP` por padrão) consumia o clique e a `BoardCell` só recebia cliques na margem de 4 px. Confirmada por probe Godot 4.7.2 headless (evidência E1). O Game Core foi verificado independentemente nos cenários REG-001…REG-008 sem falhas (evidência E2). Correção F2 aplicada em 2026-12-03 (ver Histórico de cada KI).

### KI-003 — Unidades em campo não podem ser selecionadas para movimentação (BUG-PT-003)
- Classificação: bug
- Severidade: bloqueante
- Status: Validado — Game Designer, validação manual de 2026-12-03 (seleção após troca de turno, movimento logo após invocação, movimento de múltiplas unidades, limite individual de movimento, renovação de movimento). Melhoria pendente fora deste KI: feedback de comando rejeitado (F3).
- Versão afetada: v0.1.0-alpha, até commit 7ff266f
- Detectado em: etapa 08C — playtest humano (3 rodadas)
- Descrição: Unidades já em campo não podem ser selecionadas ao retornar o turno; após mover uma unidade, outras não podem ser movidas. Esperado: cada unidade com `CanMove` pode ser selecionada e movida, independentemente das demais (GAME_RULES §2–3).
- Passos de reprodução: (1) Invocar uma unidade. (2) Clicar no centro da carta invocada. (3) Observar que nenhum destino é destacado. (4) Clicar na borda da célula (fora da carta) — seleção funciona.
- Evidência: `reports/playtests/interaction-audit.md` §0.1 (E1), §0.2 (E2), §1 BUG-PT-003; §9 E4 (jogo real headless: antes de F2 o clique no centro da unidade não chegava à `BoardCell`; depois de F2 seleção e `MoveCommand` OK).
- Referência de regra: GAME_RULES §2–3; UI_INTERACTIONS §2, §5.
- Histórico de correções:
  - 7ff266f (2026-12-02): declarado "resolvido como efeito colateral de BUG-PT-004" sem reprodução no Godot — insuficiente; problema persistiu no playtest.
  - 2026-12-03 (F2): `CardView` de tabuleiro passa a ignorar o mouse; clique chega à `BoardCell`.
- Critérios de aceitação: REG-001, REG-002 e REG-003 executados manualmente clicando no **centro** das cartas, em Display Scaling 100%, com sucesso; confirmação do Game Designer.
- Resolução: —

### KI-004 — Seleção de alvo do Atordoar não resolve e a partida trava (BUG-PT-004)
- Classificação: bug
- Severidade: bloqueante
- Status: Validado — Game Designer, 2026-12-17 (issue GitHub #4). Playtests de 2026-12-16 e 2026-12-17: 16 atordoamentos aplicados após a escolha do alvo, nenhuma seleção recusada, nenhum travamento; expiração no turno do dono da unidade
- Versão afetada: v0.1.0-alpha, até commit 7ff266f + F2
- Detectado em: etapa 08C — playtest humano (3 rodadas); validação manual de 2026-12-03 (seleção e confirmação visual OK, atordoamento não aplicado)
- Descrição: Após invocar Mago e confirmar o alvo, o atordoamento não é aplicado, a PendingChoice não é concluída e a partida não continua. Três causas na camada de interação; o Game Core está correto.
  - **C0 (corrigida por F2):** clique sobre a unidade alvo era consumido pela `CardView`.
  - **C1 (causa raiz remanescente, confirmada por execução):** `SelectionController.CommitPendingChoiceImpl` cria o comando com `_selectedTargets.AsReadOnly()` — uma *view* sobre a mesma lista — e em seguida executa `_selectedTargets.Clear()` antes de disparar `SelectTargetCommandReady`. O Core recebe `SelectTarget(targets=[])`, rejeita por contagem (`ResolveSelection`: `SelectedTargets.Count != RequiredCount` → "Invalid target selection."), a PendingChoice permanece, `GameScene.OnSelectTargetCommandReady` chama `CheckPendingChoice` e o painel reabre em 0/1. Ciclo sem saída: `EndPhase` e demais comandos rejeitados.
  - **C2 (confirmada por leitura):** clicar em carta da mão durante a escolha leva o controlador para `HandCardSelected` (ramo `default` de `OnHandCardClicked`), abandonando o modo `PendingChoice` enquanto o Core mantém a escolha → deadlock.
  - **C3 (confirmada por leitura, menor):** sem limite de seleção em `RequiredCount`; cliques extras geram contagem incompatível e rejeição.
- Passos de reprodução: (1) Unidade inimiga em campo. (2) Invocar Mago Base. (3) Clicar no centro do inimigo → 1/1, "Confirmar" habilitado. (4) Confirmar → mensagem "Invalid target selection.", painel volta a 0/1, inimigo sem atordoamento. (5) "Encerrar Turno" → rejeitado.
- Evidência:
  - E5 — jogo real headless (cenário determinístico Mago Base × Guerreiro inimigo, trace F1): `CMD >> SelectTarget(player=Player1 targets=[])` → `CMD << SelectTarget REJECTED reason="Invalid target selection." | pending(after)=ability-mage`; `EndPhase REJECTED`. Mesma execução com C1 corrigido apenas na cópia de teste: `SelectTarget(targets=[90517a4d]) OK events=[TargetSelected,UnitStunned] | pending(after)=none`, overlay de atordoamento visível, movimento seguinte OK, `StunExpired` no fim do turno 2. Ver `reports/playtests/interaction-audit.md` §11.
  - E6 — probe do Core via `TurnEngine`: 13 passos do fluxo do Mago Base, Mago Avançado, Lendário especializado (2 alvos), alvos insuficientes, ausência de alvos, rejeições (lista vazia, aliado, jogador errado, duplicado, contagem parcial), renovação (DEC-ABL-009), Fada, Ruptura Mental e Drenagem Vital (2 etapas) — todos aprovados.
- Referência de regra: ABILITIES (Mago: 1/1/2 alvos, até o fim do próximo turno do controlador do alvo; impede mover, atacar e retaliar); DEC-ABL-002, DEC-ABL-003, DEC-ABL-009; UI_INTERACTIONS §8.
- Histórico de correções:
  - 7ff266f (2026-12-02): botão "Confirmar Seleção" e remoção do auto-envio — insuficiente; clique no alvo nunca chegava ao controlador, e o próprio `CommitPendingChoice` introduzido nessa correção contém C1.
  - 2026-12-03 (F2): clique no alvo chega à `BoardCell` (C0) — validado manualmente: seleção e confirmação visual OK; atordoamento não aplicado (C1).
  - 2026-12-03 (P1–P3, `SelectionController.cs`): P1 comando criado com cópia dos alvos (`ToArray()`); P2 clique na mão ignorado durante PendingChoice; P3 seleção limitada a `RequiredCount` e clique repetido desmarca. Testes: `tests/CardGame.Core.Tests/Integration/StunFlowRegressionTests.cs` (12 testes) e `src/CardGame.Godot/e2e/stun_flow.tscn` (34 verificações; falha com exit 1 quando P1–P3 são revertidos).
- Critérios de aceitação: cenário Mago Base manual — confirmar o alvo aplica o atordoamento (overlay visível), painel fecha, partida continua (mover outra unidade, encerrar turno); unidade atordoada não move, não ataca, não retalia no turno do controlador; atordoamento expira ao fim desse turno; clicar na mão durante a escolha não abandona a escolha; confirmação do Game Designer.
- Resolução: —

### KI-005 — Fusão não abre a prévia (BUG-PT-007)
- Classificação: bug
- Severidade: crítico
- Status: Validado — Game Designer, 2026-12-17 (issue GitHub #5). Playtests de 2026-12-17: mão+mão, mão+campo, campo+mão e campo+campo, com e sem carta pré-selecionada; DEC-UI-009 e DEC-UI-010 (issue GitHub #6) incluídas
- Versão afetada: v0.1.0-alpha, commit 7ff266f
- Detectado em: etapa 08C — playtest humano
- Descrição: Fluxo "selecionar carta → Fundir → selecionar segunda carta" não exibe prévia. Causas: (A) material em campo não selecionável (S1); (B) fusão mão+mão pedia destino antes da prévia, sem instrução (diverge de UI_INTERACTIONS §4B); (C) em `FusionAwaitDestination` clique na mão abandona a fusão; carta selecionada/Material 1 sem destaque visual.
- Passos de reprodução: (A) Selecionar unidade em campo → Fundir → clicar em carta da mão: a carta vira Material 1 e nada ocorre. (B) Selecionar carta da mão → Fundir → selecionar outra carta da mão: nenhuma prévia; apenas bordas da retaguarda mudam.
- Evidência: `reports/playtests/interaction-audit.md` §1 BUG-PT-007.
- Referência de regra: DEC-UI-006, DEC-UI-008, DEC-UI-009, DEC-UI-010; UI_INTERACTIONS §4.
- Histórico de correções:
  - 7ff266f (2026-12-02): modo `FusionAwaitDestination` criado para BUG-PT-006 — introduziu a inversão destino→prévia.
  - 2026-12-03 (F2): materiais em campo passam a receber clique.
  - 2026-12-16 (playtest humano, sem correção): relato "fusão só com cartas da mão não funciona; parece obrigar carta na mesa". **Não reproduzido como falha funcional:** probe E2E headless temporário (dois Guerreiros Base Ordem na mão, retaguarda vazia), nos fluxos com e sem pré-seleção: prévia aberta após escolher o destino, "Confirmar Fusão" habilitado, resultado em P1[0,0], mão vazia. Com materiais incompatíveis (Mago + Guerreiro Base), confirmação desabilitada — correto pela regra Base+Base (mesmo arquétipo e elemento, FUSION_RULES). Causas prováveis da percepção, confirmadas por leitura/probe: prévia só aparece depois do destino (DEC-UI-009 aprovada, não implementada — F4); nenhuma instrução após "Fundir" nem após o 2º material; Material 1 da mão sem destaque visual; motivo da invalidez exibido em inglês (mensagem do Core, ex.: "Base+Base fusion requires matching archetypes.").
  - 2026-12-16 (correção, não commitada): mão+mão abre a prévia logo após o 2º material, validada com a primeira posição livre da retaguarda; após "Confirmar Fusão" o jogador clica no destino e o Core revalida (`SelectionController.BeginFusionDestination`, `GameScene.OnFusionConfirmed`). Instruções passo a passo no ActionPanel; carta da mão marcada como material/selecionada; motivos de invalidez traduzidos em `ui/FusionMessages.cs`. Evidência: `src/CardGame.Godot/e2e/playtest_fixes.tscn` (cenários de fusão mão+mão, retaguarda cheia, materiais incompatíveis).
  - 2026-12-17 (issue #6, DEC-UI-010): campo+campo abre a prévia validada na posição do Material 1; após "Confirmar Fusão" só as duas posições dos materiais ficam destacadas e o jogador clica em uma delas (outra célula é ignorada; DEC-FUS-002). Instrução no ActionPanel e dica na prévia. Campo+mão continua na posição do material em campo. E2E `playtest_fixes`: cenário `scenario_board_board_fusion` (resultado na posição do Material 2, na linha de frente; terceira posição ignorada); sem a mudança, 6 verificações falham.
- Critérios de aceitação: REG-005 manual nas quatro combinações de origem, com e sem pré-seleção (DEC-UI-008), conforme DEC-UI-009/010; confirmação do Game Designer.
- Resolução: —

### KI-006 — Ataques indisponíveis (BUG-PT-008)
- Classificação: bug
- Severidade: bloqueante
- Status: Validado — Game Designer, 2026-12-17 (issue GitHub #7). Playtests de 2026-12-16 e 2026-12-17: 30 ataques aceitos, 11 diretos, dano ao jogador e HP atualizados
- Versão afetada: v0.1.0-alpha, commit 7ff266f
- Detectado em: etapa 08C — playtest humano
- Descrição: Não é possível atacar. Atacante e alvo ocupados não recebiam clique (S1); ataque direto não implementado na UI (`IsDirectAttackAvailable` sem uso); alvos destacados para unidades sem `CanAttack`; dano em sobreviventes não re-renderizado. Regras de combate do Core corretas (E2 REG-004).
- Passos de reprodução: (1) Ter unidade própria na vanguarda desde o turno anterior e inimigo em alcance. (2) Clicar no centro da unidade → nada é destacado.
- Evidência: `reports/playtests/interaction-audit.md` §1 BUG-PT-008.
- Referência de regra: GAME_RULES §3–4; UI_INTERACTIONS §6–7.
- Histórico de correções:
  - 2026-12-03 (F2): atacante e alvo passam a receber clique.
  - 2026-12-16 (playtest humano, sem correção): pendências confirmadas pelo Game Designer. (a) Poder exibido não muda após combate; só é atualizado quando a unidade é curada. Causa confirmada por leitura: `GameScene.ProcessEvent` não trata `CardAttackedEvent`; o Core não emite evento de dano por unidade em combate, então sobreviventes nunca são re-renderizados (`UnitHealedEvent` e `AbilityDamageDealtEvent` re-renderizam, por isso a cura atualiza). O escurecimento do atacante sem ações também não é atualizado. (b) Ataque direto indisponível: `SelectionController.TrySelectBoardCard` destaca apenas `GetValidAttackTargets` (unidades); `GameManager.IsDirectAttackAvailable` nunca é chamado, então a célula vazia do adversário não vira alvo. O Core aceita `AttackCommand` com alvo vazio na coluna do atacante (`CombatResolver.ResolveAttack`).
  - 2026-12-16 (correção, não commitada): (F6) `GameScene` trata `CardAttackedEvent` e re-renderiza atacante e alvo sobreviventes (Poder e escurecimento). (Ataque direto) com `IsDirectAttackAvailable`, a célula da vanguarda adversária na coluna do atacante vira alvo clicável. (F5, decisão do Game Designer) unidade atordoada ou que já atacou mostra seus alvos com o destaque informativo `AttackPreview`; clicar nele não envia ataque. Evidência: `e2e/playtest_fixes.tscn` — com o tratamento de `CardAttackedEvent` revertido, falha exatamente como no playtest (rótulo 4 = Poder base, Core 2); com a correção, aprovado. `e2e/stun_flow.tscn` atualizado e aprovado.
- Critérios de aceitação: REG-004 e REG-008 manuais, incluindo ataque direto; HP/Poder atualizados após o ataque; confirmação do Game Designer.
- Resolução: —

### KI-007 — Prévia de fusão inválida exibia resultado vazio (BUG-PT-002)
- Classificação: bug
- Severidade: cosmético
- Status: Validado — Game Designer, validação manual de 2026-12-03 (representação de fusão inválida com ✕)
- Versão afetada: v0.1.0-alpha, antes de 7ff266f
- Detectado em: etapa 08C — playtest humano
- Descrição: Prévia de fusão incompatível exibia slot de resultado vazio. Esperado: indicação de resultado inválido (DEC-UI-006).
- Passos de reprodução: Selecionar dois materiais incompatíveis → prévia.
- Evidência: commit 7ff266f (placeholder ✕); não validado manualmente.
- Referência de regra: DEC-UI-006.
- Histórico de correções:
  - 7ff266f (2026-12-02): `FusionPreview.PopulateInvalidResult`.
- Critérios de aceitação: prévia incompatível exibe placeholder vermelho com ✕ e confirmação desabilitada; confirmação do Game Designer.
- Resolução: —

### KI-008 — Fusão mão+mão sempre na posição mais à esquerda (BUG-PT-006)
- Classificação: bug
- Severidade: moderado
- Status: Validado — Game Designer, 2026-12-17 (issue GitHub #8). Playtests de 2026-12-16 e 2026-12-17: 14 fusões mão+mão com a prévia antes e o destino escolhido pelo jogador depois
- Versão afetada: v0.1.0-alpha, antes de 7ff266f
- Detectado em: etapa 08C — playtest humano
- Descrição: Resultado de fusão mão+mão era colocado automaticamente na posição livre mais à esquerda. Esperado: jogador escolhe a célula vazia da retaguarda (UI_INTERACTIONS §4C).
- Passos de reprodução: Fundir duas cartas da mão com várias posições livres na retaguarda.
- Evidência: commit 7ff266f; não validado manualmente. A correção introduziu a inversão destino→prévia registrada em KI-005.
- Referência de regra: UI_INTERACTIONS §4C; DEC-UI-009.
- Histórico de correções:
  - 7ff266f (2026-12-02): modo `FusionAwaitDestination`.
- Critérios de aceitação: destino escolhido pelo jogador respeitado, com prévia exibida antes da escolha (DEC-UI-009); confirmação do Game Designer.
- Resolução: —

### KI-009 — Dano de habilidade não destrói unidades com Poder ≤ 0
- Classificação: bug
- Severidade: crítico
- Status: Aguardando validação manual — correção aplicada no Core em 2026-12-16 (não commitada); testes unitários aprovados
- Versão afetada: v0.1.0-alpha, commit 7ff266f
- Detectado em: revisão de código de `AbilityResolver.BeforeDestroy` (2026-12-16)
- Descrição: A destruição só é verificada em `CombatResolver.ExecuteUnitAttack`. `AbilityResolver.ApplyAbilityDamage` apenas incrementa `AccumulatedDamage`, sem verificar Poder ≤ 0. Unidades atingidas por Sopro da Morte, Chamas Abissais ou Drenagem Vital permanecem no tabuleiro com Poder 0; BeforeDestroy, OnDestroyed e OnKill não são ativados. Esperado: destruição em Poder ≤ 0 salvo Regenerar (GAME_RULES), com os gatilhos de DEC-ABL-012.
- Passos de reprodução: Unidade inimiga de Poder 2 na mesma coluna; entrar com unidade "ability-dragon-zombie" (Sopro da Morte, dano 2 na coluna) e chamar `AbilityResolver.OnEnter`. Resultado: inimigo com `CurrentPower == 0`, ainda em `Board`, cemitério vazio.
- Evidência: teste exploratório xUnit executado em 2026-12-16 (aprovado, confirmando o comportamento incorreto); removido após a verificação.
- Referência de regra: GAME_RULES.md ("Destruição em poder <=0 salvo Regenerar"); DEC-ABL-012.
- Histórico de correções: —
- Critérios de aceitação: testes do Core cobrindo destruição por habilidade automática e com escolha, prevenção por Regenerar, OnDestroyed e OnKill.
- Histórico de correções:
  - 2026-12-16 (não commitada): `AbilityResolver.ResolveAbilityDestruction` chamado após o dano de Sopro da Morte, Chamas Abissais e Drenagem Vital. Testes: `AbilityDamage_ReducingPowerToZero_DestroysUnit`, `AbilityDamage_LethalOnRegenerar_IsPrevented`, `AbilityDamage_AreaKills_OnDestroyedResolveFrontBeforeBack_ChoicesQueued`, `ChamasAbissais_Kill_DestructionResolvesBeforeDiscard`, `DrenagemVital_KillingMaldicaoEterna_StunChoiceResolvesBeforeAllyChoice`.
  - Limitação: OnKill por dano de habilidade está implementado, mas hoje nenhuma carta reúne habilidade de dano e OnKill (uma habilidade por carta); sem teste com dados reais.
- Resolução: —

### KI-010 — Escolha pendente de gatilho sobrescreve outra escolha pendente
- Classificação: bug
- Severidade: crítico
- Status: Aguardando validação manual — correção aplicada no Core em 2026-12-16 (não commitada); testes unitários aprovados
- Versão afetada: v0.1.0-alpha, commit 7ff266f
- Detectado em: análise para KI-009 (2026-12-16)
- Descrição: `GameState.PendingChoice` comportava uma única escolha e cada gatilho a sobrescrevia. Em combate, OnKill com escolha (Sopro Vital) apagava a escolha de OnDestroyed (Maldição Eterna), violando DEC-ABL-007 ("ordem preservada durante escolhas pendentes"). Esperado: as duas escolhas resolvidas em ordem.
- Passos de reprodução: atacante "ability-dragon-fairy" (Poder 7) ataca defensor "ability-mage-zombie" (Poder 2) com aliado ferido em campo; após o ataque só resta a escolha de cura do Sopro Vital.
- Evidência: teste `Combat_OnKillChoice_DoesNotOverwrite_OnDestroyedChoice`.
- Referência de regra: DEC-ABL-006, DEC-ABL-007, DEC-ABL-013.
- Histórico de correções:
  - 2026-12-16 (não commitada): fila `GameState.QueuedChoices`; escolhas criadas via `AbilityResolver.OfferChoice`; `ResolveSelection` promove a próxima escolha revalidando alvos. Testes: `Combat_OnKillChoice_DoesNotOverwrite_OnDestroyedChoice`, `QueuedChoice_WithRemovedTarget_IsReducedToRemainingTargets`, `QueuedChoice_WithNoTargetsLeft_RunsWithoutTargets_AndDoesNotBlock`.
  - Impacto na UI: escolhas do jogador não ativo (ex.: Maldição Eterna do defensor) passam a aparecer em sequência; o fluxo Hot Seat para elas segue adiado (DEC-UI-011).
- Resolução: —

### KI-011 — Detalhes de unidade inimiga não são exibidos ao clicar
- Classificação: bug
- Severidade: moderado
- Status: Validado — Game Designer, 2026-12-17 (issue GitHub #11): clicar numa unidade inimiga mostra os detalhes sem oferecer ações
- Versão afetada: v0.1.0-alpha, commit 7ff266f
- Detectado em: playtest humano de 2026-12-16
- Descrição: Clicar em uma unidade inimiga no tabuleiro não mostra o painel de detalhes; só unidades próprias e cartas da mão o exibem. Causa (leitura): `SelectionController.TrySelectBoardCard` retorna cedo quando `pos.Player != state.CurrentPlayer`, sem disparar `SelectionChanged`. Esperado: UI_INTERACTIONS §2 (clicar em "unidade do tabuleiro" exibe o DetailPanel) e §13 (unidades no tabuleiro são informação pública). Cartas na mão do adversário continuam ocultas.
- Passos de reprodução: com unidade inimiga em campo e nada selecionado, clicar nela; o painel lateral não aparece.
- Evidência: relato do Game Designer; leitura de código.
- Referência de regra: UI_INTERACTIONS §2, §13; DEC-UI-005.
- Histórico de correções:
  - 2026-12-16 (não commitada): `SelectionController.TrySelectBoardCard` exibe os detalhes da unidade inimiga (célula marcada, sem modo de ação). Evidência: `e2e/playtest_fixes.tscn` (cenário KI-011).
- Critérios de aceitação: clicar em unidade inimiga exibe seus detalhes sem oferecer ações; confirmação do Game Designer.
- Resolução: —

### KI-012 — Alcance do Dragão diverge de DEC-ABL-010 no Core
- Classificação: bug
- Severidade: crítico
- Status: Aguardando validação manual — correção aplicada no Core em 2026-12-16 (issue GitHub #2); testes unitários e E2E headless aprovados
- Versão afetada: v0.1.0-alpha, commit b8b2996
- Detectado em: análise do KI-001 (2026-12-16)
- Descrição: DEC-ABL-010 (aprovada em 2026-12-03) não estava implementada no Core. (1) Dragão na própria retaguarda não atacava: `GetValidTargets` retornava vazio e `ResolveAttack` rejeitava com "Only units in the front row can attack.". (2) Dragão na linha de frente atacava unidade da retaguarda protegida pela frente inimiga, ignorando a proteção. Esperado: atacar da própria retaguarda com os mesmos alvos da linha de frente, respeitando a proteção; sem ataque direto da retaguarda.
- Passos de reprodução: (1) Dragão em P1[0,2], inimigo em P2[1,2]; selecionar o Dragão → nenhum alvo. (2) Dragão em P1[1,2], inimigos em P2[1,2] e P2[0,2]; P2[0,2] aparece como alvo e o ataque é aceito.
- Evidência: teste `Range_AllowsAttackingProtectedBackRow` (validava o comportamento incorreto); `reports/playtests/interaction-state-machine-plan.md` §BUG-PT-009.
- Referência de regra: ABILITIES.md (Dragão); DEC-ABL-010.
- Histórico de correções:
  - 2026-12-16 (branch `fix/ki-001-retaliacao-alcance`): `CombatResolver` com `CanAttackFromPosition` (frente, ou retaguarda com Alcance) e `IsReachable` (coluna ±1, proteção sem exceção para Alcance), usados por `GetValidTargets`, `ResolveAttack` e retaliação. Simulador (`ActionHelper.GetValidAttacks`) deixou de filtrar a linha e usa as consultas do Core. Testes: `Range_BackRowAttacker_HasSameTargetsAsFrontRow`, `Range_BackRowAttacker_AttackSucceeds_AndConsumesAttack`, `Range_DoesNotIgnoreProtection_AttackFails`, `Range_BackRowAttacker_NoDirectAttack`, `Range_BackRowAttacker_Stunned_Fails`, `Range_BackRowAttacker_CanAttackFalse_Fails`, `Range_BackRowAttacker_TauntStillRestrictsTargets`, `Range_DoesNotIgnoreProtection` (substitui `Range_AllowsAttackingProtectedBackRow`), `Range_AllowsAttackingFromOwnBackRow`. E2E: `e2e/playtest_fixes.tscn` (cenário DEC-ABL-010; falha no Core anterior).
- Critérios de aceitação: em partida, Dragão na retaguarda mostra e ataca os alvos da frente; alvo protegido não aparece; ataque direto da retaguarda indisponível; confirmação do Game Designer.
- Resolução: —

### KI-013 — Jogo congela ao atingir 60 entradas no Battle Log
- Classificação: bug
- Severidade: bloqueante
- Status: Aguardando validação manual — correção aplicada em 2026-12-16 (issue GitHub #13); E2E headless aprovado
- Versão afetada: v0.1.0-alpha, commit a20baa3 (presente desde a criação do BattleLog)
- Detectado em: playtest humano de 2026-12-16 16:13 (`match_2026-12-16_16-13-32_313.log`, seed 16666131)
- Descrição: No turno 9, após mover o Dragão P1[0,3] → P1[0,2], o jogo parou de responder e o Game Designer precisou fechá-lo. Causa: `BattleLog.AddEntry` poda entradas antigas com `while (_entries.GetChildCount() >= MaxEntries) _entries.GetChild(0).QueueFree();`. `QueueFree` é adiado para o fim do frame, a contagem não diminui e o laço não termina: a thread principal fica presa a 100% de CPU na 61ª entrada. Esperado: o log descarta as entradas mais antigas e a partida continua.
- Passos de reprodução: seed 16666131 com os comandos do log (replay `e2e/replay_probe.tscn`, `CARDGAME_REPLAY_LOG=<log>`): o replay executa os 33 comandos e congela logo após o último Move. Qualquer partida que gere 61 entradas no Battle Log congela.
- Evidência: log da partida termina no `MODO Cancel` do `CardMovedEvent`, sem as linhas que sempre o seguem; replay headless em 2026-12-16 16:29 congelou no mesmo ponto (processo a 100% de CPU, 289 s de CPU, encerrado manualmente); `godot.log` da partida truncado em 16:13:32 (buffer perdido no encerramento forçado).
- Referência de regra: UI_DESIGN §4.2 (BattleLog); DEC-UI-007.
- Histórico de correções:
  - 2026-12-16 (branch `fix/ki-013-battlelog-trava`): `BattleLog.AddEntry` remove a entrada do container (`RemoveChild`) antes do `QueueFree`. Replay de logs: `GameManager.StartNewGameWithSeed`, `e2e/MatchLogReplay.cs`; o log da partida foi versionado em `reports/playtests/logs/`. `GameScene.CheckPendingChoice` libera o modo de escolha pendente da UI quando o Core não tem escolha (sincronização usada pelo replay; sem efeito no fluxo normal). E2E: `e2e/playtest_replay.tscn` — 70 entradas no Battle Log e replay completo da partida até o turno 10; trava (timeout) sem a correção.
- Critérios de aceitação: partida com mais de 60 entradas no Battle Log continua jogável; o log mantém no máximo 60 entradas; replay da partida de 2026-12-16 16:13 conclui e aceita ações; confirmação do Game Designer.
- Resolução: —

### KI-014 — Escolha pendente cheia ignora clique em outro alvo
- Classificação: bug (comportamento aprovado pelo Game Designer em 2026-12-17)
- Severidade: moderado
- Status: Aguardando validação manual
- Versão afetada: v0.1.0-alpha, commit a20baa3
- Detectado em: playtest humano de 2026-12-16 16:13, turno 4
- Descrição: Atordoar do Mago Base (1 alvo). O jogador clicou no Dragão (seleção 1/1) e depois duas vezes no Demônio para trocar o alvo; os cliques foram ignorados e o Dragão foi atordoado contra a intenção do jogador. Causa: `SelectionController.HandlePendingChoiceClick` retorna sem efeito quando a quantidade exigida já foi atingida; só é possível trocar desmarcando o alvo atual, o que não é indicado na tela. Proposta: em escolhas de 1 alvo, clicar em outro alvo válido troca a seleção; em escolhas de N alvos com a seleção cheia, exibir instrução para desmarcar um alvo antes.
- Passos de reprodução: Mago Base entra com 2 inimigos válidos; clicar no inimigo A e depois no inimigo B; a seleção permanece em A.
- Evidência: `match_2026-12-16_16-13-32_313.log` linhas 185–191 (`pendingTargets=1/1` mantido após os cliques em P1[1,1]); relato do Game Designer.
- Referência de regra: UI_INTERACTIONS §8; DEC-ABL-003; KI-004 (P3).
- Histórico de correções: 2026-12-17 (issue #14) — `SelectionController.HandlePendingChoiceClick`: com a seleção cheia, escolha de 1 alvo troca o alvo selecionado; escolha de N alvos exibe "Seleção completa: desmarque um alvo antes de escolher outro." no ActionPanel (limpa ao desmarcar ou confirmar). UI_INTERACTIONS §8 atualizado. E2E `stun_flow`: cenário novo `scenario_mage_base_swap` (troca e volta, só o alvo final é atordoado) e verificações de instrução no Mago Lendário; sem a correção, 6 verificações falham; com ela, `stun_flow`, `playtest_fixes`, `match_log` e `playtest_replay` passam e o Core passa 356/356.
- Critérios de aceitação: em escolha de 1 alvo, clicar em outro alvo troca a seleção; nunca seleciona mais alvos que o exigido; confirmação do Game Designer.
- Resolução: —

### KI-015 — TargetSelectedEvent sem unidade de origem e alvos ilegíveis no log
- Classificação: bug
- Severidade: cosmético
- Status: Aguardando validação manual — correção aplicada em 2026-12-17 (issue GitHub #15); testes unitários e E2E headless aprovados
- Versão afetada: v0.1.0-alpha, commit a20baa3
- Detectado em: análise do log do playtest de 2026-12-16 16:13
- Descrição: `AbilityResolver.ResolveSelection` cria `TargetSelectedEvent` com `AbilitySourceId = Guid.Empty` (placeholder: a `PendingChoice` não guarda a unidade de origem). O log da partida registra `AbilitySourceId = 00000000` e `Targets = System.Guid[]`, sem os alvos. Não altera o resultado da partida; prejudica a análise de playtests e qualquer consumidor futuro do evento.
- Passos de reprodução: qualquer escolha de alvo (ex.: Atordoar do Mago); ver a linha `EVENTO TargetSelectedEvent` no log.
- Evidência: `match_2026-12-16_16-13-32_313.log` linhas 193 e seguintes; `AbilityResolver.cs` (placeholder em `ResolveSelection`). Repetido nas 4 seleções do playtest de 2026-12-17 12:54 (`match_2026-12-17_12-54-04_864.log`).
- Referência de regra: DEC-PT-005 (relatórios reproduzíveis).
- Histórico de correções: 2026-12-17 (issue #15) — `PendingChoice.SourceInstanceId` (obrigatório) preenchido nos 5 pontos de criação em `AbilityResolver` e preservado em `WithTargets` (escolhas em fila); `ResolveSelection` usa esse id e copia os alvos para o evento. `PlaytestLog` formata `TargetSelectedEvent` com origem e alvos (ids curtos) e a escolha pendente com `origem=`. Testes: `TargetSelectedEvent_CarriesSourceUnitAndTargets`, `TargetSelectedEvent_ChainedAndQueuedChoices_ReportTheirOwnSource` (Drenagem Vital → Maldição Eterna → aliado) e 3 verificações no E2E `match_log`; sem a correção, os 2 testes do Core e as 3 verificações E2E falham. Core 358/358; E2E `match_log`, `stun_flow`, `playtest_fixes` e `playtest_replay` aprovados.
- Critérios de aceitação: evento traz o id da unidade de origem; log mostra origem e alvos.
- Resolução: —

### KI-016 — Prévia de fusão não é registrada no log da partida
- Classificação: bug
- Severidade: cosmético
- Status: Aguardando validação manual — correção aplicada em 2026-12-17 (issue GitHub #16); E2E headless aprovado
- Versão afetada: v0.1.0-alpha, commit a20baa3
- Detectado em: análise do log do playtest de 2026-12-16 16:13
- Descrição: O log registra a seleção dos materiais e o comando enviado, mas não a abertura da prévia de fusão, o resultado da validação (motivo de invalidez) nem o cancelamento. No playtest, duas fusões abertas e abandonadas (turno 3: Demônio + Mago Base; turno 6: Dragão + Mago Base — ambas inválidas por Base + Base exigir o mesmo arquétipo) não puderam ser confirmadas pela análise.
- Passos de reprodução: abrir uma prévia de fusão inválida e cancelar; o log mostra apenas `MODO Cancel: FusionAwaitSecond → Idle`.
- Evidência: `match_2026-12-16_16-13-32_313.log` linhas 107–110.
- Referência de regra: DEC-UI-006; .ai/skills/run-playtest.md §3.
- Histórico de correções: 2026-12-17 (issue #16) — `FusionPreview` registra no log da partida, via `PlaytestLog.FusionPreviewShown/FusionPreviewClosed`, as linhas `FUSÃO  prévia aberta m1=<id>@<posição|mão> <nome> (<nível>) m2=… destino=<posição> válida=sim resultado=<nome> (<nível>, base N)` ou `válida=não motivo="<erro do Core>"`, e depois `FUSÃO  prévia confirmada` ou `FUSÃO  prévia cancelada`. Em mão+mão, o destino da prévia é provisório (DEC-UI-009); o destino real aparece no `CMD >> Fuse`. E2E `playtest_fixes`: 4 verificações de log (prévia válida + confirmação; prévia inválida com motivo + cancelamento) e o cancelamento agora clica no "Cancelar" da prévia (o do ActionPanel fica coberto por ela). Sem a correção, as 4 verificações falham; com ela, `playtest_fixes`, `match_log`, `stun_flow` e `playtest_replay` passam. `run-playtest.md` §5 descreve as linhas `FUSÃO`.
- Critérios de aceitação: o log registra materiais, validade e motivo da prévia, e se foi confirmada ou cancelada.
- Resolução: —

### KI-017 — Invocação oferecida após usar a ação do turno; comando recusado sem aviso
- Classificação: bug
- Severidade: moderado
- Status: Aguardando validação manual — correção aplicada em 2026-12-17 (issue GitHub #23); E2E headless aprovado
- Versão afetada: v0.1.0-alpha, commit 44d1475
- Detectado em: playtest humano de 2026-12-17 13:54, turno 5
- Descrição: Depois de usar a ação de invocar/fundir do turno, clicar numa carta da mão ainda destaca as casas livres da retaguarda como destino válido (`SelectionController` usa `GameManager.GetValidSummonPositions`, que só verifica se a casa está vazia). O clique no destino envia o `SummonCommand`, o Core rejeita corretamente ("The summon/fuse action has already been used this turn.") e nada aparece na tela: `SelectionController.HandleSummonAttempt` (e também mover/atacar em `HandleBoardTargetClicked`) ignora o resultado de `Send`. O jogador tentou três vezes. Encerrar turno e seleção de alvo mostravam o motivo em inglês. Melhoria pendente já citada em KI-003 (F3: feedback de comando rejeitado).
- Passos de reprodução: invocar ou fundir; clicar em outra carta da mão; clicar numa casa destacada da retaguarda.
- Evidência: `match_2026-12-17_13-54-29_289.log` linhas 221–243 (três `CMD << Summon REJEITADO`).
- Referência de regra: GAME_RULES (uma invocação OU fusão por turno); UI_INTERACTIONS §12 (comando rejeitado: mensagem breve, estado visual inalterado).
- Histórico de correções: 2026-12-17 (issue #23) — `SelectionController`: carta da mão só destaca destinos de invocação com `SummonOrFuseActionAvailable`; sem a ação, mostra "A ação de invocar/fundir já foi usada neste turno." no ActionPanel (a carta continua selecionável para ver detalhes; Fundir continua abrindo a prévia, que já mostra o motivo). Invocar, mover e atacar passam o resultado do Core ao evento `CommandRejected`; `GameScene` mostra o motivo traduzido. Novo `ui/CommandMessages.cs` traduz os motivos do Core (turno, invocação, movimento, ataque; fusão via `FusionMessages`), também usado em encerrar turno e seleção de alvo. E2E `playtest_fixes`: `scenario_summon_action_used` (sem destinos e com motivo após a invocação; clique na retaguarda não envia comando; encerrar turno durante escolha pendente mostra o motivo em português); sem a correção, 4 verificações falham. `playtest_fixes`, `match_log`, `stun_flow` e `playtest_replay` aprovados; Core 359/359.
- Critérios de aceitação: sem a ação disponível, a carta da mão não oferece destinos de invocação e o jogador vê o motivo; qualquer comando rejeitado pelo Core mostra o motivo em português no ActionPanel; confirmação do Game Designer.
- Resolução: —

### KI-018 — Efeitos visuais das animações aparecem deslocados para cima e para a esquerda
- Classificação: bug
- Severidade: cosmético
- Status: Aguardando validação manual — correção aplicada em 2026-12-18 (issue GitHub #36)
- Versão afetada: v0.1.0-alpha, commit 52995c8 (Fase 3, PR #35)
- Detectado em: capturas de tela da Fase 4 (fusão, dano de habilidade, atordoamento) em 2026-12-18
- Descrição: os efeitos (`fx_*`) de `BoardAnimator.Effect` cresciam por `Scale` com `PivotOffset` e apareciam deslocados ≈¼ do tamanho para cima e para a esquerda do centro da casa, em vez de centralizados na carta. Afeta corte, impacto e fumaça da Fase 3 e os efeitos novos da Fase 4. Os números flutuantes e o anel de atordoamento (posicionados por tamanho e posição diretos) não tinham o problema.
- Passos de reprodução: atacar uma unidade e observar o corte/impacto sobre o alvo; ou fundir e observar a espiral sobre o destino.
- Evidência: capturas de tela da sessão de desenvolvimento da Fase 4 (antes: espiral centrada à esquerda da carta; depois: centrada).
- Referência de regra: UI_INTERACTIONS §14A/§14B.
- Histórico de correções: 2026-12-18 (issue #36) — `Effect` passa a crescer redimensionando o sprite em volta do centro (sem `Scale`/pivô).
- Critérios de aceitação: efeitos centralizados na carta atingida; confirmação do Game Designer.
- Resolução: —

### KI-019 — Painel de detalhes mostra só o meio da ilustração da carta
- Classificação: bug
- Severidade: cosmético
- Status: Aguardando validação manual — correção aplicada em 2026-12-23 (issue GitHub #40)
- Versão afetada: v0.1.0-alpha, desde o commit da issue #30 (arte nas cartas)
- Detectado em: playtest do Game Designer em 2026-12-23
- Descrição: as artes são retratos 512×768 (2:3), mas o `CardDetailsPanel` desenhava a ilustração numa faixa de largura total × 170 px com `StretchMode = KeepAspectCovered`, que preenche a área cortando o excesso; só a faixa do meio da carta aparecia.
- Passos de reprodução: clicar em qualquer carta da mão ou do tabuleiro e observar a ilustração no painel à esquerda.
- Evidência: captura de tela antes/depois na sessão de desenvolvimento (antes: tronco do Guerreiro; depois: carta inteira); E2E `scenario_card_art` falha com o painel antigo (`inteira=não … área=230x170`) e passa com a correção.
- Referência de regra: UI_DESIGN §(CardView, layout com arte) — ilustração no painel de detalhes.
- Histórico de correções: 2026-12-23 (issue #40) — ilustração em área 200×300 (proporção 2:3) com `KeepAspectCentered`, sem corte; painel ampliado para 280×610 px (x 10–290, y 200–810), à esquerda do tabuleiro e acima do HUD do Jogador 1.
- Critérios de aceitação: carta inteira visível para Base, Avançada e Lendária; textos legíveis sem sobreposição; confirmação do Game Designer.
- Resolução: —

### KI-020 — Nomes das habilidades híbridas na interface divergem de ABILITIES.md
- Classificação: bug
- Severidade: menor (texto exibido ao jogador)
- Status: Aguardando validação manual — correção aplicada em 2026-12-23 (issue GitHub #39)
- Versão afetada: v0.1.0-alpha (mapa `AbilityNames` da UI, desde a etapa 07)
- Detectado em: preparação da issue #39 em 2026-12-23, ao comparar os nomes da UI com ABILITIES.md
- Descrição: 10 das 15 habilidades híbridas apareciam na interface (painel de detalhes, nome flutuante, battle log, escolha pendente) com nomes que não existem nas regras — ex.: Mago+Dragão como "Chama Arcana" (regra: Sopro Arcano), Dragão+Demônio como "Devastação" (regra: Chamas Abissais), Mago+Demônio como "Drenagem Vital" (regra: Ruptura Mental; Drenagem Vital é de Fada+Demônio). Core, testes e docs já usavam os nomes de ABILITIES.md.
- Passos de reprodução: formar uma Lendária Mago+Dragão e observar o nome da habilidade no painel de detalhes ou ao ativar.
- Evidência: comparação automática nomes da UI × ABILITIES.md (antes: 5 iguais, 10 divergentes; depois: 15 iguais).
- Referência de regra: ABILITIES.md (lista de híbridos).
- Histórico de correções: 2026-12-23 (issue #39) — `AbilityNames` substituído por `AbilityTexts` (nome + efeito em PT-BR), com os nomes de ABILITIES.md; E2E confere nomes e efeitos de Sopro Arcano, Chamas Abissais, Drenagem Vital e Ruptura Mental.
- Critérios de aceitação: nomes iguais a ABILITIES.md em todas as telas; confirmação do Game Designer.
- Resolução: —

### KI-021 — Carta criada por fusão tem nome diferente do catálogo
- Classificação: bug
- Severidade: cosmético (texto exibido ao jogador)
- Status: Aberto — registrado na Etapa 09A em 2026-12-23; correção fora do escopo da etapa (decisão D4)
- Versão afetada: v0.1.0-alpha (`FusionResolver`, desde a etapa 03)
- Detectado em: planejamento da Etapa 09 (Fusion Atlas) em 2026-12-23, ao comparar o resultado do resolver com o catálogo
- Descrição: `FusionResolver` monta a definição resultante em vez de usar a do catálogo. Id, nível, facção, arquétipos, elementos, Poder e habilidade coincidem com o catálogo (teste `ResolverResult_MatchesCatalogDefinition_InEveryRuleAttribute`), mas o nome não: "Warrior Fire Advanced" e "Warrior+Mage Fire Legendary" contra "Warrior Fire" e "Warrior Mage Fire" no `cards.json`. Uma Avançada comprada do deck e a mesma Avançada criada por fusão aparecem com nomes diferentes no painel de detalhes.
- Passos de reprodução: fundir duas Bases e comparar o nome da Avançada resultante no painel com o de uma Avançada da mão.
- Evidência: `src/CardGame.Core/Services/FusionResolver.cs` (`ResolveAdvanced`, `ResolveLegendary*`) × `src/CardGame.Core/data/cards.json`.
- Referência de regra: CARD_CATALOG / DEC-CAT-001 (catálogo como fonte única de definições). O Fusion Atlas usa sempre a definição do catálogo.
- Histórico de correções: —
- Critérios de aceitação: carta resultante de fusão com o mesmo nome do catálogo; teste de regressão.
- Resolução: —

---

## Histórico resolvido

*(Nenhum registrado.)*
