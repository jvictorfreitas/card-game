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
- Classificação: decisão de design pendente
- Severidade: moderado
- Status: Reportado — aguardando decisão de design (registrado em OPEN_DECISIONS.md §Pendentes)
- Versão afetada: todas as versões até resolução
- Detectado em: análise de regras pré-implementação
- Descrição: A regra atual não especifica explicitamente se defensor convencional na retaguarda pode ou não retaliar; Dragão na retaguarda com Alcance pode retaliar se o alvo for alcançável.
- Referência de regra: GAME_RULES.md, OPEN_DECISIONS.md §Pendentes
- Resolução: —

---

## Bugs confirmados

### KI-002 — Desalinhamento vertical entre área visual e área de interação do mouse
- Classificação: bug
- Severidade: bloqueante (impede uso da interface durante playtest humano)
- Status: Aguardando validação manual — correções A+B aplicadas em `project.godot`; aguarda confirmação do Game Designer em Windows Display Scaling 100%/125%/150%, modos embutido e standalone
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

## Histórico resolvido

*(Nenhum registrado.)*
