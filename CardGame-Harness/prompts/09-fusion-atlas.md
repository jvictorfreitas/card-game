# Etapa 09 — Fusion Atlas
Siga AGENTS.md e o workflow do Harness. Trabalhe exclusivamente nesta etapa, uma subetapa por vez (uma issue, uma branch e um PR por subetapa, a partir de `main`).

## Objetivo
Enciclopédia visual e interativa, acessada pelo botão "Receitas de fusão" do menu principal, que permite explorar todas as cartas e receitas de fusão possíveis. Referência visual e de navegação: a Passive Skill Tree de Path of Exile. Exclusivamente informativa e read-only (DEC-ATL-001).

## Subetapas
- 09A — Fusion Recipe Enumeration (issue #45)
- 09B — Fusion Graph Model and Layout (issue #46)
- 09C — Godot Fusion Atlas UI (issue #47)
- 09D — Validation and Playtest (issue #48)

## Requisitos específicos
### Menu (09C)
- Botão "Receitas de fusão" no menu principal; abre uma cena independente com botão de retorno ao menu.
- Identidade dark fantasy e redimensionamento existentes (DEC-UI-001, DEC-UI-002).

### Enumeração (09A)
- Enumerar programaticamente todas as receitas a partir do catálogo e do `FusionResolver` (DEC-ATL-003): sem segundo motor de regras, sem lista manual, sem dados mockados.
- Respeitar arquétipos, elementos, facções e níveis (FUSION_RULES); incluir duas cópias da mesma carta; eliminar receitas equivalentes por inversão quando a ordem não altera o resultado; preservar todas as receitas distintas de um mesmo resultado.
- Base+Base mista: duas receitas, uma por Avançada possível, marcadas como escolha (DEC-ATL-002).
- Identidade oficial das cartas pelo catálogo (ver KI-021). Nenhuma carta ou partida é modificada.
- Extração pura do sistema existente preserva integralmente o comportamento, com testes de regressão.

### Grafo (09B)
- Grafo direcionado: `CardNode` (Id, nome, arquétipos, elementos, facção, nível, poder, habilidade, referência à arte) e `FusionRecipeNode` (Id, dois ingredientes, resultado, tipo de fusão).
- Conexões: Ingrediente A + Ingrediente B → Receita → Resultado. Uma carta nunca é duplicada visualmente.

### Layout (09B)
- Radial, determinístico e estável, com seis setores: Guerreiro, Mago, Dragão, Zumbi, Fada, Demônio.
- Base no anel externo, Avançadas no intermediário, Lendárias especializadas no interno, Lendárias híbridas na interseção entre arquétipos; subagrupamento por elemento.
- Sem sobreposição de nós, cruzamentos minimizados; nenhuma carta ou receita omitida.

### Interface (09C)
- Seletor Ordem/Destruição, uma facção por vez; ao alternar, atualizar nós, conexões, busca, filtros, seleção e painel. Sem conexões entre facções.
- Reutilizar as artes existentes (`CardArt`); nenhum asset novo obrigatório.
- Semantic zoom em três níveis com limites configuráveis e posições preservadas: distante (nós simples, conexões carta→carta, nível, agrupamentos — DEC-ATL-004), intermediário (miniaturas, bordas por nível, indicadores elementais, nós de receita), próximo (arte, nome, arquétipos, elementos, poder).
- Navegação: roda do mouse, arrastar para mover, botões de zoom, restaurar vista, centralizar na seleção, busca por nome ou atributos, seleção de cartas e receitas.
- Seleção de carta destaca o nó, receitas que a produzem e seus ingredientes, receitas em que é ingrediente; esmaece o resto; atualiza o painel. Seleção de receita destaca ingredientes e resultado. Seleção pode ser limpa.
- Painel lateral: arte, nome, arquétipos, elementos, facção, nível, poder, habilidade, receitas de origem e de uso; ingredientes e resultados clicáveis; duas cópias indicadas explicitamente.
- Filtros visuais: arquétipo, elemento, nível, tipo de fusão, especializada/híbrida.
- Desempenho: grafo em cache, sem reconstrução por frame; texturas reutilizadas; culling e níveis de detalhe.

## Fora do escopo
Desbloqueio, progressão, consumo de cartas ou recursos, fusões reais, alteração de partida, catálogo ou regras; novos assets; dependências externas; correção de KI-021.

## Critérios específicos
Ver ACCEPTANCE_CRITERIA (Fusion Atlas). Validar acesso e retorno pelo menu; enumeração completa; ausência de cartas e receitas duplicadas; receitas alternativas e de cópias idênticas; consistência com o sistema real de fusões; ausência de conexões órfãs; separação e alternância de facção; filtros; busca; seleção e destaque; navegação entre ingredientes e resultados; zoom, pan e transições de detalhe; nenhuma alteração de estado de gameplay; nenhuma regressão.

## Decisões
DEC-ATL-001 a DEC-ATL-004 (OPEN_DECISIONS). KI-021 registrado, correção fora desta etapa.
