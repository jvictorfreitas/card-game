extends Node
## Headless regression for KI-013 (game froze at the 61st Battle Log entry) and replay of the
## playtest of 2026-12-16 16:13 (seed + commands from its match log, versioned in the repo).
##
## Run (exit code 0 = pass, 1 = fail):
##   godot --headless --path src/CardGame.Godot res://e2e/playtest_replay.tscn
## Replay another match log (any match_*.log from user://logs/playtests):
##   CARDGAME_REPLAY_LOG=<absolute path> godot --headless --path src/CardGame.Godot res://e2e/playtest_replay.tscn
##
## Cell layout with P1 at the bottom: P2[0,c]=Cell_c, P2[1,c]=Cell_5+c, P1[1,c]=Cell_10+c, P1[0,c]=Cell_15+c.

const P1 := 0
const DEFAULT_LOG := "res://../../reports/playtests/logs/match_2026-12-16_16-13-32_313.log"

var helper: Node
var gs: Control
var failures: Array[String] = []

func check(condition: bool, label: String) -> void:
	print(("  [OK]   " if condition else "  [FAIL] ") + label)
	if not condition:
		failures.append(label)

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

func battle_log() -> Node:
	return gs.get_node("MainVBox/BattleLogSlot").get_child(0)

func start_scene(seed: int) -> void:
	if gs != null:
		gs.queue_free()
		await get_tree().process_frame
	get_node("/root/GameManager").StartNewGameWithSeed(seed)
	gs = load("res://scenes/GameScene.tscn").instantiate()
	get_tree().root.add_child(gs)
	for i in 5:
		await get_tree().process_frame

# ── Scenarios ─────────────────────────────────────────────────────────────────

func scenario_battle_log_limit() -> void:
	print("E2E scenario: KI-013 — Battle Log beyond 60 entries")
	await start_scene(1)
	var log_node := battle_log()
	for i in 70:
		log_node.AddEntry("entrada %d" % i, Color.WHITE)   # froze forever at the 61st entry before the fix
	await get_tree().process_frame
	check(log_node.EntryCount == 60, "Battle Log keeps the last 60 entries (%d)" % log_node.EntryCount)

func scenario_replay() -> void:
	var path := OS.get_environment("CARDGAME_REPLAY_LOG")
	if path == "":
		path = ProjectSettings.globalize_path(DEFAULT_LOG)
	var seed: int = helper.LogSeed(path)
	print("E2E scenario: replay ", path, " seed=", seed)
	check(seed != 0, "log found with seed")
	if seed == 0:
		return

	await start_scene(seed)
	var result: String = helper.ReplayMatchLog(path, 0)
	print("  replay: ", result)
	check(result.begins_with("OK"), "all logged commands replayed")
	for i in 5:
		await get_tree().process_frame

	if path != ProjectSettings.globalize_path(DEFAULT_LOG):
		return  # custom log: only the replay itself is checked

	# Final state of the 2026-12-16 16:13 match: turn 9, P1 active, Battle Log past 60 entries
	check(helper.TurnNumber() == 9 and helper.CurrentPlayer() == P1, "replay reached turn 9, Player 1")
	check(battle_log().EntryCount == 60, "Battle Log pruned during the match")
	check(await click_button("Estou pronto"), "hot seat confirmed")
	await click_cell(11)             # Demon at P1[1,1]: exposed back-row enemies at P2[0,1] and P2[0,2]
	check(helper.CountHighlights(gs, "EnemyTarget") == 2, "UI responds after the freeze point (2 attack targets)")
	await click_button("Cancelar")
	check(await click_button("Encerrar Turno"), "end turn accepted")
	check(helper.TurnNumber() == 10, "match continues to turn 10")

# ── Entry point ───────────────────────────────────────────────────────────────

func _ready() -> void:
	await get_tree().process_frame
	helper = load("res://e2e/E2EScenario.cs").new()
	add_child(helper)
	helper.SetAnimationSpeed(0.0)   # DEC-UI-012: tests never wait for animations

	await scenario_battle_log_limit()
	await scenario_replay()

	if failures.is_empty():
		print("E2E PASS playtest_replay")
		get_tree().quit(0)
	else:
		print("E2E FAIL playtest_replay (%d): %s" % [failures.size(), ", ".join(failures)])
		get_tree().quit(1)
