using Godot;
using CardGame.Core.Atlas;
using CardGame.Core.Domain;
using CardGame.Godot.Components;
using CardGame.Godot.UI;

namespace CardGame.Godot;

/// <summary>
/// "Receitas de fusão" screen (Etapa 09C, DEC-ATL-001): read-only, interactive encyclopedia of
/// every card and fusion recipe of one faction at a time, inspired by the Path of Exile passive tree.
/// Data come from <see cref="FusionAtlas"/> (Core, built once and cached); this scene only draws,
/// navigates and selects. It never reads or changes a match (GameManager is not touched), the
/// catalog or the rules.
/// </summary>
public partial class FusionAtlasScreen : Control
{
    // Semantic zoom limits (§8: configurable). Editable in the inspector of FusionAtlas.tscn.
    [Export] public float MinZoom { get; set; } = 0.08f;
    [Export] public float MaxZoom { get; set; } = 2.5f;
    [Export] public float MidZoomFrom { get; set; } = 0.40f;
    [Export] public float CloseZoomFrom { get; set; } = 0.90f;

    private const int MaxSearchResults = 12;

    private FusionAtlasGraph _graph = null!;
    private AtlasFilter _filter = AtlasFilter.None;
    private AtlasView _view = null!;
    private IReadOnlyList<CardNode> _searchResults = [];

    private Button _orderButton = null!;
    private Button _destructionButton = null!;
    private LineEdit _search = null!;
    private PanelContainer _searchPopup = null!;
    private ItemList _searchList = null!;

    public AtlasCanvas Canvas { get; private set; } = null!;
    public AtlasSidePanel SidePanel { get; private set; } = null!;
    public AtlasFilterPanel FilterPanel { get; private set; } = null!;
    public Button BackButton { get; private set; } = null!;

    public Faction CurrentFaction { get; private set; } = Faction.Order;
    public string? SelectedId { get; private set; }
    public AtlasView View => _view;
    public IReadOnlyList<CardNode> SearchResults => _searchResults;

    // Godot-visible accessors for the E2E driver (GDScript cannot see Core types).
    public int VisibleCardCount => _view.Cards.Count;
    public int VisibleRecipeCount => _view.Recipes.Count;
    public string[] SearchResultIds => _searchResults.Select(c => c.Id).ToArray();
    public bool IsNodeVisible(string id) => _view.IsVisible(id);
    public void SetFactionByName(string name) => SetFaction(Enum.Parse<Faction>(name));

    public override void _Ready()
    {
        _graph = FusionAtlas.Graph;
        BuildUi();
        SetFaction(Faction.Order);
    }

    // ── Public actions (also used by the E2E driver) ──────────────────────────

    public void SetFaction(Faction faction)
    {
        CurrentFaction = faction;
        _orderButton.SetPressedNoSignal(faction == Faction.Order);
        _destructionButton.SetPressedNoSignal(faction == Faction.Destruction);

        _view = AtlasQuery.View(_graph, faction, _filter);
        Canvas.SetData(_graph, FusionAtlas.LayoutFor(faction), FusionAtlas.IndexFor(faction), _view);

        // §7: a selection of the other faction is not compatible with the new one.
        if (SelectedId is not null && !AtlasQuery.BelongsTo(_graph, SelectedId, faction))
            ClearSelection();
        else
            RefreshSelection();
        RunSearch(_search.Text);
    }

    public void ApplyFilter(AtlasFilter filter)
    {
        _filter = filter;
        _view = AtlasQuery.View(_graph, CurrentFaction, filter);
        Canvas.SetView(_view);
        if (SelectedId is not null && !_view.IsVisible(SelectedId))
            ClearSelection();
        else
            RefreshSelection();
        RunSearch(_search.Text);
    }

    public void SelectCard(string cardId, bool center)
    {
        if (_graph.GetCard(cardId) is not { } card || !_view.CardIds.Contains(cardId)) return;
        SelectedId = cardId;
        Canvas.SetHighlight(AtlasQuery.HighlightCard(_graph, cardId));
        SidePanel.ShowCard(card);
        if (center) Canvas.CenterOn(cardId);
    }

    public void SelectRecipe(string recipeId, bool center)
    {
        if (_graph.GetRecipe(recipeId) is not { } recipe || !_view.RecipeIds.Contains(recipeId)) return;
        SelectedId = recipeId;
        Canvas.SetHighlight(AtlasQuery.HighlightRecipe(_graph, recipeId));
        SidePanel.ShowRecipe(recipe);
        if (center) Canvas.CenterOn(recipeId);
    }

    public void ClearSelection()
    {
        SelectedId = null;
        Canvas.SetHighlight(null);
        SidePanel.ShowNothing(_view.Cards.Count, _view.Recipes.Count);
    }

    /// <summary>Cards of the current faction and filter matching the text (PT-BR labels included).</summary>
    public int RunSearch(string text)
    {
        _searchResults = AtlasQuery.Search(_graph, CurrentFaction, text, SearchTerms)
            .Where(c => _view.CardIds.Contains(c.Id))
            .ToList();

        _searchList.Clear();
        foreach (var card in _searchResults.Take(MaxSearchResults))
            _searchList.AddItem(CardTexts.NameWithLevel(card.Definition));
        if (_searchResults.Count > MaxSearchResults)
            _searchList.AddItem($"… e mais {_searchResults.Count - MaxSearchResults}", null, false);
        if (_searchResults.Count == 0 && !string.IsNullOrWhiteSpace(text))
            _searchList.AddItem("Nenhuma carta encontrada", null, false);

        _searchPopup.Visible = !string.IsNullOrWhiteSpace(text) && _search.HasFocus();
        PlaceSearchPopup();
        return _searchResults.Count;
    }

    public void SelectSearchResult(int index)
    {
        if (index < 0 || index >= Math.Min(_searchResults.Count, MaxSearchResults)) return;
        _searchPopup.Visible = false;
        SelectCard(_searchResults[index].Id, center: true);
    }

    public void CenterOnSelection()
    {
        if (SelectedId is not null) Canvas.CenterOn(SelectedId);
    }

    public void BackToMenu() => GetTree().ChangeSceneToFile("res://scenes/MainMenu.tscn");

    // ── Input ─────────────────────────────────────────────────────────────────

    public override void _UnhandledInput(InputEvent @event)
    {
        if (!@event.IsActionPressed("ui_cancel")) return;
        if (_searchPopup.Visible) _searchPopup.Visible = false;
        else ClearSelection();
        GetViewport().SetInputAsHandled();
    }

    private void OnCanvasClicked(string? id)
    {
        _searchPopup.Visible = false;
        if (id is null) ClearSelection();
        else if (_graph.GetCard(id) is not null) SelectCard(id, center: false);
        else SelectRecipe(id, center: false);
    }

    private void RefreshSelection()
    {
        if (SelectedId is null) { ClearSelection(); return; }
        if (_graph.GetCard(SelectedId) is not null) SelectCard(SelectedId, center: false);
        else SelectRecipe(SelectedId, center: false);
    }

    // ── Texts ─────────────────────────────────────────────────────────────────

    private static IEnumerable<string> SearchTerms(CardNode card)
    {
        foreach (var a in card.Archetypes) yield return CardTexts.ArchetypeName(a);
        foreach (var e in card.Elements) yield return CardTexts.ElementName(e);
        yield return CardTexts.LevelName(card.Level);
        var kind = CardTexts.LegendaryKindName(card.Definition);
        if (kind != "") yield return kind;
        if (card.AbilityId is not null) yield return AbilityTexts.Name(card.AbilityId);
    }

    private string Describe(string id)
    {
        if (_graph.GetCard(id) is { } card)
            return $"{CardTexts.NameWithLevel(card.Definition)}\n" +
                   $"{string.Join("/", card.Archetypes.Select(CardTexts.ArchetypeName))} · " +
                   $"{string.Join("/", card.Elements.Select(CardTexts.ElementName))} · Poder {card.Power}";

        var r = _graph.GetRecipe(id)!;
        string N(string cardId) => CardTexts.NameWithLevel(_graph.GetCard(cardId)!.Definition);
        var ingredients = r.IsSameCard ? $"{N(r.IngredientAId)} ×2" : $"{N(r.IngredientAId)} + {N(r.IngredientBId)}";
        return $"{CardTexts.RecipeKindName(r.Kind)}{(r.IsResultChoice ? " (escolha)" : "")}\n{ingredients}\n→ {N(r.ResultId)}";
    }

    // ── Layout ────────────────────────────────────────────────────────────────

    private void BuildUi()
    {
        var background = new ColorRect { Name = "Background", Color = UITheme.BgDeep, MouseFilter = MouseFilterEnum.Ignore };
        background.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(background);
        GameScene.AddBackgroundArt(background, "menu");

        var root = new VBoxContainer { Name = "Root" };
        root.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        root.AddThemeConstantOverride("separation", 0);
        AddChild(root);

        root.AddChild(BuildTopBar());

        var body = new HBoxContainer { Name = "Body", SizeFlagsVertical = SizeFlags.ExpandFill };
        body.AddThemeConstantOverride("separation", 0);
        root.AddChild(body);

        FilterPanel = new AtlasFilterPanel { Name = "FilterPanel", CustomMinimumSize = new Vector2(250, 0) };
        FilterPanel.FilterChanged += ApplyFilter;
        body.AddChild(FilterPanel);

        Canvas = new AtlasCanvas
        {
            Name = "Canvas",
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            ZoomSettings = new AtlasZoomSettings
            {
                MinZoom = MinZoom, MaxZoom = MaxZoom, MidFrom = MidZoomFrom, CloseFrom = CloseZoomFrom,
            },
            DescribeNode = Describe,
        };
        Canvas.NodeClicked += OnCanvasClicked;
        body.AddChild(Canvas);

        SidePanel = new AtlasSidePanel { Name = "SidePanel", CustomMinimumSize = new Vector2(420, 0) };
        SidePanel.SetGraph(_graph);
        SidePanel.CardLinkPressed += id => SelectCard(id, center: true);
        SidePanel.RecipeLinkPressed += id => SelectRecipe(id, center: true);
        body.AddChild(SidePanel);

        // Floating search results, over the map.
        _searchPopup = new PanelContainer { Name = "SearchPopup", Visible = false, CustomMinimumSize = new Vector2(380, 0) };
        _searchPopup.AddThemeStyleboxOverride("panel", new StyleBoxFlat
        {
            BgColor = UITheme.BgPanel, BorderColor = UITheme.BorderHover,
            BorderWidthLeft = 1, BorderWidthRight = 1, BorderWidthTop = 1, BorderWidthBottom = 1,
            ContentMarginLeft = 4, ContentMarginRight = 4, ContentMarginTop = 4, ContentMarginBottom = 4,
        });
        _searchList = new ItemList { Name = "Results", AutoHeight = true, FocusMode = FocusModeEnum.None };
        _searchList.AddThemeFontSizeOverride("font_size", UITheme.FontSizeButton);
        _searchList.ItemClicked += (index, _, _) => SelectSearchResult((int)index);
        _searchPopup.AddChild(_searchList);
        AddChild(_searchPopup);
    }

    private Control BuildTopBar()
    {
        var bar = new PanelContainer { Name = "TopBar", CustomMinimumSize = new Vector2(0, 60) };
        bar.AddThemeStyleboxOverride("panel", new StyleBoxFlat
        {
            BgColor = UITheme.BgPanel, BorderColor = UITheme.BorderDefault, BorderWidthBottom = 1,
            ContentMarginLeft = UITheme.PanelPadding, ContentMarginRight = UITheme.PanelPadding,
            ContentMarginTop = 8, ContentMarginBottom = 8,
        });

        var row = new HBoxContainer { Name = "Row" };
        row.AddThemeConstantOverride("separation", 8);
        bar.AddChild(row);

        BackButton = BarButton("BackButton", "← Voltar ao menu", BackToMenu);
        row.AddChild(BackButton);

        var title = new Label { Name = "Title", Text = "Receitas de fusão", VerticalAlignment = VerticalAlignment.Center };
        title.AddThemeFontSizeOverride("font_size", UITheme.FontSizeTitle);
        title.AddThemeColorOverride("font_color", UITheme.TextPrimary);
        row.AddChild(title);

        row.AddChild(new Control { CustomMinimumSize = new Vector2(24, 0) });

        var group = new ButtonGroup();
        _orderButton = FactionButton("OrderButton", "Ordem", Faction.Order, group, UITheme.FactionOrder);
        _destructionButton = FactionButton("DestructionButton", "Destruição", Faction.Destruction, group, UITheme.FactionDestruction);
        row.AddChild(_orderButton);
        row.AddChild(_destructionButton);

        row.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });

        _search = new LineEdit
        {
            Name = "Search",
            PlaceholderText = "Buscar: nome, arquétipo, elemento, nível…",
            CustomMinimumSize = new Vector2(380, 0),
            ClearButtonEnabled = true,
        };
        _search.TextChanged += text => RunSearch(text);
        _search.TextSubmitted += _ => SelectSearchResult(0);
        _search.FocusEntered += () => RunSearch(_search.Text);
        // The LineEdit consumes Esc, so _UnhandledInput never sees it while the search has focus.
        _search.GuiInput += e =>
        {
            if (!e.IsActionPressed("ui_cancel")) return;
            _searchPopup.Visible = false;
            _search.ReleaseFocus();
            _search.AcceptEvent();
        };
        row.AddChild(_search);

        row.AddChild(new Control { CustomMinimumSize = new Vector2(16, 0) });
        row.AddChild(BarButton("ZoomOutButton", "−", () => Canvas.ZoomOut(), "Diminuir zoom"));
        row.AddChild(BarButton("ZoomInButton", "+", () => Canvas.ZoomIn(), "Aumentar zoom"));
        row.AddChild(BarButton("ResetViewButton", "Restaurar vista", () => Canvas.ResetView()));
        row.AddChild(BarButton("CenterButton", "Centralizar", CenterOnSelection, "Centralizar na seleção"));
        row.AddChild(BarButton("ClearSelectionButton", "Limpar seleção", ClearSelection));
        return bar;
    }

    private Button FactionButton(string name, string text, Faction faction, ButtonGroup group, Color color)
    {
        var button = new Button
        {
            Name = name, Text = text, ToggleMode = true, ButtonGroup = group,
            CustomMinimumSize = new Vector2(120, 0), FocusMode = FocusModeEnum.None,
        };
        button.AddThemeFontSizeOverride("font_size", UITheme.FontSizeHud);
        button.AddThemeColorOverride("font_pressed_color", color);
        button.Toggled += on => { if (on && CurrentFaction != faction) SetFaction(faction); };
        return button;
    }

    private static Button BarButton(string name, string text, Action onPressed, string? tooltip = null)
    {
        var button = new Button { Name = name, Text = text, TooltipText = tooltip ?? "", FocusMode = FocusModeEnum.None };
        button.AddThemeFontSizeOverride("font_size", UITheme.FontSizeButton);
        if (text.Length == 1) button.CustomMinimumSize = new Vector2(40, 0);
        button.Pressed += onPressed;
        return button;
    }

    private void PlaceSearchPopup()
    {
        if (!_searchPopup.Visible) return;
        var rect = _search.GetGlobalRect();
        _searchPopup.Position = new Vector2(rect.Position.X, rect.End.Y + 4);
        _searchPopup.Size = new Vector2(rect.Size.X, 0);
    }
}
