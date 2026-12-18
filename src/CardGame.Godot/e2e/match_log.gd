extends Node
## Headless end-to-end check for the per-match playtest log (UI/PlaytestLog.cs).
## The file is read WHILE the match is running: every line must already be on disk
## (a freeze or crash must not lose it).
##
## Run (exit code 0 = pass, 1 = fail):
##   godot --headless --path src/CardGame.Godot res://e2e/match_log.tscn

var helper: Node
var gs: Control
var failures: Array[String] = []
var setup_info := ""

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

func click_cell(i: int) -> void:
	await click_at(gs.get_node("MainVBox/BoardHBox/BoardContainer/Cell_%d" % i).get_global_rect().get_center())

func click_hand(i: int) -> void:
	await click_at(gs.get_node("MainVBox/HandAreaSlot").get_child(i).get_global_rect().get_center())

func click_button(text: String) -> void:
	for b in gs.find_children("*", "Button", true, false):
		if b.text == text and b.is_visible_in_tree():
			await click_at(b.get_global_rect().get_center())
			return

func start_scene(setup: String) -> void:
	if gs != null:
		gs.queue_free()
		await get_tree().process_frame
	get_node("/root/GameManager").StartNewGame()
	setup_info = helper.call(setup)
	print("E2E setup: ", setup_info)
	gs = load("res://scenes/GameScene.tscn").instantiate()
	get_tree().root.add_child(gs)
	for i in 5:
		await get_tree().process_frame

func log_text() -> String:
	return helper.ReadLog(helper.MatchLogPath())

func _ready() -> void:
	await get_tree().process_frame
	helper = load("res://e2e/E2EScenario.cs").new()
	add_child(helper)
	helper.SetAnimationSpeed(0.0)   # DEC-UI-012: tests never wait for animations

	print("E2E scenario: match log written during the match")
	await start_scene("SetupMageBase")
	var first_path: String = helper.MatchLogPath()
	print("  log: ", first_path)
	check(first_path.contains("logs") and first_path.ends_with(".log"), "one log file per match, under user://logs/playtests")
	var text := log_text()
	check(text.contains("=== PARTIDA INICIADA ===") and text.contains("seed="), "header with seed")
	check(text.contains("mão: ") and text.contains("(Base"), "hands recorded with card names")

	# Summon the Mage (creates a PendingChoice) — read the file right away, match still running
	await click_hand(0)
	await click_cell(17)
	text = log_text()
	check(text.contains("CMD >> ") and text.contains("Summon("), "command written before the result")
	check(text.contains("CMD << Summon OK") and text.contains("EVENTO CardSummonedEvent"), "result and events written immediately")
	check(text.contains("escolha pendente: ability-mage"), "state snapshot includes the pending choice")
	check(text.contains("INPUT ") and text.contains("MODO "), "UI clicks and selection modes recorded")

	# Rejected command (end turn during a mandatory choice)
	await click_button("Encerrar Turno")
	check(log_text().contains("CMD << EndPhase REJEITADO"), "rejected command recorded with reason")

	# KI-015: the pending choice and the TargetSelectedEvent name the source unit and the targets
	var mage_id := setup_info.get_slice(" ", 0).trim_prefix("mage=")
	var enemy_id: String = helper.ShortIdAt(1, 1, 2)   # enemy Warrior at P2[1,2]
	check(log_text().contains("escolha pendente: ability-mage origem=%s " % mage_id), "pending choice names its source unit")
	await click_cell(7)          # P2[1,2]
	await click_button("Confirmar Seleção")
	text = log_text()
	check(text.contains("EVENTO TargetSelectedEvent { Player = Player1, AbilitySourceId = %s, Targets = [%s] }" % [mage_id, enemy_id]),
		"TargetSelectedEvent shows the source unit and the targets")
	check(not text.contains("System.Guid[]") and not text.contains("AbilitySourceId = 00000000"),
		"no placeholder source nor unreadable target list")

	# Engine error and an exception caught by Godot inside a callback (game keeps running)
	helper.PushTestError()
	helper.call_deferred("ThrowInCallback")
	for i in 3:
		await get_tree().process_frame
	text = log_text()
	check(text.contains("E2E: erro de teste do log"), "engine error recorded")
	check(text.contains("E2E: exceção em callback"), "exception inside a callback recorded")

	# A new match closes the previous file and opens a new one
	await start_scene("SetupMageBase")
	check(helper.MatchLogPath() != first_path, "new match → new file")
	check(helper.ReadLog(first_path).contains("=== LOG ENCERRADO: nova partida iniciada ==="), "previous file closed with reason")

	if failures.is_empty():
		print("E2E PASS match_log")
		get_tree().quit(0)
	else:
		print("E2E FAIL match_log (%d): %s" % [failures.size(), ", ".join(failures)])
		get_tree().quit(1)
