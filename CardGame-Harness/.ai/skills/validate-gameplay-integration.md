# validate-gameplay-integration

Procedimento para validar, de ponta a ponta, a cadeia **interação Godot → `GameCommand` → Game Core → `GameState`/`GameEvent` → atualização visual** para cada mecânica do MVP.

Complementa run-tests, validate-ui, validate-fusion e validate-ability-interactions sem duplicá-las. Aplica-se a toda tarefa que altere ou dependa da integração entre `src/CardGame.Godot/` e `CardGame.Core` (SelectionController, GameScene, componentes que emitem comandos ou reagem a eventos, TurnEngine quando a mudança afeta a UI).

## 0. Fronteira de responsabilidades

| Assunto | Skill responsável | Esta Skill |
|---|---|---|
| Executar build/suíte, baseline, diff | run-tests | Apenas exige que os testes citados aqui existam e passem |
| Identidade visual, tokens, resolução, privacidade, ciclo de vida KI | validate-ui | Apenas verifica que a visualização reflete o `GameState` após o comando |
| Regras de compatibilidade e identidade de fusão | validate-fusion | Apenas verifica que a UI envia a fusão correta e reflete o resultado |
| Ordem de gatilhos, prevenção, overflow, encadeamento | validate-ability-interactions | Apenas verifica que a PendingChoice chega à UI, é respondida e a partida continua |
| Sessões Hot Seat, coleta de métricas | run-playtest | Fornece o roteiro manual por mecânica usado nessas sessões |

Esta Skill valida o **contrato entre camadas**, não a regra de jogo em si. Se a regra estiver errada, o problema pertence à Skill de domínio correspondente.

## 1. Pré-requisitos

- Ler `docs/UI_INTERACTIONS.md` (seções do fluxo testado), `docs/ARCHITECTURE.md` e `docs/KNOWN_ISSUES.md` (bugs abertos ou reabertos da mecânica).
- Identificar os modos do `SelectionController` envolvidos (`Idle`, `HandCardSelected`, `BoardCardSelected`, `FusionFirstMaterial`, `FusionAwaitSecond`, `FusionAwaitDestination`, `PendingChoice`). Se os modos mudarem no código, usar os nomes atuais e registrar a divergência.
- Registrar commit, seed e deck usados em cada cenário.

## 2. Cadeia de validação (10 pontos)

Todo cenário obrigatório (§3) percorre os dez pontos abaixo. Cada ponto deve ter evidência classificada conforme §5.

| # | Ponto | O que verificar |
|---|---|---|
| V1 | Estado inicial | Snapshot relevante do `GameState`: jogador atual, fase, ações disponíveis, zonas, posições, HP, `PendingChoice == null` (ou a esperada), partida não encerrada. Modo da UI = `Idle`. |
| V2 | Seleção visual | O clique seleciona o objeto correto (carta da mão, célula, unidade); coordenada visual → `BoardPosition` via mecanismo centralizado (DEC-UI-004); destaques exibidos correspondem aos alvos/destinos que o Core considera válidos — nem mais, nem menos. |
| V3 | Modo de interação | Transição para o modo esperado; cliques irrelevantes neste modo são ignorados ou cancelam conforme `UI_INTERACTIONS.md` §11; nenhum modo "fantasma" sobrevive de seleção anterior. |
| V4 | Comando enviado | Exatamente um `GameCommand` do tipo correto, com jogador, instâncias e posições corretos. Nenhum comando enviado em cancelamento ou em prévia. Nenhuma regra calculada na UI para montá-lo. |
| V5 | Resultado do comando | `CommandResult.IsSuccess` conforme esperado; em `Fail`, mensagem exibida e estado visual inalterado (DEC-UI-003). A UI sempre inspeciona o resultado antes de prosseguir. |
| V6 | Mutação do `GameState` | Apenas as mutações previstas ocorreram (zonas, posições, poder, dano, ações consumidas, HP, `PendingChoice`, jogador atual). Em `Fail`, estado idêntico ao snapshot V1. |
| V7 | Eventos produzidos | Sequência e tipos de `GameEvent` esperados, na ordem do Core; nenhum evento de sucesso em rejeição; Battle Log consome esses eventos (e não estado inferido). |
| V8 | Atualização visual | Tabuleiro, mão, HUDs, Battle Log e painéis refletem o novo `GameState` — renderização derivada do estado, não de suposição local. Sem cartas duplicadas, órfãs ou em posição antiga. |
| V9 | Restauração do modo | Após sucesso, falha ou cancelamento, o `SelectionController` volta ao modo correto (normalmente `Idle`; `PendingChoice` se o Core criou uma) e limpa seleções/destaques residuais. |
| V10 | Ações subsequentes | Ações habilitadas na UI = ações que o Core aceitaria agora (ex.: invocação consumida desabilita invocar/fundir; unidade que atacou não ataca de novo; outras unidades continuam selecionáveis; botão de fim de turno disponível). Uma ação subsequente válida é executada com sucesso para provar que a interface não travou. |

## 3. Cenários obrigatórios

Cada cenário lista o mínimo; acrescente variações quando a alteração tocar o fluxo. Para cada um, executar caminho de sucesso **e** ao menos uma rejeição.

### 3.1 Invocação (`UI_INTERACTIONS.md` §3)
- Sucesso: mão → célula vazia válida da retaguarda; carta sai da mão, aparece na posição, ação de invocação consumida.
- Rejeição: célula ocupada/inválida e segunda invocação no turno; nenhuma mutação, modo restaurado.
- V10: após invocar, fusão indisponível; movimento/ataque de outras unidades continuam disponíveis.

### 3.2 Movimentação individual (§5)
- Sucesso: unidade selecionada → destino destacado → `MoveCommand`; apenas aquela unidade muda de posição.
- Rejeição: destino não destacado, unidade atordoada, unidade que já agiu.
- V10: as demais unidades continuam movíveis; a unidade movida respeita as regras de ação restantes.
- Regressão obrigatória: movimento não bloqueado por `PendingChoice` residual (BUG-PT-003).

### 3.3 Ataque (§6 e §7)
- Sucesso contra unidade: alvos destacados = `GetValidTargets`; dano, retaliação, destruição e overflow refletidos no tabuleiro e HUD.
- Ataque direto: disponível na UI somente quando `IsDirectAttackAvailable`; HP do adversário atualizado.
- Rejeição: alvo fora de alcance/protegido por Provocar, unidade que já atacou.
- V10: unidade que atacou fica sem ação; destruídas somem do tabuleiro e não permanecem selecionáveis.

### 3.4 Fusão (§4A–4E, DEC-UI-006, DEC-UI-008)
- Caminhos: mão+mão (com escolha de destino), mão+campo, campo+campo, e fluxo com carta pré-selecionada.
- Prévia consulta o Core sem mutar estado; cancelar na prévia não envia comando nem consome ação.
- Prévia inválida: confirmação desabilitada, resultado exibido como inválido.
- Sucesso: materiais removidos, nova instância na posição escolhida pelo jogador, ação consumida.
- Regressões obrigatórias: destino mão+mão escolhido pelo jogador, não a posição mais à esquerda (BUG-PT-006); slot de resultado inválido nunca vazio (BUG-PT-002).

### 3.5 Seleção de alvos (§8)
- `PendingChoice` criada pelo Core → modo `PendingChoice`, painel exibido para o jogador responsável (HotSeatOverlay se não for o ativo).
- Somente alvos válidos da escolha são selecionáveis; confirmação habilitada ao atingir a quantidade exigida.
- Rejeição: alvo inválido ou resposta rejeitada pelo Core → escolha não consumida, painel reaberto (`CheckPendingChoice`).
- Comandos de gameplay bloqueados na UI enquanto houver escolha pendente.
- Regressão obrigatória: a escolha sempre resolve e a partida continua (BUG-PT-004).

### 3.6 Resolução de habilidades
- Gatilhos automáticos (OnEnter, OnKill, AfterCombat, OnDestroyed etc.) disparados pelo comando aparecem no Battle Log e no tabuleiro na ordem dos eventos do Core.
- Habilidade com alvos insuficientes: sem painel, sem travamento (DEC-ABL-002).
- Habilidade obrigatória: sem botão de cancelar (DEC-ABL-003).
- Encadeamento com nova `PendingChoice` no meio da fila: UI volta ao modo `PendingChoice` e depois ao modo correto.

### 3.7 Troca de turno (§9, DEC-UI-005)
- `EndTurnCommand` → jogador atual alterado, ações renovadas, atordoamentos expirados conforme Core, compra refletida na mão.
- Seleções e destaques do jogador anterior limpos; perspectiva invertida (DEC-UI-004); HotSeatOverlay antes de revelar a mão.
- V10: o novo jogador consegue invocar, mover e atacar; o anterior não consegue agir.

### 3.8 Encerramento da partida (§10)
- Vitória por HP ≤ 0 (combate e habilidade), empate simultâneo e deck vazio quando aplicável.
- GameEndPanel exibe resultado coerente com o `GameState`; todos os comandos subsequentes rejeitados e controles de gameplay desabilitados.
- Reinício cria partida nova com estado inicial válido (V1) e modo `Idle`.

## 4. Testes de regressão para bugs recorrentes

- Todo bug de integração corrigido (BUG-PT-*, KI-* de interação) exige teste de regressão que falharia antes da correção, nomeado com o ID (ex.: `..._Regression_BUG_PT_004`).
- Preferir teste automatizado na camada mais baixa que reproduz a falha:
  1. Core (xUnit em `tests/CardGame.Core.Tests/`): sequência de comandos, estado e eventos.
  2. Lógica de UI sem nós Godot (ex.: `SelectionController`): transições de modo e comandos emitidos, se houver projeto de testes que a referencie.
  3. Roteiro manual reproduzível em Godot, quando a falha depende de input, renderização ou cena.
- Se a camada 2 não tiver projeto de testes, registrar a lacuna como pendência no relatório; não criar infraestrutura fora do escopo autorizado.
- Bug que reaparecer: reabrir o mesmo identificador (validate-ui §9.2) e adicionar o cenário que escapou ao teste existente.
- Regressões mínimas atuais: BUG-PT-002, BUG-PT-003, BUG-PT-004, BUG-PT-006, KI-002 (manual, Display Scaling).

## 5. Evidências automatizadas vs. manuais

| Tipo | Exemplos | Prova | Não prova |
|---|---|---|---|
| **Automatizada** | Testes xUnit do Core; testes da lógica de seleção sem Godot; simulador (`tools/CardGame.Simulator`) | V1, V4 (forma do comando), V5, V6, V7, V9 e V10 no nível lógico | Clique real, hit-box, renderização, overlay, perspectiva visual |
| **Manual** | Execução no Godot (editor e standalone), screenshot, transcrição do Battle Log, observação do Game Designer | V2, V3, V8 e V10 percebidos pelo jogador; cancelamentos; Hot Seat | Ausência de regressão em casos não exercitados |

Regras:
- Cada ponto V1–V10 de cada cenário recebe a marcação `[auto]`, `[manual]` ou `[pendente]`, com referência (nome do teste, arquivo de evidência, data/observador).
- Build verde e testes aprovados não substituem a evidência manual de V2, V3 e V8 (validate-ui §9.2).
- Evidência manual só é registrada como obtida após execução real; quando o agente não puder executar o Godot, fornecer roteiro e marcar `[pendente]` (run-tests). Não simular evidência.
- Evidências manuais nomeadas conforme run-playtest §6.

## 6. Relatório

Para cada cenário de §3 tocado pela tarefa, entregar uma matriz:

```
Cenário: <3.x nome>   Commit: <hash>   Seed/deck: <valor>
V1 [auto|manual|pendente] <referência>
...
V10 [auto|manual|pendente] <referência>
Regressões: <IDs cobertos e testes correspondentes>
Falhas: <KI-NNN registrados/atualizados>
```

Cenários não afetados pela tarefa podem ser declarados "não exercitados", com justificativa.

## 7. Restrições

- Não implementar regras de jogo na UI para "fazer o cenário passar"; corrigir na camada correta.
- Não alterar regras, balanceamento ou decisões aprovadas durante a validação.
- Falha em qualquer ponto V1–V10 bloqueia a conclusão da tarefa até correção ou decisão explícita do Game Designer.
- Problemas encontrados seguem o registro e ciclo de vida de validate-ui §9.
