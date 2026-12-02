# validate-ability-interactions

Procedimento reutilizável para validar interações entre habilidades, combate, fusão e turnos. Complementa run-tests sem duplicar seu workflow universal.

## 1. Prioridade e ordem de gatilhos

- Verificar que, após resolução simultânea, a ordem é: OnDestroyed → OnKill → AfterCombat (DEC-ABL-006).
- Verificar que, dentro da mesma categoria, o atacante resolve antes do defensor (DEC-ABL-007).
- Verificar que gatilhos com condições não satisfeitas são ignorados sem afetar os demais.
- Verificar que a ordem é preservada quando um gatilho intermediário exige uma PendingChoice.

## 2. Destruição simultânea

- Testar cenário em que atacante e defensor são destruídos na mesma resolução.
- Confirmar que OnKill do atacante ativa mesmo que o atacante seja destruído (DEC-ABL-004).
- Confirmar que OnDestroyed de ambos ativa na ordem correta (DEC-ABL-007).
- Confirmar que o resultado definitivo da partida é avaliado após concluir a resolução aplicável (DEC-ABL-006).

## 3. Prevenção de destruição

- Testar Regenerar, Última Resistência, Ciclo da Vida e Pacto Profano: unidade permanece em campo com Poder restaurado.
- Confirmar que Overflow previamente calculado não é cancelado por Regenerar.
- Confirmar que OnKill não ativa quando destruição é prevenida (DEC-ABL-004).
- Confirmar que OnDestroyed não ativa quando destruição é prevenida.
- Confirmar que prevenção funciona uma única vez por instância.

## 4. Dano excedente (Overflow)

- Testar que Overflow de combate aplica ao jogador controlador da unidade atingida.
- Testar que dano de habilidade fora de combate não gera Overflow.
- Testar Fúria Dracônica: ModifyCombatDamage interage corretamente com Overflow bilateral.
- Testar Drenagem Vital: dano efetivo = min(nominal, Poder positivo antes do dano); não produz Overflow (DEC-ABL-008).

## 5. Habilidades executadas após destruição da origem

- Testar OnKill quando origem é destruída simultaneamente ao alvo (DEC-ABL-004).
- Testar Maldição Eterna (OnDestroyed): ativa após destruição da própria unidade.
- Confirmar que o contexto de origem, controlador e alvo é preservado.

## 6. Efeitos encadeados

- Testar que a destruição causada por uma habilidade enfileira novos gatilhos sem perder os anteriores.
- Confirmar que a fila é resolvida de maneira determinística.
- Confirmar que nenhum gatilho é processado mais de uma vez.
- Confirmar que PendingChoice durante a fila preserva o contexto de resolução.

## 7. Seleções pendentes

- Testar que apenas o jogador autorizado pode responder à PendingChoice.
- Testar que alvos inválidos são rejeitados sem consumir a escolha.
- Testar que seleções duplicadas são rejeitadas.
- Testar que comandos de gameplay incompatíveis são bloqueados enquanto houver PendingChoice.
- Testar que a resolução continua corretamente após a escolha.
- Testar ausência de alvos: escolha não é criada; efeito dependente não executa; partida não bloqueia (DEC-ABL-002).
- Testar habilidade obrigatória com alvo válido: não pode ser ignorada (DEC-ABL-003).

## 8. Duração e renovação de estados

- Testar que Atordoar expira no turno correto do controlador do alvo.
- Testar que aplicar Atordoar em unidade já atordoada renova duração sem acumular (DEC-ABL-009).
- Testar que remoção de Atordoar (Purificação Arcana) não restaura ações consumidas (DEC-ABL-009).
- Testar que remoção de Atordoar não elimina restrições de invocação ou fusão (DEC-ABL-009).

## 9. Randomização determinística

- Garantir que todas as habilidades aleatórias (Descartar, Terror Marcial, Ruptura Mental, Chamas Abissais, Pacto Profano) utilizam IRng injetável.
- Verificar que o mesmo seed produz a mesma sequência em todos os testes.
- Não depender de ordem de hash, relógio ou RNG global.

## 10. Encerramento de partidas

- Testar que a derrota por HP ≤ 0 causada por habilidade é detectada após a resolução aplicável.
- Testar empate quando ambos os jogadores atingem HP ≤ 0 na mesma resolução.
- Testar que nenhum gatilho posterior resolve após encerramento definitivo.
- Confirmar que a partida encerrada rejeita todos os comandos subsequentes.

## 11. Atomicidade de comandos rejeitados

- Verificar que seleção inválida de alvo não muta estado, não consome PendingChoice, não emite eventos de sucesso.
- Verificar que comando de gameplay rejeitado por PendingChoice ativa não muta estado.
- Verificar que falha parcial em efeito composto não produz estado inconsistente.

## 12. Interações com fusão

- Testar OnEnter após fusão válida.
- Confirmar que materiais consumidos não ativam BeforeDestroy, OnDestroyed nem OnKill (DEC-ABL-005).
- Confirmar que a nova instância inicia Regenerar/equivalente disponível (DEC-FUS-005).
- Confirmar que autocura de Guardião Sagrado não é afetada pela restrição de Curar convencional (DEC-ABL-001).
