# Definition of Done universal
Uma etapa só está concluída quando:
- Escopo autorizado implementado e critérios específicos de ACCEPTANCE_CRITERIA e prompt atendidos.
- Invariantes e regras aprovadas preservadas; decisões relevantes resolvidas explicitamente.
- Build e suíte completa executados com sucesso; testes novos cobrem sucesso, rejeições, limites e regressões pertinentes.
- Nenhum teste enfraquecido; warnings novos investigados; diff revisado e sem alterações fora do escopo.
- Core permanece independente do Godot; nenhuma dependência não autorizada.
- Documentação coerente com decisões aprovadas; validações manuais obrigatórias comprovadas.
- Tarefas que envolvam integração entre Godot e Game Core: validate-gameplay-integration executada nos cenários afetados, com matriz V1–V10 que classifica cada evidência como automatizada, manual ou pendente; bugs de integração corrigidos têm teste de regressão; nada pendente é declarado concluído sem evidência real.
- Relatório informa arquivos, decisões, comandos, resultados, limitações e pendências.
- TASKS atualizado apenas para a etapa comprovadamente concluída. Sem avanço ou commit automático.
