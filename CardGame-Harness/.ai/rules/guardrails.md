# Guardrails obrigatórios — CardGame v1.1

## G01 — Autoridade e escopo
- Execute somente a etapa autorizada em TASKS.md. Não implemente etapas futuras, nem refatore módulos não relacionados. Pontos de integração mínimos são permitidos quando justificados.
- Regras aprovadas nos docs são a fonte de verdade. Não invente regras, valores, habilidades, receitas, ordem de gatilhos ou exceções. Se OPEN_DECISIONS afetar a tarefa, apresente opções e bloqueie somente o comportamento afetado até aprovação. Não transforme proposta em decisão aprovada.
- Divergências entre prompt, docs, código e testes devem ser reportadas com caminhos e comportamento observado. Não corrija silenciosamente. Após aprovação explícita, atualize a documentação correspondente.

## G02 — Controle de alterações
- Antes de editar: inspecione código, git status e baseline; apresente plano, arquivos, testes e decisões pendentes; aguarde autorização explícita. Aprovação do plano não autoriza alterações de escopo.
- Preserve alterações locais do usuário. Não use reset/clean/checkout destrutivo, não apague arquivos, não instale dependências, não altere SDK, não faça commit/push sem autorização específica. Não exponha segredos nem envie código a serviços externos adicionais.
- Não reescreva componentes funcionais sem necessidade comprovada. Prefira mudanças pequenas e reversíveis.

## G03 — Invariantes do jogo
- Core independente de Godot; UI apenas envia comandos e renderiza estado. Uma única fonte de verdade para regras, zonas e ações.
- CardDefinition imutável; CardInstance única por partida, em exatamente uma zona; duas cópias da mesma definição são instâncias distintas. Preserve propriedade e identidade nas transferências; fusão cria nova instância.
- Valide partida ativa, jogador, fase, recursos, alvos e destino antes de mutar. Comando rejeitado não altera estado, ações, RNG ou eventos de sucesso. Operações compostas devem ser atômicas segundo as regras; compra parcial seguida de derrota é exceção documentada no prompt da etapa 02, não rollback de comando inválido.
- Invocação e fusão compartilham uma ação. Não crie contadores paralelos. Ações individuais e restrições de entrada devem respeitar o turno do controlador.
- Fusão: mesma facção, materiais distintos, identidade canônica independente da ordem, lendárias não são materiais; preserve zona de fusão separada do cemitério e da remoção permanente.
- Combate: capture valores antes do dano simultâneo; não determine vitória entre os dois danos de uma mesma resolução. Dano persistente e excesso bilateral somente conforme GAME_RULES. Não invente prioridade de gatilhos.
- Aleatoriedade injetável e reproduzível; não dependa de relógio, ordem de hash ou RNG global para regras. IDs de definições estáveis; IDs de instâncias únicos e controláveis em testes.
- Seleção pendente não pode permitir comandos concorrentes de gameplay; detalhes de cancelamento e resolução dependem de aprovação quando não documentados.

## G04 — Evidência e encerramento
- Não declare compilação, testes, execução Godot ou conclusão sem evidência real. Informe comando, exit code e resultados; se não executado, diga por quê.
- Não remova, ignore ou enfraqueça testes para obter sucesso. Alterações de expectativa exigem regra aprovada e justificativa.
- Não marque TASKS.md se houver critérios não atendidos, falhas ou validação obrigatória ausente. Não marque etapas futuras. Use DEFINITION_OF_DONE.md.
