# Decisões complementares

## Aprovadas

- DEC-FUS-001: Fusão campo+campo sem exigência de adjacência ou proximidade; qualquer posição do tabuleiro do jogador ativo é válida como material.
- DEC-FUS-002: Fusão campo+campo: posição destino limitada a uma das duas posições originais dos materiais; terceira posição não é permitida mesmo que esteja vazia.
- DEC-FUS-003: Atordoamento não impede fusão; materiais atordoados podem ser utilizados, inclusive dois simultaneamente.
- DEC-FUS-004: A nova instância resultante não herda dano acumulado, buffs, debuffs, atordoamento nem identificador de instância dos materiais; Poder base integral.
- DEC-FUS-005: Habilidades de prevenção de destruição de utilização única (Regenerar e equivalentes) iniciam disponíveis na nova instância; estados de utilização dos materiais não são transferidos.

## Pendentes (revisar antes de implementar)

- Retaliação: verificar alcance e proteção a partir do defensor; ignorar Provocar e disponibilidade de ação voluntária, mas respeitar atordoamento. Defensor convencional na retaguarda não retalia. Dragão na retaguarda pode retaliar se alvo alcançável.
- Alvos de entrada: qualquer unidade da relação indicada, sem restrição de alcance; cura pode selecionar a própria unidade. Até N alvos distintos disponíveis. Descarte até quantidade disponível. Efeitos independentes de uma habilidade continuam mesmo sem alvo para outro efeito.
- Dano efetivo de Drenagem Vital: mínimo entre dano nominal e poder positivo anterior do alvo; Regenerar não altera essa medida.
- Ordem de resolução proposta: validar comando e alvos, capturar poderes, aplicar modificadores, aplicar dano simultâneo e excesso, resolver prevenção de destruição, remover destruídos, enfileirar gatilhos posteriores (atacante antes de defensor; desempate por coordenada/ID), resolver fila e verificar fim de partida. Se ambos PV <=0 na mesma resolução, empate. Sem novos comandos enquanto houver seleção pendente. Definir explicitamente se gatilhos após dano letal ao jogador ainda resolvem; proposta: encerrar após resolução atômica de dano e prevenção, antes dos gatilhos posteriores.
- OnKill: só quando inimigo realmente destruído; proposta: gatilho de morte pode resolver mesmo se fonte saiu do campo, usando snapshot. Cura e atordoamento posteriores exigem alvo vivo.
- Decks exatos e nomes de cartas provisórios; validar em playtest. Hot Seat: tela de passagem esconde mão anterior. Interface clique-seleção, sem drag-and-drop obrigatório.

Estas decisões pendentes não foram explicitamente aprovadas; agente deve pedir confirmação antes de implementar comportamento afetado.
