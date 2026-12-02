# run-playtest — Procedimento de Playtest

Complementa implement-feature e run-tests para a etapa 08. Não substitui a suíte unitária.

## 1 — Pré-condições

- Build e suíte completa aprovados (run-tests): `dotnet build` e `dotnet test` exit 0.
- Baseline registrado: número de testes, warnings, versão do catálogo (`catalogVersion` em cards.json).
- Cenário descrito antes de executar: seed RNG, decks, jogadores, objetivo da sessão.

## 2 — Partida manual (Hot Seat)

1. Iniciar Godot com o projeto `src/CardGame.Godot/project.godot`.
2. Executar o cenário definido: registrar turno a turno ações e resultados relevantes.
3. Capturar evidências: screenshot ou transcrição do Battle Log ao final.
4. Registrar: seed usado, turno de término, resultado (vitória P1 / P2 / empate), observações.

## 3 — Coleta de evidências

Para cada sessão, preencher uma entrada em PLAYTEST_PLAN.md (seção Registro de Sessões):

```
Sessão: <ID>  Data: <AAAA-MM-DD>  Seed: <valor>
Cenário: <descrição>
Resultado: <P1 venceu / P2 venceu / empate / erro>
Turno de término: <N>
Observações: <comportamentos relevantes, anomalias, estratégias identificadas>
Evidências: <screenshot / log / transcrição>
```

## 4 — Reprodução de falhas

1. Identificar seed e sequência de ações que reproduzem o bug.
2. Escrever teste unitário no Core que isola o comportamento (preferido) **ou** roteiro passo a passo reproduzível no Godot.
3. Registrar em KNOWN_ISSUES.md com: ID, descrição, passos de reprodução, evidência, classificação (bug / decisão de design pendente).
4. Não corrigir o bug até autorização. Não marcar como resolvido sem evidência.

## 5 — Encerramento da sessão

- Atualizar PLAYTEST_PLAN.md com resultados reais.
- Atualizar KNOWN_ISSUES.md com novos achados.
- Se métricas indicarem desequilíbrio, acionar analyze-balance antes de qualquer proposta.
- Não alterar BALANCE_BASELINE.md, GAME_RULES nem CARD_CATALOG sem aprovação do Game Designer.
