# create-scene

Workflow para criar ou modificar cenas Godot no projeto CardGame.Godot.

## Pré-requisitos
Antes de criar qualquer cena, leia:
- `docs/UI_DESIGN.md` — identidade visual, tokens, estrutura de telas, estados visuais.
- `docs/UI_INTERACTIONS.md` — fluxos de interação aprovados.
- `docs/OPEN_DECISIONS.md` — decisões DEC-UI-001 a DEC-UI-007.

## Estrutura obrigatória

1. **Componentes reutilizáveis primeiro.** Crie `CardView`, `BoardCell`, `PlayerHUD`, `BattleLog`, `ActionPanel`, `DetailPanel` como cenas independentes em `scenes/components/` antes de montar telas compostas.

2. **Design Tokens.** Use exclusivamente os tokens definidos em `res://themes/main_theme.tres`. Não hardcode cores, tamanhos de fonte ou espaçamentos em scripts ou propriedades de nó.

3. **Hierarquia de nós.** Siga a estrutura aprovada em `docs/UI_DESIGN.md` (seção 4). Use `Control`, `HBoxContainer`, `VBoxContainer`, `GridContainer`, `AspectRatioContainer` conforme a hierarquia. Anchors em modo stretch para painéis de borda; anchors centrados para o tabuleiro.

4. **Sem regras de negócio.** Scripts de cena enviam `GameCommand` ao `TurnEngine` e reagem a `GameEvent`. Nunca calculam dano, validam fusão ou determinam alvos diretamente.

5. **Coordenadas visuais.** Toda inversão de perspectiva passa pelo mecanismo centralizado (DEC-UI-004). Componentes individuais não invertem coordenadas.

6. **Validação de resolução.** Teste cada cena nova em 1920 × 1080 e 1280 × 720 (`Window > Size` no editor Godot) antes de considerar pronto.

## Checklist por cena

- [ ] Nós nomeados de acordo com a estrutura em `UI_DESIGN.md`.
- [ ] Todos os estados visuais implementados (seção 7 de `UI_DESIGN.md`).
- [ ] Fluxo de interação correspondente implementado (`UI_INTERACTIONS.md`).
- [ ] Feedback de `CommandResult.Fail` exibido sem alterar estado visual.
- [ ] Cena testada nas duas resoluções aprovadas.
- [ ] Skill `validate-ui` executada ao final da etapa.
