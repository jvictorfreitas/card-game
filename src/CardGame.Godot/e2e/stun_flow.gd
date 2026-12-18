extends Node
## Headless end-to-end regression for KI-004 / BUG-PT-004 (Atordoar não resolvido).
##
## Drives the REAL GameScene with mouse clicks injected at the centre of real controls and
## asserts on the Game Core state and on the rendered UI.
##
## Run (exit code 0 = pass, 1 = fail):
##   godot --headless --path src/CardGame.Godot res://e2e/stun_flow.tscn
## Each run writes a match log (UI/PlaytestLog.cs); set CARDGAME_MATCH_LOG=0 to skip it.
##
## Covers: P1 (targets sent to the Core), P2 (hand click does not leave the pending choice),
## P3 (selection capped at RequiredCount, click again to deselect), stun applied, choice closed,
## game continues, stunned unit offers no moves on its controller's turn, stun expiry.
## KI-014: 1-target choice swaps the selection on another target; full N-target choice asks to deselect first.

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
		# Local viewport coordinates: headless window size does not match the 1920x1080 viewport.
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

func confirm_enabled() -> bool:
	var b := button("Confirmar Seleção")
	return b != null and not b.disabled

func panel_visible() -> bool:
	return button("Confirmar Seleção") != null

func stun_overlay_visible(i: int) -> bool:
	var overlays := cell(i).find_children("StunnedOverlay", "", true, false)
	return overlays.size() > 0 and overlays[0].visible

func feedback() -> String:
	return gs.find_children("FeedbackLabel", "", true, false)[0].text

func highlights(name: String) -> int:
	return helper.CountHighlights(gs, name)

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

func scenario_mage_base() -> void:
	print("E2E scenario: Mago Base (P1 bottom: P1[0,c]=Cell_15+c, P1[1,c]=Cell_10+c, P2[1,c]=Cell_5+c)")
	await start_scene("SetupMageBase")

	await click_hand(0)          # Mago Base
	await click_cell(17)         # P1[0,2]
	check(helper.PendingAbility() == "ability-mage", "summon creates the Mage PendingChoice")
	check(panel_visible() and not confirm_enabled(), "PendingChoicePanel shown, confirm disabled")
	check(highlights("PendingTarget") == 1, "one valid target highlighted")

	# P2 — clicking a hand card during the choice must not leave the choice
	await click_hand(0)          # remaining Guerreiro in hand
	check(highlights("PendingTarget") == 1 and highlights("ValidDestination") == 0,
		"P2: hand click keeps pending-choice highlights (no summon destinations)")

	# P3 — select, deselect, select again
	await click_cell(7)          # enemy P2[1,2]
	check(confirm_enabled(), "target selected: confirm enabled (1/1)")
	await click_cell(7)
	check(not confirm_enabled() and highlights("PendingTarget") == 1, "P3: second click deselects (0/1)")
	await click_cell(7)
	check(confirm_enabled(), "target selected again (1/1)")

	# P1 — confirm sends the selected target to the Core
	check(await click_button("Confirmar Seleção"), "confirm clicked")
	check(helper.IsStunned(P2, 1, 2), "P1: enemy P2[1,2] stunned in the Core")
	check(helper.PendingAbility() == "", "PendingChoice concluded in the Core")
	check(not panel_visible(), "PendingChoicePanel hidden")
	check(stun_overlay_visible(7), "stun overlay rendered on the enemy")

	# Game continues: move the ally P1[0,4] -> P1[1,4]
	await click_cell(19)
	await click_cell(14)
	check(helper.IsOccupied(P1, 1, 4) and not helper.IsOccupied(P1, 0, 4), "normal actions resume (ally moved)")

	# End turn → P2 (bottom: P2[1,c]=Cell_10+c)
	check(await click_button("Encerrar Turno"), "end turn 1 accepted")
	check(await click_button("Estou pronto"), "hot seat confirmed (turn 2)")
	check(helper.CurrentPlayer() == P2 and helper.IsStunned(P2, 1, 2), "turn 2: target still stunned")
	await click_cell(12)         # stunned P2[1,2]
	check(highlights("ValidDestination") == 0, "stunned unit offers no move destinations")
	# KI-006 (F5, decided 2026-12-16): a stunned unit's targets stay visible for planning, but only
	# as the informative AttackPreview; clicking one never attacks. Mage at P1[0,2] (Cell_2) stays undamaged.
	check(highlights("EnemyTarget") == 0 and highlights("AttackPreview") >= 1,
		"stunned unit: attack targets shown as informative only")
	await click_cell(2)
	check(helper.AccumulatedDamage(P1, 0, 2) == 0 and helper.IsStunned(P2, 1, 2),
		"stunned unit cannot attack (no damage dealt)")
	await click_button("Cancelar")

	# Stun expires at the end of its controller's next turn
	check(await click_button("Encerrar Turno"), "end turn 2 accepted")
	check(await click_button("Estou pronto"), "hot seat confirmed (turn 3)")
	check(helper.TurnNumber() == 3 and not helper.IsStunned(P2, 1, 2), "stun expired at the start of turn 3")
	check(not stun_overlay_visible(7), "stun overlay removed")

func scenario_mage_legendary() -> void:
	print("E2E scenario: Mago Lendário especializado (2 alvos, 3 inimigos)")
	await start_scene("SetupMageLegendaryPending")

	check(helper.PendingAbility() == "ability-mage" and panel_visible(), "legendary choice presented on scene load")
	check(highlights("PendingTarget") == 3, "three valid targets highlighted")
	await click_cell(6)          # P2[1,1]
	check(not confirm_enabled(), "1/2: confirm disabled")
	await click_cell(7)          # P2[1,2]
	check(confirm_enabled(), "2/2: confirm enabled")
	await click_cell(8)          # P2[1,3] — beyond RequiredCount
	check(highlights("PendingTarget") == 1 and highlights("Selected") == 2, "P3: third target ignored (cap at 2)")
	# KI-014: with several targets the selection is not swapped; the player is told to deselect first
	check(feedback() == "Seleção completa: desmarque um alvo antes de escolher outro.",
		"KI-014: full N-target selection shows the deselect instruction")
	await click_cell(7)          # deselect P2[1,2]
	check(feedback() == "" and not confirm_enabled(), "KI-014: deselecting clears the instruction (1/2)")
	await click_cell(8)          # now P2[1,3] can be chosen
	check(confirm_enabled() and highlights("Selected") == 2 and highlights("PendingTarget") == 1,
		"KI-014: another target chosen after deselecting (2/2)")

	check(await click_button("Confirmar Seleção"), "confirm clicked")
	check(helper.IsStunned(P2, 1, 1) and helper.IsStunned(P2, 1, 3), "both selected enemies stunned")
	check(not helper.IsStunned(P2, 1, 2), "deselected enemy not stunned")
	check(helper.PendingAbility() == "" and not panel_visible(), "choice concluded, panel hidden")

func scenario_mage_base_swap() -> void:
	print("E2E scenario: KI-014 — Mago Base, 1 alvo, 2 inimigos: clicar em outro alvo troca a seleção")
	await start_scene("SetupMageBaseTwoEnemies")

	await click_hand(0)          # Mago Base
	await click_cell(17)         # P1[0,2]
	check(highlights("PendingTarget") == 2, "two valid targets highlighted")
	await click_cell(6)          # P2[1,1]
	check(confirm_enabled() and cell(6).CurrentHighlight == 4, "P2[1,1] selected (1/1)")
	await click_cell(7)          # P2[1,2] — another valid target
	check(cell(7).CurrentHighlight == 4 and cell(6).CurrentHighlight == 6,
		"KI-014: selection swapped to P2[1,2]; P2[1,1] is a target again")
	check(highlights("Selected") == 1 and confirm_enabled(), "KI-014: still exactly 1/1 selected")
	await click_cell(6)          # swap back
	check(cell(6).CurrentHighlight == 4 and cell(7).CurrentHighlight == 6, "KI-014: swapping back works")

	check(await click_button("Confirmar Seleção"), "confirm clicked")
	check(helper.IsStunned(P2, 1, 1) and not helper.IsStunned(P2, 1, 2), "only the final choice is stunned")
	check(helper.PendingAbility() == "" and not panel_visible(), "choice concluded, panel hidden")

# ── Entry point ───────────────────────────────────────────────────────────────

func _ready() -> void:
	await get_tree().process_frame
	helper = load("res://e2e/E2EScenario.cs").new()
	add_child(helper)
	helper.SetAnimationSpeed(0.0)   # DEC-UI-012: tests never wait for animations

	await scenario_mage_base()
	await scenario_mage_legendary()
	await scenario_mage_base_swap()

	if failures.is_empty():
		print("E2E PASS stun_flow")
		get_tree().quit(0)
	else:
		print("E2E FAIL stun_flow (%d): %s" % [failures.size(), ", ".join(failures)])
		get_tree().quit(1)
