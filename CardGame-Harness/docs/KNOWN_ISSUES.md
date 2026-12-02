# Known Issues

Registro de bugs, anomalias e comportamentos pendentes de classificação.
Atualizar via run-playtest §5. Não corrigir sem autorização; não fechar sem evidência.

## Formato de registro

```
### KI-NNN — <Título>
- Classificação: bug | decisão de design pendente | hipótese de balanceamento
- Severidade: bloqueante | crítico | moderado | cosmético
- Status: aberto | investigando | aguardando aprovação | resolvido
- Versão afetada: <ex.: v0.1.0-alpha, commit abc1234>
- Detectado em: <sessão ID, run ID ou teste unitário>
- Descrição: <comportamento observado vs. comportamento esperado segundo a regra>
- Passos de reprodução: <seed, política/jogador, sequência de ações, resultado>
- Evidência: <caminho de screenshot / log / teste unitário>
- Referência de regra: <documento e seção>
- Resolução: <quando status = resolvido: PR/commit + decisão aprovada registrada em OPEN_DECISIONS.md>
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

---

## Decisões pendentes conhecidas

### KI-001 — Retaliação: alcance e proteção para defensor convencional na retaguarda
- Classificação: decisão de design pendente
- Severidade: moderado
- Status: aguardando aprovação (registrado em OPEN_DECISIONS.md §Pendentes)
- Versão afetada: todas as versões até resolução
- Detectado em: análise de regras pré-implementação
- Descrição: A regra atual não especifica explicitamente se defensor convencional na retaguarda pode ou não retaliar; Dragão na retaguarda com Alcance pode retaliar se o alvo for alcançável.
- Referência de regra: GAME_RULES.md, OPEN_DECISIONS.md §Pendentes
- Resolução: —

---

## Bugs confirmados

*(Nenhum registrado — a ser preenchido durante a etapa 08.)*

---

## Histórico resolvido

*(Nenhum registrado.)*
