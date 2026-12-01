# Validação
- Descobrir solução/projetos reais e comandos suportados. Baseline antes de editar: dotnet build e dotnet test (com caminho explícito se necessário). Registrar exit codes, testes aprovados/reprovados/ignorados e warnings relevantes.
- Durante implementação: executar testes focados. Ao final: build e suíte completa, incluindo regressões. Não substituir suíte completa por filtro.
- Verificar rejeições com snapshots/asserções de estado, zonas, ações e eventos; verificar RNG determinístico quando relevante. Testar limites e casos simétricos.
- Revisar git diff e git status; incluir arquivos novos na revisão. Não executar comandos destrutivos.
- Na etapa UI/playtest, executar smoke test Godot quando disponível; se manual, fornecer roteiro e registrar como pendente até confirmação real. Não simular evidência.
