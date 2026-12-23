extends Node
## Headless end-to-end regression for the 2026-12-16 playtest notes:
##   KI-006 — Power re-rendered after combat (F6); direct attack on the empty enemy front cell;
##            attack targets of stunned / already-attacked units shown as informative only.
##   KI-011 — enemy unit details shown on click, without actions.
##   KI-005 — hand+hand fusion: preview BEFORE the destination (DEC-UI-009), PT-BR invalid reasons.
##   HUD    — "Deck: N cartas" for both players.
##   DEC-ABL-010 — Dragon (Alcance) attacks from its own back row; enemy protection respected.
##
## Run (exit code 0 = pass, 1 = fail):
##   godot --headless --path src/CardGame.Godot res://e2e/playtest_fixes.tscn
##
## Cell layout with P1 at the bottom: P2[0,c]=Cell_c, P2[1,c]=Cell_5+c, P1[1,c]=Cell_10+c, P1[0,c]=Cell_15+c.

const P1 := 0
const P2 := 1

var helper: Node
var gs: Control
var failures: Array[String] = []

# ── Assertions ────────────────────────────────────────────────────────────────

func check(condition: bool, label: String) -> void:
	print(("  [OK]   " if condition else "  [FAIL] ") + label)
	if not condition:
		failures.append(label)

# ── Input helpers ─────────────────────────────────────────────────────────────

func click_at(p: Vector2) -> void:
	for pressed in [true, false]:
		var ev := InputEventMouseButton.new()
		ev.button_index = MOUSE_BUTTON_LEFT
		ev.pressed = pressed
		ev.position = p
		ev.global_position = p
		get_viewport().push_input(ev, true)
	for i in 3:
		await get_tree().process_frame

func cell(i: int) -> Control:
	return gs.get_node("MainVBox/BoardHBox/BoardContainer/Cell_%d" % i)

func click_cell(i: int) -> void:
	await click_at(cell(i).get_global_rect().get_center())

func click_hand(i: int) -> void:
	await click_at(gs.get_node("MainVBox/HandAreaSlot").get_child(i).get_global_rect().get_center())

func button(text: String) -> Button:
	for b in gs.find_children("*", "Button", true, false):
		if b.text == text and b.is_visible_in_tree():
			return b
	return null

func click_button(text: String) -> bool:
	var b := button(text)
	if b == null or b.disabled:
		return false
	await click_at(b.get_global_rect().get_center())
	return true

## The overlays (e.g. FusionPreview) are added after MainVBox, so their buttons come last.
## Use this when an overlay covers a same-text button of the ActionPanel ("Cancelar").
func click_overlay_button(text: String) -> bool:
	var found: Button = null
	for b in gs.find_children("*", "Button", true, false):
		if b.text == text and b.is_visible_in_tree():
			found = b
	if found == null or found.disabled:
		return false
	await click_at(found.get_global_rect().get_center())
	return true

func button_enabled(text: String) -> bool:
	var b := button(text)
	return b != null and not b.disabled

func visible_label(text: String) -> bool:
	for l in gs.find_children("*", "Label", true, false):
		if l.text == text and l.is_visible_in_tree():
			return true
	return false

func match_log() -> String:
	return helper.ReadLog(helper.MatchLogPath())

func feedback() -> String:
	return gs.find_children("FeedbackLabel", "", true, false)[0].text

func power_label(i: int) -> String:
	var labels := cell(i).find_children("PowerLabel", "", true, false)
	return labels[0].text if labels.size() > 0 else ""

func highlights(name: String) -> int:
	return helper.CountHighlights(gs, name)

func hud_deck(slot: String) -> String:
	return gs.get_node("MainVBox/%s" % slot).find_children("DeckLabel", "", true, false)[0].text

# ── Scene lifecycle ───────────────────────────────────────────────────────────

func start_scene(setup: String) -> void:
	if gs != null:
		gs.queue_free()
		await get_tree().process_frame
	get_node("/root/GameManager").StartNewGame()
	print("E2E setup: ", helper.call(setup))
	gs = load("res://scenes/GameScene.tscn").instantiate()
	get_tree().root.add_child(gs)
	for i in 5:
		await get_tree().process_frame

# ── Scenarios ─────────────────────────────────────────────────────────────────

func scenario_combat_updates_power() -> void:
	print("E2E scenario: KI-006 F6 — Power re-rendered after combat")
	await start_scene("SetupCombatLanes")

	# Lane 1: Advanced attacker survives, Base defender dies
	await click_cell(11)
	check(highlights("EnemyTarget") == 1, "lane 1: one attack target")
	await click_cell(6)
	check(not helper.IsOccupied(P2, 1, 1), "lane 1: defender destroyed")
	check(helper.IsOccupied(P1, 1, 1), "lane 1: attacker survived")
	check(power_label(11) == str(helper.CurrentPower(P1, 1, 1)),
		"lane 1: attacker Power label (%s) matches Core (%d)" % [power_label(11), helper.CurrentPower(P1, 1, 1)])

	# Lane 2: Base attacker dies, Advanced defender survives damaged
	await click_cell(13)
	await click_cell(8)
	check(not helper.IsOccupied(P1, 1, 3), "lane 2: attacker destroyed by retaliation")
	check(helper.IsOccupied(P2, 1, 3), "lane 2: defender survived")
	check(power_label(8) == str(helper.CurrentPower(P2, 1, 3)),
		"lane 2: defender Power label (%s) matches Core (%d)" % [power_label(8), helper.CurrentPower(P2, 1, 3)])

	# Already attacked: targets stay visible for planning but are not clickable
	await click_cell(11)
	check(highlights("EnemyTarget") == 0, "attacked unit: no clickable attack target")

func scenario_direct_attack_and_stunned() -> void:
	print("E2E scenario: KI-006 — direct attack; stunned unit targets informative only")
	await start_scene("SetupDirectAndStunned")

	# Stunned unit: target shown as AttackPreview; clicking it must not attack
	await click_cell(14)
	check(highlights("AttackPreview") >= 1 and highlights("EnemyTarget") == 0,
		"stunned unit: targets shown as informative only")
	await click_cell(9)
	check(helper.AccumulatedDamage(P2, 1, 4) == 0 and helper.CanAttack(P1, 1, 4),
		"stunned unit: clicking the preview target does not attack")
	await click_button("Cancelar")

	# Direct attack from P1[1,0]: empty enemy column 0 → enemy front cell P2[1,0] = Cell_5
	var hp_before: int = helper.LifePoints(P2)
	await click_cell(10)
	check(cell(5).CurrentHighlight == 2, "direct attack: empty enemy front cell highlighted as target")
	await click_cell(5)
	check(helper.LifePoints(P2) < hp_before,
		"direct attack: enemy HP %d -> %d" % [hp_before, helper.LifePoints(P2)])
	check(not helper.CanAttack(P1, 1, 0), "direct attack consumed the unit's attack")
	check(visible_label("HP: %d/20" % helper.LifePoints(P2)), "opponent HUD shows the new HP")

func scenario_range_dragon_back_row() -> void:
	print("E2E scenario: DEC-ABL-010 — Dragon attacks from its own back row, protection respected")
	await start_scene("SetupRangeDragonBackRow")
	await click_cell(17)             # P1[0,2] Dragon
	check(highlights("EnemyTarget") == 1 and cell(7).CurrentHighlight == 2,
		"back-row Dragon: enemy front P2[1,2] is the only target")
	check(cell(2).CurrentHighlight == 0, "back-row Dragon: protected enemy back P2[0,2] is not a target")
	var dmg_before: int = helper.AccumulatedDamage(P2, 1, 2)
	await click_cell(7)
	check(not helper.CanAttack(P1, 0, 2) or not helper.IsOccupied(P1, 0, 2), "back-row Dragon: attack resolved")
	check(not helper.IsOccupied(P2, 1, 2) or helper.AccumulatedDamage(P2, 1, 2) > dmg_before,
		"back-row Dragon: enemy front unit took the damage")

func scenario_enemy_details() -> void:
	print("E2E scenario: KI-011 — enemy unit details")
	await start_scene("SetupDirectAndStunned")
	await click_cell(9)              # enemy P2[1,4]
	check(helper.DetailsName(gs) == helper.CardName(P2, 1, 4) and helper.DetailsName(gs) != "",
		"details panel shows the enemy unit")
	check(highlights("ValidDestination") == 0 and highlights("EnemyTarget") == 0,
		"enemy unit offers no actions")
	await click_cell(10)             # own unit afterwards still works
	check(highlights("EnemyTarget") == 1, "own unit selectable after viewing an enemy")

func scenario_hand_hand_fusion() -> void:
	print("E2E scenario: KI-005 / DEC-UI-009 — hand+hand fusion, preview before destination")
	await start_scene("SetupHandHandFusion")

	await click_hand(0)
	check(await click_button("Fundir"), "Fundir clicked with a hand card selected")
	check(feedback().begins_with("Fusão: escolha o 2º material"), "instruction: choose the 2nd material")
	await click_hand(1)
	check(button_enabled("Confirmar Fusão"), "preview shown right after the 2nd material (confirm enabled)")
	check(highlights("ValidDestination") == 0, "no destination asked before the preview")
	check(visible_label("Após confirmar, clique no destino na retaguarda."), "preview explains the next step")
	var pd: String = helper.PreviewDetails(gs)
	check(pd != "" and pd != "placeholder" and pd.contains(" | "), "#39: preview shows the result details (%s)" % pd)

	var mlog := match_log()
	check(mlog.contains("FUSÃO  prévia aberta m1=") and mlog.contains("@mão") and mlog.contains("válida=sim resultado="),
		"KI-016: log records the opened preview (materials, valid, result)")
	check(await click_button("Confirmar Fusão"), "preview confirmed")
	check(match_log().contains("FUSÃO  prévia confirmada"), "KI-016: log records the confirmation")
	check(highlights("ValidDestination") == 4, "free back-row cells offered as destinations")
	check(feedback() == "Fusão: clique no destino na retaguarda.", "instruction: pick the destination")
	await click_cell(18)             # P1[0,3]
	check(helper.IsOccupied(P1, 0, 3), "fusion result placed at the chosen destination P1[0,3]")
	check(not helper.IsOccupied(P1, 0, 1), "provisional preview destination P1[0,1] not used")
	check(helper.HandCount(P1) == 0, "both hand materials consumed")

	print("E2E scenario: KI-005 — back row full / incompatible materials (PT-BR reasons)")
	await start_scene("SetupHandHandFusionBackRowFull")
	await click_button("Fundir")
	await click_hand(0)
	await click_hand(1)
	check(not button_enabled("Confirmar Fusão") and visible_label("Não há posição livre na retaguarda."),
		"back row full: preview invalid with PT-BR reason")
	await click_button("Cancelar")

	await start_scene("SetupIncompatibleBaseFusion")  # hand: Guerreiro Fogo + Guerreiro Água
	await click_button("Fundir")
	await click_hand(0)
	await click_hand(1)
	check(not button_enabled("Confirmar Fusão") and visible_label("Base + Base exige o mesmo elemento."),
		"incompatible: preview invalid with PT-BR reason")
	check(helper.PreviewDetails(gs) == "", "#39: invalid preview shows no result details")
	check(await click_overlay_button("Cancelar"), "preview cancelled")
	check(not visible_label("Base + Base exige o mesmo elemento."), "preview closed after cancelling")
	mlog = match_log()
	check(mlog.contains("válida=não motivo=\""), "KI-016: log records the invalid preview with its reason")
	check(mlog.contains("FUSÃO  prévia cancelada") and not mlog.contains("FUSÃO  prévia confirmada"),
		"KI-016: log records the cancellation")

## Buttons of the result options in the fusion preview (DEC-FUS-006), in canonical order.
func result_option_buttons() -> Array:
	var found := []
	for b in gs.find_children("*", "Button", true, false):
		if b.tooltip_text.begins_with("Criar ") and b.is_visible_in_tree():
			found.append(b)
	return found

func scenario_mixed_base_fusion() -> void:
	print("E2E scenario: DEC-FUS-006 — Base+Base of different archetypes, player picks the Advanced result")
	await start_scene("SetupMixedBaseFusion")  # hand: Guerreiro Fogo + Mago Fogo
	await click_button("Fundir")
	await click_hand(0)
	await click_hand(1)
	var options := result_option_buttons()
	check(options.size() == 2, "preview offers two Advanced results")
	check(visible_label("Resultado — escolha um"), "result caption asks for a choice")
	check(visible_label("Clique na Avançada que deseja criar."), "hint explains the choice")
	check(not button_enabled("Confirmar Fusão"), "confirm disabled until a result is chosen")
	check(not visible_label("Escolha qual Avançada a fusão vai criar."), "missing choice is not shown as an error")
	if options.size() < 2:
		return
	check(helper.PreviewDetails(gs) == "placeholder", "#39: details ask to hover an option before the choice (%s)" % helper.PreviewDetails(gs))
	options[0].emit_signal("mouse_entered")
	var d: String = helper.PreviewDetails(gs)
	check(d.begins_with("Warrior Fire Advanced | Contínua:"), "#39: hovering the Guerreiro option shows its details (%s)" % d)
	options[0].emit_signal("mouse_exited")
	check(helper.PreviewDetails(gs) == "placeholder", "#39: leaving the option restores the placeholder")

	await click_at(options[1].get_global_rect().get_center())  # Warrior < Mage → index 1 = Mago
	check(button_enabled("Confirmar Fusão"), "confirm enabled after choosing")
	d = helper.PreviewDetails(gs)
	check(d.begins_with("Mage Fire Advanced | Ao entrar: atordoa 1 inimigo à sua escolha"), "#39: chosen option details shown (%s)" % d)
	check(match_log().contains("FUSÃO  resultado escolhido arquétipo=Mage"), "log records the chosen archetype")

	check(await click_button("Confirmar Fusão"), "preview confirmed")
	check(highlights("ValidDestination") == 5, "free back-row cells offered as destinations")
	await click_cell(18)             # P1[0,3]
	check(helper.DefinitionIdAt(P1, 0, 3) == "adv-Order-Mage-Fire", "chosen Advanced (Mago Fogo) placed at P1[0,3]")
	check(helper.HandCount(P1) == 0, "both hand materials consumed")
	check(match_log().contains(" resultado=Mage)"), "command log carries the choice (replayable)")

func scenario_board_board_fusion() -> void:
	print("E2E scenario: DEC-UI-010 — board+board fusion, player picks one of the two material positions")
	await start_scene("SetupBoardBoardFusion")

	var material_name: String = helper.CardName(P1, 0, 1)
	check(await click_button("Fundir"), "Fundir clicked")
	await click_cell(16)             # material 1: P1[0,1] (back row)
	await click_cell(13)             # material 2: P1[1,3] (front row)
	check(button_enabled("Confirmar Fusão"), "preview shown and valid")
	check(visible_label("Após confirmar, clique na posição de um dos materiais."), "preview explains the next step")
	check(await click_button("Confirmar Fusão"), "preview confirmed")

	check(highlights("ValidDestination") == 2 and cell(16).CurrentHighlight == 1 and cell(13).CurrentHighlight == 1,
		"only the two material positions are offered")
	check(feedback() == "Fusão: clique na posição de um dos materiais para o resultado.", "instruction: pick a material position")
	await click_cell(17)             # P1[0,2]: empty third position, not allowed (DEC-FUS-002)
	check(not helper.IsOccupied(P1, 0, 2) and highlights("ValidDestination") == 2,
		"third position ignored; still waiting for the destination")

	await click_cell(13)             # material 2's position, not material 1's
	check(helper.IsOccupied(P1, 1, 3) and not helper.IsOccupied(P1, 0, 1),
		"result placed at the chosen position P1[1,3]; P1[0,1] freed")
	check(helper.CardName(P1, 1, 3) != material_name and helper.CardName(P1, 1, 3) != "",
		"fusion result on the board: %s (materials: %s)" % [helper.CardName(P1, 1, 3), material_name])
	check(highlights("ValidDestination") == 0 and feedback() == "", "destination step finished")

func scenario_summon_action_used() -> void:
	print("E2E scenario: KI-017 — no summon destinations after the turn's summon/fuse action")
	await start_scene("SetupHandHandFusion")   # hand: two Order Warriors Base; P1[0,0] occupied

	await click_hand(0)
	check(highlights("ValidDestination") == 4, "action available: free back-row cells offered")
	await click_cell(16)             # summon at P1[0,1]
	check(helper.IsOccupied(P1, 0, 1) and helper.HandCount(P1) == 1, "first summon accepted")

	await click_hand(0)              # remaining Warrior
	check(highlights("ValidDestination") == 0, "action used: no summon destinations")
	check(feedback() == "A ação de invocar/fundir já foi usada neste turno.", "action used: reason shown")
	await click_cell(17)             # P1[0,2]
	check(not helper.IsOccupied(P1, 0, 2) and helper.HandCount(P1) == 1, "click on the back row summons nothing")
	check(not match_log().contains("Summon REJEITADO"), "no rejected summon sent to the Core")

	print("E2E scenario: KI-017 — rejected command reason in Portuguese")
	await start_scene("SetupMageBase")
	await click_hand(0)              # Mago Base
	await click_cell(17)             # summon → pending choice
	check(await click_button("Encerrar Turno"), "end turn clicked during the pending choice")
	check(feedback() == "Escolha o alvo da habilidade antes.", "rejected end turn: PT-BR reason (%s)" % feedback())

func scenario_surrender() -> void:
	print("E2E scenario: DEC-GAM-001 — surrender with confirmation")
	await start_scene("SetupMageBase")
	var lp1: int = helper.LifePoints(P1)
	var lp2: int = helper.LifePoints(P2)
	check(await click_button("Desistir"), "surrender button clicked")
	check(visible_label("Jogador 1, desistir da partida?\nVocê perderá a partida."), "confirmation shown")
	check(await click_overlay_button("Voltar"), "confirmation cancelled")
	check(helper.GameResult() == "Ongoing", "cancel: match goes on")
	check(not button_enabled("Voltar"), "cancel: confirmation closed")
	check(not match_log().contains("Surrender"), "cancel: nothing sent to the Core")

	check(await click_button("Desistir"), "surrender button clicked again")
	check(await click_overlay_button("Desistir"), "surrender confirmed")
	check(helper.GameResult() == "Player2Wins", "opponent wins (%s)" % helper.GameResult())
	check(visible_label("Jogador 2 Venceu!"), "normal end screen shown")
	check(helper.LifePoints(P1) == lp1 and helper.LifePoints(P2) == lp2, "life points unchanged")
	check(match_log().contains("Surrender(jogador=Player1)"), "surrender in the match log")
	check(match_log().contains("PlayerSurrenderedEvent"), "surrender event in the match log")

	print("E2E scenario: DEC-GAM-001 — surrender during a pending choice")
	await start_scene("SetupMageBase")
	await click_hand(0)              # Mago Base
	await click_cell(17)             # summon → pending choice
	check(helper.PendingAbility() != "", "precondition: choice pending")
	check(await click_button("Desistir"), "surrender clicked during the pending choice")
	check(await click_overlay_button("Desistir"), "surrender confirmed during the pending choice")
	check(helper.PendingAbility() == "", "pending choice discarded")
	check(helper.GameResult() == "Player2Wins", "opponent wins after pending choice (%s)" % helper.GameResult())
	check(visible_label("Jogador 2 Venceu!"), "end screen after pending choice")

func scenario_card_art() -> void:
	print("E2E scenario: issue #30 — card art mapping and rendering")
	await start_scene("SetupMageBase")
	check(helper.CatalogArtCoverage() == "cartas=432 artes=21 sem_arte=0", "every catalog card has art (%s)" % helper.CatalogArtCoverage())
	check(helper.ArtNameFor("leg-Order-Mage+Zombie-Water") == "legend_mage_zombie", "hybrid → legend_mage_zombie")
	check(helper.ArtNameFor("leg-Destruction-Dragon+Zombie-Water+Earth") == "legend_dragon_zombie", "two-element hybrid → legend_dragon_zombie")
	check(helper.ArtNameFor("leg-Order-Fairy-Air") == "card_fairy", "specialized legendary → card_fairy (%s)" % helper.ArtNameFor("leg-Order-Fairy-Air"))
	check(helper.HasCardBacks(), "both faction card backs load")
	check(helper.ArtAt(gs, 19) == "card_warrior", "board unit P1[0,4] shows card_warrior (%s)" % helper.ArtAt(gs, 19))
	check(power_label(19) == "2", "power badge shows the Core power (%s)" % power_label(19))

	# Issue #40: the details panel shows the whole illustration (no cropping)
	await click_cell(19)             # select the Warrior on P1[0,4]
	var layout: String = helper.DetailsArtLayout(gs)
	check(layout.begins_with("inteira=sim livre=sim arte=card_warrior"), "details panel: whole Base art, panel clear of board/HUD (%s)" % layout)
	# Issue #39: what the ability does, with the card's own values; names follow ABILITIES.md
	check(helper.DetailsEffect(gs).begins_with("Contínua: inimigos que alcançam esta unidade só podem atacar unidades com Provocar"),
		"details panel: Provocar effect (%s)" % helper.DetailsEffect(gs))
	check(helper.AbilityTextCoverage() == "habilidades=21 sem_texto=0 placeholders=0", "every ability has PT-BR name and effect (%s)" % helper.AbilityTextCoverage())
	var t: String = helper.AbilityTextFor("leg-Order-Mage-Fire")
	check(t.begins_with("Atordoar | Ao entrar: atordoa 2 inimigos à sua escolha"), "specialized Legendary Mage stuns 2 (%s)" % t)
	t = helper.AbilityTextFor("adv-Order-Mage-Fire")
	check(t.begins_with("Atordoar | Ao entrar: atordoa 1 inimigo à sua escolha"), "Advanced Mage stuns 1 (%s)" % t)
	t = helper.AbilityTextFor("base-Order-Demon-Water")
	check(t == "Descartar | Ao entrar: o oponente descarta 1 carta aleatória da mão.", "Base Demon discards 1 (%s)" % t)
	t = helper.AbilityTextFor("leg-Order-Dragon+Demon-Fire")
	check(t.begins_with("Chamas Abissais | Ao entrar: causa 2 de dano a um inimigo"), "Dragon+Demon is Chamas Abissais (%s)" % t)
	t = helper.AbilityTextFor("leg-Order-Mage+Dragon-Fire")
	check(t == "Sopro Arcano | Ao entrar: atordoa todos os inimigos da mesma coluna.", "Mage+Dragon is Sopro Arcano (%s)" % t)
	t = helper.AbilityTextFor("leg-Order-Fairy+Demon-Air")
	check(t.begins_with("Drenagem Vital | Ao entrar: causa até 2 de dano"), "Fairy+Demon is Drenagem Vital (%s)" % t)
	t = helper.AbilityTextFor("leg-Order-Mage+Demon-Water")
	check(t.begins_with("Ruptura Mental | "), "Mage+Demon is Ruptura Mental (%s)" % t)
	helper.PresentDetails(gs, "leg-Order-Mage+Zombie-Water")
	layout = helper.DetailsArtLayout(gs)
	check(layout.begins_with("inteira=sim livre=sim arte=legend_mage_zombie"), "details panel: whole hybrid Legendary art (%s)" % layout)
	helper.PresentDetails(gs, "adv-Order-Fairy-Air")
	layout = helper.DetailsArtLayout(gs)
	check(layout.begins_with("inteira=sim livre=sim arte=card_fairy"), "details panel: whole Advanced art (%s)" % layout)
	await click_button("Cancelar")

	await click_hand(0)              # Mago Base
	await click_cell(17)             # summon at P1[0,2]
	check(helper.ArtAt(gs, 17) == "card_mage", "summoned Mage shows card_mage (%s)" % helper.ArtAt(gs, 17))

func scenario_animation_queue() -> void:
	print("E2E scenario: issue #32 — animation queue: block, skip, events wait")
	await start_scene("SetupMageBase")
	helper.SetAnimationSpeed(1.0)
	check(not helper.AnimationPlaying(gs) and not helper.AnimationBlockerVisible(gs), "idle: nothing playing, no blocker")

	helper.EnqueueTestAnimation(gs, 30.0)
	await get_tree().process_frame
	check(helper.AnimationPlaying(gs) and helper.AnimationBlockerVisible(gs), "animation playing: blocker shown")
	await click_hand(0)              # lands on the blocker: skips, does not select
	check(not helper.AnimationPlaying(gs) and not helper.AnimationBlockerVisible(gs), "click skipped the animation")
	check(highlights("ValidDestination") == 0, "the click did not select the hand card")
	await click_hand(0)
	check(highlights("ValidDestination") > 0, "after the animation the hand card is selectable again")
	await click_button("Cancelar")

	helper.EnqueueTestAnimation(gs, 30.0)
	await get_tree().process_frame
	check(helper.SendEndPhase(), "end turn resolved by the Core during the animation")
	check(helper.TurnNumber() == 2, "Core is already on turn 2")
	check(button("Estou pronto") == null, "Hot Seat overlay waits for the animation")
	await click_at(Vector2(960, 540))
	check(button("Estou pronto") != null, "after skipping, the queued turn change shows the Hot Seat overlay")
	check(not helper.AnimationPlaying(gs), "queue drained")
	check(match_log().contains("ANIM") and match_log().contains("pulou E2E-teste"), "skip recorded in the match log")
	helper.SetAnimationSpeed(0.0)

## Waits (real time) until the animation queue is idle; false on timeout.
func wait_animations(max_seconds: float = 5.0) -> bool:
	var waited := 0.0
	while helper.AnimationPlaying(gs) and waited < max_seconds:
		await get_tree().create_timer(0.05).timeout
		waited += 0.05
	return not helper.AnimationPlaying(gs)

func scenario_action_animations() -> void:
	print("E2E scenario: issue #34 — action animations end in the Core's final state")
	await start_scene("SetupMageBase")
	helper.SetAnimationSpeed(1.0)

	# Summon (Warrior, no pending choice): flies from the hand to the cell
	await click_hand(1)
	await click_cell(17)             # P1[0,2]
	check(helper.AnimationPlaying(gs), "summon: animation playing")
	check(await wait_animations(), "summon: animation finished")
	check(helper.ArtAt(gs, 17) == "card_warrior", "summon: card in the destination cell")

	# Move: slides to the front row
	await click_cell(17)
	await click_cell(12)             # P1[1,2]
	check(helper.AnimationPlaying(gs), "move: animation playing")
	check(await wait_animations(), "move: animation finished")
	check(helper.IsOccupied(P1, 1, 2) and helper.ArtAt(gs, 12) == "card_warrior" and helper.ArtAt(gs, 17) == "",
		"move: card drawn only at the destination")
	check(helper.CardsNotAtRest(gs) == "", "summon/move: cards back at rest (%s)" % helper.CardsNotAtRest(gs))

	# Attack + retaliation + destroy (lane 1 defender dies; lane 2 attacker dies by retaliation)
	await start_scene("SetupCombatLanes")
	await click_cell(11)
	await click_cell(6)
	check(helper.AnimationPlaying(gs), "attack: animation playing")
	check(await wait_animations(), "attack + destroy: animations finished")
	check(not helper.IsOccupied(P2, 1, 1) and helper.ArtAt(gs, 6) == "", "attack: destroyed defender removed after its animation")
	check(power_label(11) == str(helper.CurrentPower(P1, 1, 1)), "attack: attacker Power label matches Core (%s)" % power_label(11))
	await click_cell(13)
	await click_cell(8)
	await click_at(Vector2(960, 540))   # skip the attack: the destroy animation still plays after it
	check(await wait_animations(), "skipped attack: queue drained")
	check(not helper.IsOccupied(P1, 1, 3) and helper.ArtAt(gs, 13) == "", "retaliation: attacker removed")
	check(power_label(8) == str(helper.CurrentPower(P2, 1, 3)), "retaliation: defender Power label matches Core (%s)" % power_label(8))
	check(helper.CardsNotAtRest(gs) == "", "attack: cards back at rest (%s)" % helper.CardsNotAtRest(gs))
	var mlog := match_log()
	check(mlog.contains("ANIM   início CardAttackedEvent") and mlog.contains("ANIM   início CardDestroyedEvent")
		and mlog.contains("ANIM   pulou CardAttackedEvent"), "attack/destroy animations and the skip are in the match log")

	# Direct attack: damage to the player animates the HUD
	await start_scene("SetupDirectAndStunned")
	await click_cell(10)
	await click_cell(5)
	check(await wait_animations(), "direct attack: animations finished")
	check(match_log().contains("ANIM   início DamageDealtToPlayerEvent"), "direct attack: player hit animated")
	check(visible_label("HP: %d/20" % helper.LifePoints(P2)), "direct attack: HUD shows the new HP")

	# Draw: after "Estou pronto" the drawn cards fly from the deck and end revealed.
	# P2 starts its turn with a full hand (no draw); back on P1's turn, P1 (empty hand) draws 5.
	check(await click_button("Encerrar Turno"), "end turn (P1)")
	check(await click_button("Estou pronto"), "hot seat confirmed (P2, nothing drawn)")
	check(await wait_animations(), "turn banner finished")
	check(not match_log().contains("ANIM   início Compra"), "no draw animation without drawn cards")
	check(await click_button("Encerrar Turno"), "end turn (P2)")
	check(await wait_animations(), "end turn: animations finished")
	check(await click_button("Estou pronto"), "hot seat confirmed (P1 drew %d)" % helper.HandCount(P1))
	check(await wait_animations(), "turn banner + draw: animations finished")
	var draw_log := match_log()
	check(draw_log.contains("ANIM   início Compra") and draw_log.find("ANIM   início Turno") < draw_log.rfind("ANIM   início Compra"),
		"draw: animation played after the hot seat, behind the turn banner")
	check(helper.HiddenHandCards(gs) == 0, "draw: every hand card revealed")
	await get_tree().create_timer(1.2).timeout
	check(helper.FxLeftovers(gs) == 0, "no leftover effects or numbers (%d)" % helper.FxLeftovers(gs))
	helper.SetAnimationSpeed(0.0)

func scenario_ability_animations() -> void:
	print("E2E scenario: issue #36 — ability and state animations end in the Core's final state")

	# Stun: the Mago Base stuns the chosen enemy; the ring stays on the stunned card
	await start_scene("SetupMageBase")
	helper.SetAnimationSpeed(1.0)
	await click_hand(0)              # Mago Base
	await click_cell(17)             # P1[0,2]
	check(await wait_animations(), "stun: summon finished")
	await click_cell(7)              # enemy P2[1,2]
	check(await click_button("Confirmar Seleção"), "stun: target confirmed")
	check(helper.AnimationPlaying(gs), "stun: animation playing")
	check(await wait_animations(), "stun: animations finished")
	check(helper.IsStunned(P2, 1, 2), "stun: enemy stunned in the Core")
	check(helper.StunRingAt(gs, 7), "stun: ring shown on the stunned card")
	check(not helper.StunRingAt(gs, 17), "stun: no ring on the mage")
	var mlog := match_log()
	check(mlog.contains("ANIM   início AbilityTriggeredEvent") and mlog.contains("ANIM   início UnitStunnedEvent"),
		"stun: ability and stun animations in the match log")

	# Heal: the Fada Base heals the damaged ally
	await start_scene("SetupFairyHeal")
	helper.SetAnimationSpeed(1.0)
	await click_hand(0)              # Fada Base
	await click_cell(17)             # P1[0,2]
	check(await wait_animations(), "heal: summon finished")
	await click_cell(12)             # damaged ally P1[1,2]
	check(await click_button("Confirmar Seleção"), "heal: target confirmed")
	check(await wait_animations(), "heal: animations finished")
	check(helper.AccumulatedDamage(P1, 1, 2) == 0, "heal: ally healed in the Core")
	check(power_label(12) == str(helper.CurrentPower(P1, 1, 2)), "heal: Power label matches Core (%s)" % power_label(12))
	check(match_log().contains("ANIM   início UnitHealedEvent"), "heal: animation in the match log")

	# Fusion → Chamas Abissais: materials converge, then ability damage and a discard from the hidden hand
	await start_scene("SetupAbilityFusion")
	helper.SetAnimationSpeed(1.0)
	var p2_hand: int = helper.HandCount(P2)
	await click_hand(0)
	check(await click_button("Fundir"), "fusion: Fundir clicked")
	await click_hand(1)
	check(await click_button("Confirmar Fusão"), "fusion: preview confirmed")
	await click_cell(17)             # P1[0,2]
	check(helper.AnimationPlaying(gs), "fusion: animation playing")
	check(await wait_animations(), "fusion: animations finished")
	check(helper.IsOccupied(P1, 0, 2) and helper.ArtAt(gs, 17) != "", "fusion: result drawn at the destination")
	check(helper.PendingAbility() == "ability-dragon-demon", "fusion: Chamas Abissais asks for a target (%s)" % helper.PendingAbility())
	await click_cell(7)              # enemy P2[1,2]
	check(await click_button("Confirmar Seleção"), "ability damage: target confirmed")
	check(await wait_animations(), "ability damage + discard: animations finished")
	check(helper.AccumulatedDamage(P2, 1, 2) == 2, "ability damage: 2 damage in the Core")
	check(power_label(7) == str(helper.CurrentPower(P2, 1, 2)), "ability damage: Power label matches Core (%s)" % power_label(7))
	check(helper.HandCount(P2) == p2_hand - 1, "discard: one opponent card discarded")
	mlog = match_log()
	check(mlog.contains("ANIM   início CardFusedEvent") and mlog.contains("ANIM   início AbilityDamageDealtEvent")
		and mlog.contains("ANIM   início CardDiscardedByAbilityEvent"), "fusion, ability damage and discard animated")
	check(helper.CardsNotAtRest(gs) == "", "abilities: cards back at rest (%s)" % helper.CardsNotAtRest(gs))

	# Turn banner after "Estou pronto"
	check(await click_button("Encerrar Turno"), "end turn (P1)")
	check(await wait_animations(), "end turn: animations finished")
	check(await click_button("Estou pronto"), "hot seat confirmed (P2)")
	check(helper.AnimationPlaying(gs) and match_log().contains("ANIM   início Turno"), "turn banner playing")
	check(match_log().contains("faixa \"Turno 2 — Jogador 2\""), "turn banner names the turn and the player")
	check(await wait_animations(), "turn banner finished")

	# Game end: the end screen fades in
	check(await click_button("Desistir"), "surrender button clicked")
	check(await click_overlay_button("Desistir"), "surrender confirmed")
	check(helper.AnimationPlaying(gs) and helper.GameEndAlpha(gs) < 1.0, "end screen fading in (%.2f)" % helper.GameEndAlpha(gs))
	check(await wait_animations(), "end screen animation finished")
	check(helper.GameEndAlpha(gs) == 1.0, "end screen fully shown")
	check(visible_label("Jogador 1 Venceu!"), "end screen names the winner")
	await get_tree().create_timer(1.2).timeout
	check(helper.FxLeftovers(gs) == 0, "no leftover effects, ghosts or banners (%d)" % helper.FxLeftovers(gs))
	helper.SetAnimationSpeed(0.0)

func scenario_deck_count() -> void:
	print("E2E scenario: HUD deck count")
	await start_scene("SetupMageBase")
	check(hud_deck("ActiveHUDSlot") == "Deck: %d cartas" % helper.DeckCount(P1), "active HUD: " + hud_deck("ActiveHUDSlot"))
	check(hud_deck("OpponentHUDSlot") == "Deck: %d cartas" % helper.DeckCount(P2), "opponent HUD: " + hud_deck("OpponentHUDSlot"))

# ── Entry point ───────────────────────────────────────────────────────────────

func _ready() -> void:
	await get_tree().process_frame
	helper = load("res://e2e/E2EScenario.cs").new()
	add_child(helper)
	helper.SetAnimationSpeed(0.0)   # DEC-UI-012: tests never wait for animations

	await scenario_combat_updates_power()
	await scenario_direct_attack_and_stunned()
	await scenario_range_dragon_back_row()
	await scenario_enemy_details()
	await scenario_hand_hand_fusion()
	await scenario_mixed_base_fusion()
	await scenario_board_board_fusion()
	await scenario_summon_action_used()
	await scenario_deck_count()
	await scenario_surrender()
	await scenario_card_art()
	await scenario_animation_queue()
	await scenario_action_animations()
	await scenario_ability_animations()

	if failures.is_empty():
		print("E2E PASS playtest_fixes")
		get_tree().quit(0)
	else:
		print("E2E FAIL playtest_fixes (%d): %s" % [failures.size(), ", ".join(failures)])
		get_tree().quit(1)
