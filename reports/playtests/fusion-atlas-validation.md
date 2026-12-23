# Validação — Fusion Atlas (Etapa 09D, issue #48)

**Data:** 2026-12-23
**Branch:** `test/fusion-atlas-validacao` (base `main` em 82d38c4, após o PR #51)
**Executado por:** agente (Claude Code) na parte automática; Game Designer na parte manual

---

## 1. Validação automática (agente)

| Verificação | Comando | Resultado |
|---|---|---|
| Build da solução | `dotnet build CardGame.slnx` | 0 erros, 2 avisos antigos (xUnit2013 em `AbilityResolverTests.cs`) |
| Testes do Core (enumeração, grafo, layout, busca, filtros, destaque, índice espacial) | `dotnet test tests/CardGame.Core.Tests` | 478 aprovados, 0 falhas |
| E2E do Atlas (novo) | `godot --headless --path src/CardGame.Godot res://e2e/fusion_atlas.tscn` | 81 OK, 0 falhas, exit 0 |
| E2E da partida (regressão) | `playtest_fixes`, `stun_flow`, `playtest_replay`, `match_log` | 198 / 43 / 9 / 15 OK, 0 falhas |

### O que o E2E `fusion_atlas` cobre (com mouse e teclado simulados)

1. **Menu:** o botão "Receitas de fusão" abre `FusionAtlas.tscn`; "← Voltar ao menu" volta a `MainMenu.tscn`.
2. **Dados:** 216 cartas e 804 receitas por facção; culling desenha só uma parte do mapa.
3. **Seleção por clique:** clicar numa carta seleciona, destaca e esmaece o resto, e preenche o painel com as receitas de origem e de uso.
4. **Links do painel:** clicar num ingrediente ou resultado seleciona a carta e centraliza a câmera nela; "×2" para duas cópias e "(escolha)" para Base+Base mista aparecem nas linhas certas.
5. **Receita no mapa:** clicar num losango seleciona a receita e destaca só os dois ingredientes e o resultado.
6. **Limpar seleção:** clique no fundo, botão "Limpar seleção" e Esc.
7. **Zoom:** roda do mouse e botões +/− passam pelos três níveis de detalhe; a carta sob o cursor fica parada (desvio de 0,00 px); limites 0,08 e 2,5 respeitados.
8. **Pan:** arrastar move a câmera na direção do gesto; "Restaurar vista" e "Centralizar" funcionam.
9. **Facção:** Ordem ↔ Destruição troca o mapa e remove a seleção incompatível.
10. **Filtros:** arquétipo, elemento, nível, tipo de fusão e especializada/híbrida mudam as contagens de forma coerente; "Limpar filtros" volta a 216.
11. **Busca:** digitar mostra até 12 resultados, sem acento e sem maiúsculas; clicar ou Enter seleciona e centraliza; a busca respeita a facção e os filtros; mensagem quando não há resultado; Esc fecha a lista.
12. **Sem efeito na partida:** uma partida é iniciada (seed 4242) antes do teste; o estado dela é idêntico depois de usar o Atlas.

### Problema encontrado e corrigido nesta etapa

- **Esc não fechava a lista de resultados da busca** quando o campo de busca tinha o foco: o campo consumia a tecla antes da tela. Corrigido em `FusionAtlasScreen.cs`: com o foco na busca, Esc fecha a lista e tira o foco do campo. O próximo Esc limpa a seleção, como já descrito em UI_INTERACTIONS §15.

---

## 2. Roteiro de validação manual (Game Designer)

Abra o projeto no Godot e rode o jogo (F5). Teste em janela grande (1920 × 1080) e depois redimensione para cerca de 1280 × 720. Anote **OK**, **Falha** ou um comentário em cada linha.

| # | O que fazer | O que deve acontecer | Resultado |
|---|---|---|---|
| M1 | No menu, clique em "Receitas de fusão" | O Atlas abre mostrando a facção Ordem, com os seis setores identificados | |
| M2 | Observe o mapa sem mexer | Base fora, Avançadas no meio, Lendárias especializadas para dentro, híbridas entre os setores; está legível? | |
| M3 | Gire a roda do mouse sobre uma carta, aproximando e afastando | A carta fica sob o cursor; aparecem losangos de receita e depois arte, nome e poder; transição sem saltos | |
| M4 | Arraste o fundo com o mouse | O mapa acompanha o gesto, sem travar | |
| M5 | Use "−", "+", "Restaurar vista" | Zoom suave; "Restaurar vista" mostra o mapa inteiro com os rótulos dos setores | |
| M6 | Clique numa carta Avançada | Ela fica destacada, o resto esmaece; o painel mostra arte, atributos, habilidade, "Como obter" e "Usada em" | |
| M7 | No painel, clique num ingrediente e depois num resultado | A câmera vai até a carta clicada e o painel muda para ela | |
| M8 | Procure uma receita com "×2" e uma com "(escolha)" | As marcações aparecem e fazem sentido para você | |
| M9 | Aproxime o zoom e clique num losango de receita | Só os dois ingredientes e o resultado ficam destacados | |
| M10 | Clique no fundo; depois selecione de novo e aperte Esc | A seleção some nos dois casos | |
| M11 | Digite "lendaria fogo fada" na busca | Lista de Lendárias de Fogo com Fada, mesmo sem acento; clique numa → seleciona e centraliza | |
| M12 | Com a lista aberta, aperte Esc | A lista fecha | |
| M13 | Troque para Destruição | Mapa, painel e busca mudam para a outra facção; nenhuma carta de Ordem aparece | |
| M14 | Marque filtros (um arquétipo, um elemento, só Lendárias, só híbridas) | O mapa mostra só o que foi filtrado, sem conexões soltas; "Limpar filtros" volta tudo | |
| M15 | Redimensione a janela para cerca de 1280 × 720 | Barra, filtros e painel continuam utilizáveis, sem texto cortado | |
| M16 | Clique em "← Voltar ao menu" e inicie uma partida | O menu volta; a partida começa normalmente | |
| M17 | Impressão geral | O Atlas ajuda a entender as fusões? Desempenho fluido? Algo confuso ou que falte? | |

**Observações livres:**

---

## 3. Conclusão

- Parte automática: aprovada (seção 1).
- Parte manual: **pendente**. A Etapa 09 só é marcada como concluída em `TASKS.md` depois que o Game Designer preencher a seção 2 sem falhas bloqueantes. Falhas viram itens em `KNOWN_ISSUES.md` ou correções nesta mesma issue.
