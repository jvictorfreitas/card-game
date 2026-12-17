# Habilidades
Guerreiro: Provocar contínuo, restringe alvos aos provocadores legalmente alcançáveis, inclusive impede ataque direto; não ignora proteção. Mago: Ao entrar, atordoar 1/1/2 inimigos (Base/Avançado/Especializado), até fim do próximo turno do controlador do alvo; impede mover, atacar, retaliar, não impede fusão nem efeitos contínuos. Dragão: Alcance contínuo, atacar unidades da retaguarda, sem ampliar alcance lateral nem ignorar proteção; não permite ataque direto da retaguarda; ataca a partir da própria retaguarda (DEC-ABL-010) e, na retaguarda, retalia se alcançar o atacante (DEC-ABL-014). Zumbi: Regenerar uma vez por instância, antes de destruir, restaura poder atual a 1/2/3; excesso ao jogador permanece. Fada: Ao entrar, curar 1/2/3 dano de aliado, sem curar PV nem remover debuffs; só aliado com dano é alvo (DEC-ABL-016). Demônio: Ao entrar, descartar 1/2/3 cartas inimigas aleatórias, removidas permanentemente (DEC-ABL-015).
Alvos manuais pelo controlador, salvo área e descarte aleatório. Sem alvos, entrada continua. Híbridos têm somente habilidade exclusiva:
- Guerreiro+Mago — Guardião Arcano: após sobreviver defendendo, atordoa atacante sobrevivente.
- Guerreiro+Dragão — Fúria Dracônica: +2 dano em ataque iniciado contra unidade.
- Guerreiro+Zumbi — Última Resistência: primeira destruição evitada, permanece com 4 Poder.
- Guerreiro+Fada — Guardião Sagrado: após sobreviver defendendo, cura 2 de si.
- Guerreiro+Demônio — Terror Marcial: ao destruir inimigo em combate, descarte aleatório 1.
- Mago+Dragão — Sopro Arcano: ao entrar, atordoa todos inimigos da coluna.
- Mago+Zumbi — Maldição Eterna: ao ser destruído, atordoa inimigo escolhido.
- Mago+Fada — Purificação Arcana: ao entrar, remove atordoamento e cura 2 dos aliados ortogonalmente adjacentes.
- Mago+Demônio — Ruptura Mental: ao entrar, atordoa inimigo escolhido e descarta 1 aleatória.
- Dragão+Zumbi — Sopro da Morte: ao entrar, dano 2 a todos inimigos da coluna.
- Dragão+Fada — Sopro Vital: ao destruir inimigo em combate, cura 3 de aliado escolhido.
- Dragão+Demônio — Chamas Abissais: ao entrar, dano 2 a inimigo escolhido e descarte aleatório 1.
- Zumbi+Fada — Ciclo da Vida: primeira destruição evitada, permanece com 2 Poder e cura 2 dos aliados ortogonalmente adjacentes.
- Zumbi+Demônio — Pacto Profano: primeira destruição evitada, permanece com 2 Poder e descarte aleatório 1.
- Fada+Demônio — Drenagem Vital: ao entrar, dano até 2 a inimigo e cura aliado pelo dano efetivo.

Habilidades de prevenção de destruição de utilização única (Regenerar, Última Resistência, Ciclo da Vida, Pacto Profano): cada nova instância inicia com a habilidade disponível, independentemente do estado de utilização dos materiais de fusão (DEC-FUS-005). Estados de utilização não são transferidos entre instâncias.
Curar da Fada não pode selecionar a própria unidade de origem; apenas outras unidades aliadas. Em toda cura com alvo escolhido (Curar, Sopro Vital, Drenagem Vital), só aliado com dano acumulado é alvo válido (DEC-ABL-016). Guardião Sagrado é exceção: realiza autocura conforme sua descrição específica (DEC-ABL-001). Quando uma habilidade exige N alvos e há menos válidos, utiliza a quantidade disponível; zero alvos: efeito dependente não executado, partida não bloqueada (DEC-ABL-002). Habilidades obrigatórias com alvos válidos não podem ser ignoradas pelo controlador; escolhas pendentes bloqueiam comandos de gameplay incompatíveis (DEC-ABL-003). OnKill ativa quando a unidade causa a destruição efetiva de outra em combate, mesmo que seja destruída simultaneamente; destruições prevenidas não ativam OnKill (DEC-ABL-004). Dano de habilidade que reduz Poder a ≤ 0 destrói a unidade: BeforeDestroy pode prevenir; OnDestroyed ativa para a unidade destruída e OnKill para a unidade de origem da habilidade; em habilidades com escolha, a destruição é resolvida na continuação da escolha (DEC-ABL-012). Drenagem Vital: dano efetivo = min(dano nominal, Poder positivo do alvo imediatamente antes do dano); Regenerar não altera esse cálculo; cura aliado selecionado = min(dano efetivo, dano acumulado do aliado); não produz Overflow (DEC-ABL-008).
