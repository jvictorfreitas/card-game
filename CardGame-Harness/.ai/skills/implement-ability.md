# implement-ability

Procedimento reutilizável para implementar uma habilidade aprovada. Complementa implement-feature sem duplicar seu workflow universal.

## 1. Identificar especificação

- Localizar a habilidade em docs/ABILITIES.md: gatilho, parâmetros por nível (Base/Avançado/Lendário), tipo (convencional/híbrida).
- Confirmar que a habilidade está no catálogo aprovado. Não implementar habilidade não documentada.
- Verificar decisões em docs/OPEN_DECISIONS.md que afetam a habilidade (ex.: DEC-ABL-001 para Curar, DEC-ABL-008 para Drenagem Vital).

## 2. Identificar gatilho, parâmetros e condições

- Determinar o gatilho: Continuous, OnEnter, OnAttack, BeforeDestroy, AfterCombat, OnKill, OnDestroyed.
- Registrar parâmetros numéricos para cada nível aplicável.
- Identificar condições de ativação (ex.: sobreviveu defendendo, destruiu inimigo).
- Verificar se a habilidade é obrigatória (DEC-ABL-003) ou opcional.

## 3. Identificar seleção de alvos

- Determinar conjunto de alvos válidos: aliados, inimigos, área, si mesmo, ortogonalmente adjacentes, coluna.
- Aplicar restrição de autocura para Curar convencional (DEC-ABL-001).
- Aplicar regra de alvos insuficientes: usar quantidade disponível; zero alvos → efeito dependente não executado (DEC-ABL-002).
- Verificar se requer PendingChoice (seleção manual) ou é automático (área, aleatório).

## 4. Reutilizar operações existentes

- Consultar operações disponíveis no AbilityResolver: Heal, Damage, Stun, RemoveStun, Discard, Regenerate, ModifyCombatDamage, Taunt, Range.
- Não criar nova operação quando uma existente atende ao caso.
- Centralizar regras compartilhadas (destruição, transferência de zona, disponibilidade de ação).

## 5. Integrar escolhas pendentes

- Quando a habilidade exigir seleção manual, criar PendingChoice com: jogador responsável, habilidade de origem, alvos válidos, quantidade efetiva (min(N, disponíveis)), contexto de continuação.
- Garantir que comandos incompatíveis sejam bloqueados enquanto houver escolha pendente (DEC-ABL-003).
- Garantir que seleção inválida não consuma a escolha nem mute o estado.

## 6. Identificar interações com outros sistemas

- Combate: Provocar (alvos e ataque direto), Alcance (retaliação e ataque), Regenerar (BeforeDestroy), Fúria Dracônica (ModifyCombatDamage), OnKill/OnDestroyed/AfterCombat (prioridade DEC-ABL-006/007).
- Fusão: OnEnter após fusão, DEC-ABL-005 (materiais não são destruídos).
- Turnos: Atordoar expira no turno do controlador do alvo; renovação sem acúmulo (DEC-ABL-009).

## 7. Implementar testes

- Teste de ativação (gatilho correto, condições satisfeitas).
- Teste de não-ativação (condições não satisfeitas, destruição prevenida).
- Teste de alvos válidos e inválidos.
- Teste de alvos insuficientes (incluindo zero alvos).
- Teste de parâmetros por nível (Base, Avançado, Lendário especializado quando aplicável).
- Teste de interação com combate, fusão ou turno quando relevante.
- Teste de regressão das habilidades já implementadas.

## 8. Validar consistência

- Confirmar que o comportamento implementado corresponde a docs/ABILITIES.md e docs/OPEN_DECISIONS.md.
- Confirmar que nenhuma regra de balanceamento foi alterada.
- Executar suite completa e verificar ausência de regressões.
- Revisar diff e eliminar alterações fora do escopo da habilidade.
