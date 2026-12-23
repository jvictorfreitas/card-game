# UI Design — Card Game MVP

Documento de referência para a identidade visual e estrutura da interface.
Decisões aprovadas: DEC-UI-001, DEC-UI-002, DEC-UI-004, DEC-UI-007.
Itens marcados com **[PROPOSTA]** ainda não foram aprovados e devem ser confirmados antes da implementação.

---

## 1. Identidade visual (DEC-UI-001)

Estilo: **Dark Fantasy minimalista**.

Princípios:
- Fundos escuros como base de todas as telas.
- Contraste adequado entre texto, elementos interativos e fundos.
- Elementos decorativos discretos; sem ornamentos que comprometam a legibilidade.
- Hierarquia visual clara: informação primária (Poder, HP) > secundária (nome, habilidade) > auxiliar (faction, nível).
- Consistência de estilo entre todos os componentes da interface.
- Diferenciação visual de níveis (Base / Advanced / Legendary), facções (Order / Destruction) e estados (selecionado, atordoado, sem ação).

Restrições:
- Arte por arquétipo e por Lendário híbrido, não por definição (DEC-UI-001 revisada em 2026-12-18): 6 ilustrações de arquétipo (Base, Avançado e Lendário especializado) + 15 de Lendários híbridos. Nível, facção e elemento aparecem na moldura, não na ilustração. Arquivos e convenção de nomes: §6.
- Todos os Design Tokens centralizados em um recurso `Theme` do Godot (`res://themes/main_theme.tres`).

---

## 2. Design Tokens **[PROPOSTA]**

> A paleta exata e os tokens abaixo são propostas sujeitas à aprovação (DEC-UI-001).

### 2.1 Paleta de cores

| Token | Hex | Uso |
|---|---|---|
| `color_bg_deep` | `#0A0A12` | Fundo de tela, áreas vazias |
| `color_bg_panel` | `#141420` | Painéis, HUD, mão |
| `color_bg_card` | `#1A1A2E` | Fundo de carta no tabuleiro |
| `color_bg_card_hand` | `#161624` | Fundo de carta na mão |
| `color_border_default` | `#2A2A45` | Borda padrão de carta e célula |
| `color_border_hover` | `#6B8FCF` | Hover de carta/célula |
| `color_border_selected` | `#4A6FA5` | Carta/célula selecionada |
| `color_border_valid` | `#2D6B4A` | Destino ou alvo válido |
| `color_border_enemy` | `#6B2D2D` | Alvo inimigo |
| `color_border_material` | `#8B6B1A` | Material de fusão selecionado |
| `color_text_primary` | `#E8E8F0` | Texto principal |
| `color_text_secondary` | `#9898B8` | Texto secundário |
| `color_text_muted` | `#5A5A80` | Texto desabilitado/irrelevante |
| `color_text_power` | `#FFD980` | Valor de Poder |
| `color_text_hp_ok` | `#80E0A0` | HP acima de 50% |
| `color_text_hp_low` | `#E08060` | HP abaixo de 50% |
| `color_state_stunned` | `#5A4A6B` | Sobreposição de atordoamento |
| `color_faction_order` | `#C4A44A` | Acento facção Ordem |
| `color_faction_destruction` | `#8B3030` | Acento facção Destruição |
| `color_level_base` | `#4A5A6B` | Indicador nível Base |
| `color_level_advanced` | `#7A6040` | Indicador nível Avançado |
| `color_level_legendary` | `#7A4A7A` | Indicador nível Lendário |
| `color_log_event` | `#A0A0C8` | Entrada padrão no Battle Log |
| `color_log_damage` | `#E07070` | Dano no Battle Log |
| `color_log_heal` | `#70C090` | Cura no Battle Log |
| `color_log_ability` | `#A070D0` | Habilidade no Battle Log |

### 2.2 Tipografia **[PROPOSTA]**

| Token | Valor | Uso |
|---|---|---|
| `font_family` | Monospace (Godot default) | Todos os textos |
| `font_size_title` | 24px | Títulos de tela, resultado |
| `font_size_hud` | 16px | HP, Poder no HUD |
| `font_size_card_name` | 14px | Nome da carta |
| `font_size_card_stat` | 12px | Stats, habilidade, estado |
| `font_size_log` | 11px | Entradas do Battle Log |
| `font_size_button` | 14px | Botões de ação |

### 2.3 Espaçamentos e tamanhos **[PROPOSTA]**

Referência 1920 × 1080 (escalam proporcionalmente com DEC-UI-002):

| Token | Valor | Uso |
|---|---|---|
| `card_width_board` | 100px | Carta no tabuleiro |
| `card_height_board` | 140px | Carta no tabuleiro |
| `card_width_hand` | 90px | Carta na mão |
| `card_height_hand` | 126px | Carta na mão |
| `board_cell_w` | 112px | Célula do tabuleiro (incluindo gutter) |
| `board_cell_h` | 152px | Célula do tabuleiro |
| `gutter` | 8px | Espaçamento entre componentes |
| `panel_padding` | 12px | Padding interno de painéis |
| `hand_max_width` | 600px | Largura máxima da área da mão |

---

## 3. Resolução e redimensionamento (DEC-UI-002)

- **Resolução de referência:** 1920 × 1080.
- **Proporção suportada:** 16:9. Outras proporções não são distorcidas; barras laterais/superiores são aceitas.
- **Mecanismo:** `CanvasLayer` com modo `SubViewport` ou `Window` scaling mode `canvas_items`.
- **Nós:** Usar `Control`, `HBoxContainer`, `VBoxContainer`, `GridContainer`, `AspectRatioContainer` conforme a hierarquia. Anchors em modo stretch para painéis de borda; anchors centrados para o tabuleiro.
- **Validação obrigatória:** 1920 × 1080 e 1280 × 720 durante o desenvolvimento.

---

## 4. Estrutura das telas

### 4.1 Menu Principal

```
MainMenu (CanvasLayer)
  └─ CenterContainer
       └─ VBoxContainer
            ├─ Label (título do jogo)
            ├─ Button "Iniciar Partida"
            ├─ Button "Receitas de fusão"   (Fusion Atlas, §4.6)
            └─ Button "Sair"
```

### 4.2 Tela de Partida

```
GameScene (Node)
  ├─ BackgroundRect
  ├─ HotSeatOverlay (oculto por padrão — DEC-UI-005)
  ├─ FusionPreview (oculto por padrão — DEC-UI-006)
  ├─ PendingChoicePanel (oculto por padrão)
  ├─ GameEndPanel (oculto por padrão)
  │
  ├─ TopArea (VBoxContainer)
  │    ├─ OpponentHUD (HP, nome, "Deck: N cartas", cartas na mão ocultas)
  │    └─ BattleLog (ScrollContainer com entradas de texto)
  │
  ├─ BoardArea (GridContainer 5×4 — 2 linhas por jogador)
  │    └─ BoardCell × 20 (cada um pode conter um CardView)
  │
  ├─ BottomArea (VBoxContainer)
  │    ├─ ActivePlayerHUD (HP, nome, "Deck: N cartas", ações disponíveis)
  │    ├─ HandArea (HBoxContainer com CardView)
  │    └─ ActionPanel (botões: Fundir, Encerrar Turno, Cancelar)
  │
  └─ DetailPanel (painel lateral — carta selecionada)
```

### 4.3 Tela de Passagem de Controle (Hot Seat)

```
HotSeatOverlay (Panel — cobre toda a tela)
  └─ VBoxContainer
       ├─ Label "Vez de [NomeJogador]"
       ├─ Label "Confirme que o jogador anterior se afastou."
       └─ Button "Confirmar"
```

### 4.4 Prévia de Fusão

```
FusionPreview (Panel)
  ├─ Label "Prévia de Fusão"
  ├─ HBoxContainer
  │    ├─ CardView (Material 1)
  │    ├─ Label "+"
  │    ├─ CardView (Material 2)
  │    ├─ Label "→"
  │    └─ CardView (Resultado)
  ├─ Label "Destino:" + DestinationSelector
  ├─ Button "Confirmar Fusão"
  └─ Button "Cancelar"
```

### 4.5 Tela de Encerramento

```
GameEndPanel (Panel)
  ├─ Label (resultado: Vitória / Derrota / Empate)
  ├─ Button "Nova Partida"
  └─ Button "Menu Principal"
```

### 4.6 Receitas de fusão — Fusion Atlas (Etapa 09C, DEC-ATL-001 a 005)

Tela read-only, em `scenes/FusionAtlas.tscn` (script `scripts/FusionAtlasScreen.cs`). Os dados vêm do cache `CardGame.Core.Atlas.FusionAtlas`; a tela não lê nem altera partida (`GameManager` não é usado).

```
FusionAtlas (Control, FusionAtlasScreen)
  ├─ Background (ColorRect BgDeep + arte bg_menu)
  ├─ Root (VBoxContainer)
  │    ├─ TopBar: "← Voltar ao menu" · título · [Ordem][Destruição] · Search (LineEdit)
  │    │          · "−" · "+" · "Restaurar vista" · "Centralizar" · "Limpar seleção"
  │    └─ Body (HBoxContainer)
  │         ├─ FilterPanel (250 px): Arquétipo, Elemento, Nível, Tipo de fusão (CheckBox),
  │         │                        Lendárias (Todas / Só especializadas / Só híbridas), "Limpar filtros"
  │         ├─ Canvas (AtlasCanvas, expande): mapa desenhado em _Draw
  │         └─ SidePanel (420 px): carta ou receita selecionada, listas de receitas com links
  └─ SearchPopup (lista de até 12 resultados sob a busca)
```

- **Mapa:** layout radial do Core (09B), Guerreiro no topo; nomes dos setores fora do anel Base; anéis e divisões de setor como guias discretas.
- **Zoom semântico** (limites em `AtlasZoomSettings`, exportados em `FusionAtlasScreen`: mín. 0,08, máx. 2,5, intermediário a partir de 0,40, próximo a partir de 0,90):
  - *Distante:* pontos por nível (cinza Base, dourado Avançada, lilás Lendária; anel extra = híbrida), ligações carta → carta (DEC-ATL-004), nomes dos setores.
  - *Intermediário:* miniatura da arte (52×78 unidades, proporção 2:3), borda na cor do nível (dupla para híbrida), marcadores de elemento nas cores de DEC-UI-012, losangos de receita (cor por tipo: Base+Base dourado, Avançada+Base verde-água, Avançada+Avançada lilás; vazado = receita com escolha) e arestas.
  - *Próximo:* também nome, arquétipos · elementos (PT-BR) e Poder no canto; "×2" junto à receita de duas cópias.
- **Seleção:** borda/anel `AtlasSelection`; o que não está relacionado fica com opacidade `AtlasDimmedAlpha` (0,14); arestas das receitas destacadas em branco.
- **Painel lateral:** sem seleção, contagem visível e legenda; com carta, `CardDetailsView` (sem status de partida), "Produzida por (N)" e "Usada em (N)"; com receita, tipo, aviso de cópias/escolha, ingredientes → resultado e a carta resultante. Nomes com o nível entre parênteses, porque o catálogo repete nomes entre níveis.
- **Tokens:** cores do Atlas em `UITheme` (seção Fusion Atlas); textos PT-BR em `ui/CardTexts.cs`.
- **Resolução:** mesmo stretch `canvas_items` do jogo; validado por captura em 1920 × 1080 e 1280 × 720.

---

## 5. Componentes reutilizáveis

| Componente | Arquivo | Descrição |
|---|---|---|
| `CardView` | `scenes/components/CardView.tscn` | Carta em qualquer contexto |
| `BoardCell` | `scenes/components/BoardCell.tscn` | Célula do tabuleiro |
| `PlayerHUD` | `scenes/components/PlayerHUD.tscn` | HP, nome, cartas restantes no deck (ambos os jogadores; contagem pública), contagem de mão |
| `BattleLog` | `scenes/components/BattleLog.tscn` | Registro de acontecimentos |
| `ActionPanel` | `scenes/components/ActionPanel.tscn` | Botões de ação contextual |
| `DetailPanel` | `scenes/components/DetailPanel.tscn` | Detalhes da carta selecionada |

---

## 6. Representação das cartas (CardView)

Cada `CardView` exibe, conforme o contexto (mão ou tabuleiro):

Layout com arte (issue #30, DEC-UI-001 revisada). A carta não tem texto além do Poder; nome, nível, facção, arquétipos, elementos, habilidade e estado ficam no painel de detalhes (`CardDetailsPanel`), que também mostra a ilustração inteira, sem corte, numa área 200×300 na proporção 2:3 das artes (issue #40), e o que a habilidade faz (issue #39). O mesmo conteúdo, sem ilustração, aparece na Prévia de Fusão.

| Elemento visual | Representa |
|---|---|
| Ilustração ocupando a carta | Arquétipo (ou dupla de arquétipos do híbrido) |
| Cor da moldura | Facção: Ordem `#C4A44A`, Destruição `#8B3030` (estados de seleção trocam a cor, §7) |
| Pontos no canto superior esquerdo | Nível: 1 Base `#A8B8C8`, 2 Avançado `#E0B060`, 3 Lendário `#D890E8` |
| Brilho na parte de baixo | Elemento: Fogo `#E0703A`, Água `#3A8FE0`, Ar `#A8D8C8`, Terra `#8A6A3A`; dois elementos = duas metades |
| Selo no canto inferior direito | Poder atual: dourado = base, vermelho = abaixo da base, verde = acima |
| Camada roxa | Atordoado (apenas tabuleiro) |
| Carta escurecida | Sem ação disponível (apenas tabuleiro) |
| Verso da facção | Monte de compra (HUD) e tela de passagem do Hot Seat |

**Arquivos** (`src/CardGame.Godot/assets/art/`, importados por `tools/import-art.ps1` a partir da pasta das imagens originais):

| Pasta | Arquivos | Formato |
|---|---|---|
| `cards/` | `card_{arquétipo}.jpg`, `legend_{a}_{b}.jpg` (arquétipos na ordem warrior, mage, dragon, zombie, fairy, demon) | 512×768 |
| `backs/` | `cardback_order.jpg`, `cardback_destruction.jpg` | 512×768 |
| `fx/` | `fx_{efeito}.png` (transparente; usados nas animações, DEC-UI-012) | 512×512 |
| `bg/` | `bg_board.jpg`, `bg_menu.jpg` | 1920×1080 |

O mapeamento carta → arquivo é uma regra (`CardArt.ArtName`), não uma lista: a arte final substitui os arquivos sem mudança de código. Arquivo ausente não é erro: o híbrido usa a arte do primeiro arquétipo, e fundos ausentes mantêm a cor lisa.

---

## 7. Estados visuais das cartas e células

| Estado | Indicador visual |
|---|---|
| Normal | Borda `color_border_default` |
| Hover | Borda `color_border_hover`, leve elevação de z-index |
| Selecionado (ativo) | Borda `color_border_selected`, fundo levemente clareado |
| Material de fusão | Borda `color_border_material`, ícone de fusão |
| Destino válido | Borda `color_border_valid` pulsante |
| Alvo inimigo | Borda `color_border_enemy` pulsante |
| Alvo inimigo informativo | Borda `color_border_enemy` fina (1 px): alvos de unidade atordoada ou que já atacou; não clicável para ataque |
| Alvo de habilidade | Borda `color_border_valid` ou `color_border_enemy` conforme tipo |
| Atordoado | Sobreposição semi-transparente `color_state_stunned` |
| Sem ação disponível | Fundo escurecido, `color_text_muted` nos stats |
| Carta da mão oculta (oponente) | Verso genérico, sem informações |

---

## 8. Hierarquia de informações

Prioridade decrescente na interface:

1. **HP dos jogadores** — sempre visível nos HUDs.
2. **Poder das unidades no tabuleiro** — fonte maior, sempre visível.
3. **Estados ativos** (atordoado, sem ação) — ícone/sobreposição sobre a carta.
4. **Destaques de ação** (alvos válidos, posições válidas) — destaques de borda.
5. **Nome e habilidade** — visíveis no painel de detalhes ao selecionar.
6. **Battle Log** — auxiliar, não bloqueia a visão do tabuleiro.

---

## 9. Diretrizes de redimensionamento

- O tabuleiro (10 células) deve ocupar a área central da tela, respeitando proporções.
- Usar `AspectRatioContainer` para o tabuleiro quando necessário.
- O painel de detalhes lateral pode colapsar em resoluções menores.
- O Battle Log pode ser minimizável.
- Nenhum texto deve ser cortado nas resoluções validadas.
- Nenhum componente deve sobrepor outro nas resoluções validadas.
- Testar com `Window > Size > 1920x1080` e `1280x720` no editor Godot.
