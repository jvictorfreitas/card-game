extends Node
## Headless end-to-end validation of the Fusion Atlas (Etapa 09D, issue #48; DEC-ATL-001 a 005).
## Starts at the real main menu and drives the screen through injected input (clicks, wheel,
## drag, Escape, typing) wherever the UI accepts it:
##   menu → "Receitas de fusão" → atlas; initial view (faction, counts, far zoom, culling);
##   card and recipe selection by click; highlight and dimming; side panel rows (×2, escolha);
##   panel links (card and recipe) with camera centring; Escape and empty-map click clear the
##   selection; wheel zoom with the far → mid → close transitions keeping node positions;
##   zoom buttons and limits; drag to pan (not a click); faction switch; filters; search;
##   "← Voltar ao menu"; and the match left untouched (full state fingerprint before/after).
##
## Run (exit code 0 = pass, 1 = fail):
##   godot --headless --path src/CardGame.Godot res://e2e/fusion_atlas.tscn

const ORDER := 0
const DESTRUCTION := 1
const FAR := 0
const MID := 1
const CLOSE := 2

var helper: Node
var atlas: Control
var canvas: Control
var failures: Array[String] = []

# ── Assertions ────────────────────────────────────────────────────────────────

func check(condition: bool, label: String) -> void:
	print(("  [OK]   " if condition else "  [FAIL] ") + label)
	if not condition:
		failures.append(label)

func near(a: Vector2, b: Vector2, tolerance: float) -> bool:
	return a.distance_to(b) <= tolerance

# ── Input helpers (push_input with viewport coordinates, as the other E2E suites) ──

func frames(n: int = 3) -> void:
	for i in n:
		await get_tree().process_frame

func wait(seconds: float) -> void:
	await get_tree().create_timer(seconds).timeout

func mouse_button(p: Vector2, index: MouseButton, pressed: bool) -> void:
	var ev := InputEventMouseButton.new()
	ev.button_index = index
	ev.pressed = pressed
	ev.position = p
	ev.global_position = p
	get_viewport().push_input(ev, true)

func click_at(p: Vector2) -> void:
	mouse_button(p, MOUSE_BUTTON_LEFT, true)
	mouse_button(p, MOUSE_BUTTON_LEFT, false)
	await frames()

func wheel_at(p: Vector2, up: bool) -> void:
	var index := MOUSE_BUTTON_WHEEL_UP if up else MOUSE_BUTTON_WHEEL_DOWN
	mouse_button(p, index, true)
	mouse_button(p, index, false)
	await frames(1)

func drag(from: Vector2, to: Vector2) -> void:
	mouse_button(from, MOUSE_BUTTON_LEFT, true)
	var steps := 8
	var last := from
	for i in range(1, steps + 1):
		var p := from.lerp(to, float(i) / steps)
		var ev := InputEventMouseMotion.new()
		ev.position = p
		ev.global_position = p
		ev.relative = p - last
		ev.button_mask = MOUSE_BUTTON_MASK_LEFT
		get_viewport().push_input(ev, true)
		last = p
	mouse_button(to, MOUSE_BUTTON_LEFT, false)
	await frames()

func press_escape() -> void:
	for pressed in [true, false]:
		var ev := InputEventKey.new()
		ev.keycode = KEY_ESCAPE
		ev.physical_keycode = KEY_ESCAPE
		ev.pressed = pressed
		get_viewport().push_input(ev, true)
	await frames()

func button_in(root: Node, text: String) -> Button:
	for b in root.find_children("*", "Button", true, false):
		if b.text == text and b.is_visible_in_tree():
			return b
	return null

func click_control(c: Control) -> void:
	await click_at(c.get_global_rect().get_center())

## Canvas-local point → viewport point.
func on_canvas(local: Vector2) -> Vector2:
	return canvas.get_global_rect().position + local

func click_node(id: String) -> void:
	await click_at(on_canvas(canvas.ScreenPositionOf(id)))

func node_on_screen(id: String) -> bool:
	var p: Vector2 = canvas.ScreenPositionOf(id)
	return Rect2(Vector2(20, 20), canvas.size - Vector2(40, 40)).has_point(p)

## A null C# string reaches GDScript as "" — both mean "nothing selected".
func no_selection() -> bool:
	return atlas.SelectedId == null or atlas.SelectedId == ""

## Brings a node into view (instantly) before clicking it.
func show_node(id: String) -> void:
	if not node_on_screen(id):
		canvas.CenterOn(id, true)
		await frames()

## Types like a keyboard into the focused control, one key event per character.
func type_text(text: String) -> void:
	for ch in text:
		for pressed in [true, false]:
			var ev := InputEventKey.new()
			ev.unicode = ch.unicode_at(0)
			ev.keycode = OS.find_keycode_from_string(ch) if ch != " " else KEY_SPACE
			ev.pressed = pressed
			get_viewport().push_input(ev, true)
	await frames()

func rows_containing(text: String) -> int:
	var n := 0
	for row in atlas.SidePanel.RowTextArray:
		if text in row:
			n += 1
	return n

# ── Scenarios ─────────────────────────────────────────────────────────────────

func scenario_open_from_menu() -> void:
	print("scenario: abrir pelo menu principal")
	var menu: Node = load("res://scenes/MainMenu.tscn").instantiate()
	get_tree().root.add_child(menu)
	get_tree().current_scene = menu
	await frames()

	var b := button_in(menu, "Receitas de fusão")
	check(b != null, "menu principal tem o botão \"Receitas de fusão\"")
	if b == null:
		return
	await click_control(b)
	await frames(5)

	atlas = get_tree().current_scene
	check(atlas != null and atlas.scene_file_path == "res://scenes/FusionAtlas.tscn", "o botão abre a cena FusionAtlas.tscn")
	canvas = atlas.Canvas
	await frames(3)

	check(atlas.CurrentFaction == ORDER, "abre na facção Ordem")
	check(atlas.find_child("OrderButton", true, false).button_pressed, "botão Ordem marcado")
	check(atlas.VisibleCardCount == 216 and atlas.VisibleRecipeCount == 804, "Ordem: 216 cartas e 804 receitas visíveis (%d/%d)" % [atlas.VisibleCardCount, atlas.VisibleRecipeCount])
	check(canvas.Detail == FAR, "vista inicial no zoom distante")
	check(no_selection(), "nenhuma seleção inicial")
	check(atlas.SidePanel.TitleText == "Receitas de fusão", "painel lateral mostra a legenda")
	check(canvas.LastDrawnCards == 216 and canvas.LastDrawnRecipes == 0, "zoom distante desenha as 216 cartas e nenhuma receita (%d/%d)" % [canvas.LastDrawnCards, canvas.LastDrawnRecipes])
	check(node_on_screen("base-Order-Warrior-Water") and node_on_screen("base-Order-Demon-Air"), "vista inicial enquadra o anel externo inteiro")

func scenario_select_card_by_click() -> void:
	print("scenario: selecionar carta com clique")
	var id := "leg-Order-Warrior-Fire"
	await click_node(id)
	check(atlas.SelectedId == id, "clique seleciona a Lendária Guerreiro Fogo")
	check(canvas.IsHighlighted(id), "carta selecionada destacada")
	check(canvas.IsHighlighted("adv-Order-Warrior-Fire|adv-Order-Warrior-Fire->leg-Order-Warrior-Fire"), "receita que a produz destacada")
	check(canvas.IsHighlighted("adv-Order-Warrior-Fire") and canvas.IsHighlighted("base-Order-Dragon-Air"), "ingredientes das receitas destacados")
	check(not canvas.IsHighlighted("base-Order-Mage-Water") and not canvas.IsHighlighted("leg-Order-Fairy-Air"), "cartas sem relação não destacadas (esmaecidas)")
	check(canvas.LastDrawnRecipes == 19, "zoom distante desenha só as 19 receitas destacadas (%d)" % canvas.LastDrawnRecipes)
	check(atlas.SidePanel.TitleText == "Warrior Fire", "painel mostra a carta")
	check(atlas.SidePanel.RowTextArray.size() == 19, "painel lista as 19 receitas que produzem a carta e nenhuma de uso (Lendária)")
	check(rows_containing("Warrior Fire (Avançada) ×2 → Warrior Fire (Lendária)") == 1, "receita de duas cópias mostrada com ×2")

func scenario_panel_links() -> void:
	print("scenario: links do painel")
	atlas.SidePanel.ActivateLink("card:adv-Order-Warrior-Fire")
	await wait(0.6)
	check(atlas.SelectedId == "adv-Order-Warrior-Fire", "link de ingrediente seleciona a Avançada")
	check(near(canvas.ScreenPositionOf("adv-Order-Warrior-Fire"), canvas.size / 2, 2.0), "câmera centralizada na carta do link")
	check(canvas.Detail >= MID, "navegação aproxima até pelo menos o zoom intermediário")
	check(rows_containing("(escolha)") == 5, "Avançada: as 5 receitas Base+Base mistas que a produzem aparecem com (escolha) (%d)" % rows_containing("(escolha)"))

	var recipe := "base-Order-Warrior-Fire|base-Order-Mage-Fire->adv-Order-Warrior-Fire"
	atlas.SidePanel.ActivateLink("recipe:" + recipe)
	await wait(0.6)
	check(atlas.SelectedId == recipe, "link de receita seleciona a receita")
	check(canvas.HighlightedCount == 4, "receita destaca os 2 ingredientes, o resultado e ela mesma (%d)" % canvas.HighlightedCount)
	check(atlas.SidePanel.TitleText == "Receita", "painel mostra a receita")
	check(rows_containing("Warrior Fire (Base) + Mage Fire (Base) → Warrior Fire (Avançada) (escolha)") == 1, "receita mista mostrada com (escolha)")

	atlas.SidePanel.ActivateLink("card:adv-Order-Warrior-Fire")
	await wait(0.6)

func scenario_click_recipe_on_map() -> void:
	print("scenario: selecionar receita no mapa")
	var recipe := "adv-Order-Warrior-Fire|adv-Order-Warrior-Fire->leg-Order-Warrior-Fire"
	if not node_on_screen(recipe):
		canvas.CenterOn(recipe, true)
		await frames()
	check(canvas.Detail >= MID, "receitas clicáveis a partir do zoom intermediário")
	await click_node(recipe)
	check(atlas.SelectedId == recipe, "clique no losango seleciona a receita")
	check(canvas.HighlightedCount == 3, "receita de duas cópias destaca a Avançada, a Lendária e a receita (%d)" % canvas.HighlightedCount)
	check(rows_containing("Warrior Fire (Avançada) ×2 → Warrior Fire (Lendária)") == 1, "painel indica 2 cópias")

func scenario_clear_selection() -> void:
	print("scenario: limpar seleção")
	await press_escape()
	check(no_selection() and canvas.HighlightedCount == 0, "Esc limpa a seleção")

	await show_node("adv-Order-Mage-Fire")
	await click_node("adv-Order-Mage-Fire")
	check(atlas.SelectedId == "adv-Order-Mage-Fire", "nova seleção por clique")
	await click_at(on_canvas(Vector2(6, 6)))
	check(no_selection(), "clique no fundo do mapa limpa a seleção")

	await show_node("adv-Order-Mage-Fire")
	await click_node("adv-Order-Mage-Fire")
	await click_control(button_in(atlas, "Limpar seleção"))
	check(no_selection(), "botão \"Limpar seleção\" limpa a seleção")

func scenario_zoom_levels() -> void:
	print("scenario: zoom e níveis de detalhe")
	await click_control(button_in(atlas, "Restaurar vista"))
	var initial: float = canvas.Zoom
	check(canvas.Detail == FAR, "\"Restaurar vista\" volta ao zoom distante")

	var id := "adv-Order-Mage-Fire"
	var anchor: Vector2 = canvas.ScreenPositionOf(id)
	check(canvas.HitTest(anchor) == id, "zoom distante: a carta está sob o ponto")
	var seen_mid := false
	var seen_close := false
	var moved := 0.0
	for i in 12:
		await wheel_at(on_canvas(anchor), true)
		moved = max(moved, canvas.ScreenPositionOf(id).distance_to(anchor))
		if canvas.Detail == MID and not seen_mid:
			seen_mid = true
			check(canvas.HitTest(anchor) == id, "zoom intermediário: a mesma carta continua sob o ponto")
		if canvas.Detail == CLOSE and not seen_close:
			seen_close = true
			check(canvas.HitTest(anchor) == id, "zoom próximo: a mesma carta continua sob o ponto")
	check(seen_mid and seen_close, "a roda do mouse passa por distante → intermediário → próximo")
	check(moved < 1.0, "o nó não se desloca durante o zoom ancorado no cursor (%.2f px)" % moved)
	check(canvas.Zoom > initial, "roda para cima aproxima")
	check(canvas.LastDrawnCards < 216, "zoom próximo desenha só as cartas visíveis (culling: %d)" % canvas.LastDrawnCards)

	for i in 30:
		await wheel_at(on_canvas(anchor), true)
	check(is_equal_approx(canvas.Zoom, 2.5), "zoom limitado ao máximo configurado (%.3f)" % canvas.Zoom)

	var before: float = canvas.Zoom
	await wheel_at(on_canvas(anchor), false)
	check(canvas.Zoom < before, "roda para baixo afasta")

	before = canvas.Zoom
	await click_control(button_in(atlas, "−"))
	check(canvas.Zoom < before, "botão − diminui o zoom")
	before = canvas.Zoom
	await click_control(button_in(atlas, "+"))
	check(canvas.Zoom > before, "botão + aumenta o zoom")

	for i in 60:
		await wheel_at(on_canvas(anchor), false)
	check(is_equal_approx(canvas.Zoom, 0.08), "zoom limitado ao mínimo configurado (%.3f)" % canvas.Zoom)

	await click_control(button_in(atlas, "Restaurar vista"))
	check(is_equal_approx(canvas.Zoom, initial), "\"Restaurar vista\" restaura o zoom inicial")

func scenario_pan() -> void:
	print("scenario: arrastar o mapa")
	var center: Vector2 = canvas.CameraCenter
	var zoom: float = canvas.Zoom
	var from := on_canvas(canvas.size / 2 + Vector2(37, 23))
	await drag(from, from + Vector2(200, 120))
	var expected: Vector2 = center - Vector2(200, 120) / zoom
	check(near(canvas.CameraCenter, expected, 0.5), "arrastar move a câmera pelo deslocamento do mouse")
	check(no_selection(), "arrastar não conta como clique (nada selecionado)")
	await click_control(button_in(atlas, "Restaurar vista"))

func scenario_faction_switch() -> void:
	print("scenario: alternar facção")
	atlas.SelectCard("base-Order-Warrior-Fire", false)
	await click_control(atlas.find_child("DestructionButton", true, false))
	check(atlas.CurrentFaction == DESTRUCTION, "botão Destruição troca a facção")
	check(no_selection(), "seleção da Ordem removida ao trocar para Destruição")
	check(atlas.SidePanel.TitleText == "Receitas de fusão", "painel volta para a legenda")
	check(atlas.VisibleCardCount == 216 and atlas.VisibleRecipeCount == 804, "Destruição: 216 cartas e 804 receitas")
	check(atlas.IsNodeVisible("base-Destruction-Warrior-Fire") and not atlas.IsNodeVisible("base-Order-Warrior-Fire"), "só cartas da Destruição visíveis")
	await show_node("leg-Destruction-Zombie+Demon-Fire")
	await click_node("leg-Destruction-Zombie+Demon-Fire")
	check(atlas.SelectedId == "leg-Destruction-Zombie+Demon-Fire", "seleção funciona na Destruição")
	check(rows_containing("Zombie Fire (Avançada) + Demon Fire (Avançada)") == 1, "híbrida mostra sua receita de duas Avançadas")
	await click_control(atlas.find_child("OrderButton", true, false))
	check(atlas.CurrentFaction == ORDER and no_selection(), "volta para a Ordem sem seleção")

func scenario_filters() -> void:
	print("scenario: filtros")
	var panel: Control = atlas.FilterPanel
	atlas.SelectCard("adv-Order-Warrior-Fire", false)
	await click_control(panel.find_child("Arquétipo_Dragon", true, false))
	check(atlas.VisibleCardCount == 56 and atlas.VisibleRecipeCount == 24, "filtro Dragão: 56 cartas e 24 receitas (%d/%d)" % [atlas.VisibleCardCount, atlas.VisibleRecipeCount])
	check(no_selection(), "seleção oculta pelo filtro é removida")
	check(not atlas.IsNodeVisible("adv-Order-Warrior-Fire") and atlas.IsNodeVisible("leg-Order-Warrior+Dragon-Fire"), "filtro mantém só cartas com Dragão")
	await frames()
	check(canvas.LastDrawnCards == 56, "o mapa desenha só as cartas filtradas (%d)" % canvas.LastDrawnCards)

	await click_control(panel.find_child("Nível_Base", true, false))
	check(atlas.VisibleCardCount == 4 and atlas.VisibleRecipeCount == 0, "Dragão + Base: 4 cartas e nenhuma receita")

	await click_control(button_in(panel, "Limpar filtros"))
	check(atlas.VisibleCardCount == 216 and atlas.VisibleRecipeCount == 804, "\"Limpar filtros\" mostra tudo de novo")

	await click_control(panel.find_child("Tipo de fusão_AdvancedBase", true, false))
	check(atlas.VisibleCardCount == 216 and atlas.VisibleRecipeCount == 432, "tipo Avançada + Base: 432 receitas")
	await click_control(button_in(panel, "Limpar filtros"))

	panel.SetLegendaryKind(1)
	await frames()
	check(atlas.VisibleCardCount == 96 and not atlas.IsNodeVisible("leg-Order-Warrior+Mage-Fire"), "só especializadas: 96 cartas, sem híbridas")
	panel.SetLegendaryKind(2)
	await frames()
	check(atlas.VisibleCardCount == 168 and not atlas.IsNodeVisible("leg-Order-Warrior-Fire"), "só híbridas: 168 cartas, sem especializadas")
	await click_control(button_in(panel, "Limpar filtros"))
	check(atlas.VisibleCardCount == 216, "filtros limpos")

func scenario_search() -> void:
	print("scenario: busca")
	var search: LineEdit = atlas.find_child("Search", true, false)
	var popup: Control = atlas.find_child("SearchPopup", true, false)
	var results: ItemList = atlas.find_child("Results", true, false)
	await click_control(search)
	await type_text("lendaria fogo fada")
	await frames()
	var ids: Array = atlas.SearchResultIds
	check(ids.size() == 18, "\"lendaria fogo fada\" (sem acento) encontra 18 cartas (%d)" % ids.size())
	var all_match := true
	for id in ids:
		all_match = all_match and id.begins_with("leg-Order-") and "Fairy" in id and "Fire" in id
	check(all_match, "resultados são Lendárias da Ordem com Fada e Fogo")
	check(popup.visible and results.item_count == 13, "lista mostra 12 resultados e \"… e mais 6\"")

	var item := results.get_item_rect(0)
	await click_at(results.get_global_rect().position + item.get_center())
	await wait(0.6)
	check(atlas.SelectedId == ids[0], "clicar no resultado seleciona a carta")
	check(not popup.visible, "a lista fecha após escolher")
	check(near(canvas.ScreenPositionOf(ids[0]), canvas.size / 2, 2.0), "câmera centralizada no resultado")

	await click_control(atlas.find_child("DestructionButton", true, false))
	ids = atlas.SearchResultIds
	all_match = ids.size() == 18
	for id in ids:
		all_match = all_match and id.begins_with("leg-Destruction-")
	check(all_match, "trocar de facção refaz a busca na Destruição")

	await click_control(atlas.FilterPanel.find_child("Arquétipo_Dragon", true, false))
	ids = atlas.SearchResultIds
	all_match = ids.size() > 0
	for id in ids:
		all_match = all_match and "Dragon" in id
	check(all_match, "busca respeita os filtros (%d resultados com Dragão)" % ids.size())
	await click_control(button_in(atlas.FilterPanel, "Limpar filtros"))

	search.clear()
	await click_control(search)
	await type_text("zzz")
	await frames()
	check(atlas.SearchResultIds.size() == 0 and results.item_count == 1, "busca sem resultado mostra \"Nenhuma carta encontrada\"")
	await press_escape()
	check(not popup.visible, "Esc fecha a lista de resultados")
	search.clear()
	await click_control(atlas.find_child("OrderButton", true, false))

func scenario_back_to_menu() -> void:
	print("scenario: voltar ao menu")
	await click_control(atlas.BackButton)
	await frames(5)
	var scene := get_tree().current_scene
	check(scene != null and scene.scene_file_path == "res://scenes/MainMenu.tscn", "\"← Voltar ao menu\" volta ao menu principal")

# ── Runner ────────────────────────────────────────────────────────────────────

func _ready() -> void:
	await get_tree().process_frame
	helper = load("res://e2e/E2EScenario.cs").new()
	add_child(helper)

	# A match in progress, to prove the Atlas neither reads into nor changes it.
	GameManager.StartNewGameWithSeed(4242)
	var before: String = helper.StateFingerprint()

	await scenario_open_from_menu()
	if atlas != null:
		await scenario_select_card_by_click()
		await scenario_panel_links()
		await scenario_click_recipe_on_map()
		await scenario_clear_selection()
		await scenario_zoom_levels()
		await scenario_pan()
		await scenario_faction_switch()
		await scenario_filters()
		await scenario_search()
		await scenario_back_to_menu()

	check(helper.StateFingerprint() == before, "partida em andamento inalterada após usar o Atlas (estado completo igual)")

	if failures.is_empty():
		print("E2E PASS fusion_atlas")
		get_tree().quit(0)
	else:
		print("E2E FAIL fusion_atlas (%d): %s" % [failures.size(), ", ".join(failures)])
		get_tree().quit(1)
