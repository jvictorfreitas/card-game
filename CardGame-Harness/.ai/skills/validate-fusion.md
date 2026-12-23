# validate-fusion
Teste matriz de níveis, facção, elemento, origem, comutatividade e atomicidade.

## Cenários obrigatórios

### Compatibilidade
- Base+Base: mesmo arquétipo e elemento → aceitar sem escolha; elemento diferente → rejeitar.
- Base+Base com arquétipos diferentes e mesmo elemento (DEC-FUS-006): sem escolha de resultado → rejeitar sem alterar estado; escolha de um dos dois arquétipos → aceitar e gerar a Avançada escolhida; terceiro arquétipo → rejeitar; a prévia oferece as duas opções.
- Escolha de resultado em Avançado+Base ou Avançado+Avançado → rejeitar.
- Avançado+Base: qualquer arquétipo, elemento igual ou adjacente → aceitar; elemento oposto → rejeitar.
- Avançado+Avançado: qualquer arquétipo, elemento igual ou adjacente → aceitar; elemento oposto → rejeitar.
- Lendária como material → rejeitar.
- Facções diferentes → rejeitar.
- Instâncias distintas da mesma definição → aceitar.
- Mesma instância como ambos os materiais → rejeitar.

### Identidade
- Inverter ordem dos materiais → mesmo resultado.
- Avançado+Base → atributos da Avançada prevalecem.
- Avançado+Avançado → união de arquétipos e elementos sem duplicação.
- Lendária especializada (1 arquétipo) → Poder 6.
- Lendária híbrida (2 arquétipos) → Poder 7.
- Receitas equivalentes → mesma identidade canônica.

### Posicionamento (DEC-FUS-001, DEC-FUS-002)
- Materiais em campo sem restrição de distância → aceitar.
- Campo+campo: posição destino = posição original de um material → aceitar.
- Campo+campo: posição destino = terceira posição vazia → rejeitar.
- Mão+mão: resultado na retaguarda vazia → aceitar.
- Mão+campo: resultado na posição do material em campo → aceitar.

### Atordoamento (DEC-FUS-003)
- Material único atordoado → aceitar fusão.
- Dois materiais atordoados em campo → aceitar fusão.
- Resultado não herda atordoamento.

### Estado da nova instância (DEC-FUS-004, DEC-FUS-005)
- Resultado: AccumulatedDamage = 0, PowerBuffs = 0, PowerDebuffs = 0, IsStunned = false.
- Resultado: novo InstanceId (inédito).
- Resultado: Poder = BasePower da definição resultante.
- Regenerar e habilidades equivalentes de utilização única iniciam disponíveis, independentemente dos materiais.

### Atomicidade
- Fusão inválida: materiais permanecem nas zonas originais, ação de invocação/fusão não consumida.
- Consulta de validade: estado do jogo inalterado.
- Falha na resolução da definição: sem alterações parciais no estado.
- Falha de posicionamento: materiais não consumidos.

### Integração com Turn System
- Invocar no turno impede fundir.
- Fundir no turno impede invocar e nova fusão.
- Jogador inativo não pode fundir.
- Partida encerrada não aceita fusão.
