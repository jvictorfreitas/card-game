# Etapa 07 — Godot UI

Siga AGENTS.md e o workflow obrigatório do Harness v1.1.

Trabalhe exclusivamente na etapa 07, considerando as etapas 00 a 06 concluídas.

Utilize o agente `ui-designer` e as skills `create-scene` e `validate-ui`.

Leia `docs/UI_DESIGN.md` e `docs/UI_INTERACTIONS.md` antes de criar qualquer cena. Estes documentos são a fonte de verdade para identidade visual, estrutura de telas, tokens de design e fluxos de interação aprovados.

## Objetivo

Implementar uma interface gráfica funcional utilizando Godot .NET e C#, permitindo partidas completas entre dois jogadores locais no formato Hot Seat.

## 1. Integração arquitetural

O projeto CardGame.Godot deve consumir o CardGame.Core.

A interface não deve implementar regras de negócio.

Utilize os comandos, consultas, eventos, resultados e escolhas pendentes disponibilizados pelo Game Core.

Não duplique regras de fusão, combate, habilidades, movimentação ou turnos.

Caso o Core não disponibilize uma consulta necessária, identifique a necessidade no planejamento e proponha a menor extensão possível.

Carregue o catálogo e os decks iniciais a partir dos arquivos JSON aprovados na etapa 06.

Garanta que os arquivos sejam disponibilizados corretamente durante a execução pelo editor e na versão exportada do jogo.

Não regenere o catálogo em runtime.

## 2. Menu principal

Implemente um menu funcional com:

- Iniciar partida local.
- Sair do jogo.

Utilize os dois decks iniciais predefinidos.

Não implemente editor de decks ou seleção avançada de cartas.

## 3. Tela de partida

Implemente os seguintes componentes:

- Tabuleiro com duas linhas e cinco colunas por jogador.
- Mão do jogador ativo.
- HUD de ambos os jogadores.
- Painel de detalhes da carta selecionada.
- Painel de ações.
- Registro de acontecimentos da partida.
- Prévia de fusão.
- Interface de escolhas pendentes.
- Transição de turno.
- Tela de encerramento da partida.

Respeite as decisões de interface DEC-UI-001 a DEC-UI-007 registradas em `docs/OPEN_DECISIONS.md` e detalhadas em `docs/UI_DESIGN.md` e `docs/UI_INTERACTIONS.md`.

## 4. CardView

Crie um componente reutilizável para representar cartas.

Exiba, conforme o contexto:

- Nome.
- Nível.
- Arquétipos.
- Elementos.
- Facção.
- Poder base.
- Poder atual.
- Habilidade e descrição.
- Estados temporários.
- Disponibilidade de movimento.
- Disponibilidade de ataque.
- Disponibilidade de habilidades de utilização única.

Utilize elementos visuais provisórios.

Não gere arte individual para as 432 definições.

## 5. Seleção e ações

Permita selecionar cartas da mão e unidades do tabuleiro.

Implemente os fluxos de:

- Invocação.
- Fusão.
- Movimentação.
- Ataque contra unidade.
- Ataque direto.
- Encerramento de turno.

Consulte o Game Core para identificar ações, posições e alvos válidos.

Diferencie visualmente unidades selecionadas, materiais de fusão, destinos válidos e alvos de habilidades.

Comandos rejeitados devem produzir feedback compreensível sem alterar indevidamente a interface.

## 6. Fusion Preview

Permita selecionar dois materiais de fusão das origens autorizadas.

Consulte o FusionResolver e o catálogo para apresentar:

- Compatibilidade.
- Definição resultante.
- Nível.
- Arquétipos.
- Elementos.
- Facção.
- Poder.
- Habilidade.
- Destinos permitidos.

Respeite as decisões DEC-FUS-001 até DEC-FUS-005.

Quando a fusão envolver duas unidades do tabuleiro, permita selecionar uma das posições originais.

A prévia não deve modificar o estado da partida.

## 7. Pending Choice

Implemente a apresentação visual das escolhas pendentes produzidas pelo Ability System.

Exiba:

- Habilidade responsável.
- Jogador responsável pela escolha.
- Alvos válidos.
- Quantidade de seleções exigidas.
- Seleções realizadas.

Envie as escolhas ao Game Core.

Bloqueie ações incompatíveis enquanto existir uma escolha pendente.

Não permita ignorar habilidades obrigatórias.

Respeite as decisões DEC-ABL-001 até DEC-ABL-009.

Garanta que escolhas pertencentes ao jogador não ativo sejam apresentadas ao jogador correto.

## 8. Hot Seat

Implemente a alternância de controle entre os jogadores.

Preserve a privacidade das cartas da mão adversária.

A transição deve considerar tanto mudanças de turno quanto escolhas pendentes que exijam participação do outro jogador.

A orientação visual do tabuleiro deve respeitar as decisões aprovadas.

A transformação de coordenadas visuais não deve alterar as coordenadas do domínio.

## 9. Feedback visual

Apresente feedback para:

- Invocação.
- Fusão.
- Movimento.
- Ataque.
- Dano recebido.
- Dano excedente.
- Cura.
- Atordoamento.
- Regenerar.
- Destruição.
- Descarte.
- Alteração de pontos de vida.
- Encerramento de turno.

Utilize os eventos do Game Core como fonte dos acontecimentos.

Não permita que efeitos visuais executem ou determinem regras de negócio.

## 10. Encerramento da partida

Apresente o resultado retornado pelo Game Core:

- Vitória.
- Derrota.
- Empate.

Disponibilize opções para iniciar uma nova partida ou retornar ao menu principal.

Garanta que uma nova partida não reutilize estados, escolhas ou inscrições de eventos da partida anterior.

## 11. Fora do escopo

- Multiplayer online.
- Inteligência artificial adversária.
- Editor de decks.
- Arte definitiva.
- Loja de cartas.
- Sistema de progressão.
- Persistência de partidas.
- Alterações de balanceamento.
- Novas mecânicas de gameplay.

## 12. Critérios específicos de aceitação

### Interface

- O jogo inicia corretamente pelo Godot.
- O menu permite iniciar uma partida.
- As 20 posições do tabuleiro são representadas corretamente.
- O catálogo real e os decks iniciais são carregados.
- As cartas exibem seus atributos e estados.
- A mão adversária permanece oculta.
- A interface permanece utilizável nas resoluções aprovadas.

### Gameplay

- É possível invocar unidades.
- É possível executar as três origens de fusão.
- É possível consultar o resultado previsto de uma fusão.
- É possível movimentar unidades.
- É possível atacar unidades adversárias.
- É possível realizar ataques diretos.
- É possível resolver habilidades com seleção de alvos.
- É possível alternar turnos.
- É possível concluir uma partida.

### Integridade

- O Game Core permanece independente do Godot.
- A interface não duplica regras de negócio.
- Consultas e prévias não alteram o estado.
- Ações inválidas não produzem alterações indevidas.
- O tabuleiro visual permanece sincronizado com o GameState.
- Eventos não são processados mais de uma vez.
- Escolhas pendentes não bloqueiam permanentemente a partida.
- Reiniciar a partida limpa o estado anterior.
- Os testes do Game Core continuam aprovados.

## 13. Incrementos internos

Organize a implementação em:

- 07A: integração do Godot, catálogo e inicialização.
- 07B: componentes visuais, tabuleiro, mão e HUD.
- 07C: invocação, movimentação e combate.
- 07D: fusão e prévia de resultados.
- 07E: habilidades, escolhas pendentes e Hot Seat.
- 07F: feedback visual, encerramento e validação.

Ajuste a ordem conforme as dependências reais, justificando alterações.

## 14. Decisões pendentes

Consulte `docs/OPEN_DECISIONS.md`. Itens marcados **[PROPOSTA]** em `docs/UI_DESIGN.md` (tokens de design) precisam de aprovação antes da implementação. Não invente comportamentos para resolver limitações da interface.

Não invente comportamentos de gameplay para resolver limitações da interface.

A conclusão da etapa exige os testes automatizados aplicáveis e uma validação visual real no Godot.

Não declare a validação visual concluída apenas porque o projeto compilou.

Siga docs/DEFINITION_OF_DONE.md.

Não avance para a etapa 08.