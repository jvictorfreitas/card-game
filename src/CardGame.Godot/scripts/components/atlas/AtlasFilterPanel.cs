using Godot;
using CardGame.Core.Atlas;
using CardGame.Core.Domain;
using CardGame.Godot.UI;

namespace CardGame.Godot.Components;

/// <summary>
/// Left panel of the Fusion Atlas (Etapa 09C): visual filters by archetype, element, level,
/// fusion type and specialized/hybrid Legendaries. Nothing checked in a group = all (DEC-ATL-005).
/// Only hides nodes on screen: it never changes the catalog, the recipes or the rules.
/// </summary>
public partial class AtlasFilterPanel : PanelContainer
{
    private readonly Dictionary<Archetype, CheckBox> _archetypes = new();
    private readonly Dictionary<Element, CheckBox> _elements = new();
    private readonly Dictionary<CardLevel, CheckBox> _levels = new();
    private readonly Dictionary<FusionRecipeKind, CheckBox> _kinds = new();
    private OptionButton _legendaryKind = null!;
    private bool _silent;

    /// <summary>The filter changed.</summary>
    public event Action<AtlasFilter>? FilterChanged;

    public AtlasFilter Filter { get; private set; } = AtlasFilter.None;

    public override void _Ready()
    {
        AddThemeStyleboxOverride("panel", new StyleBoxFlat
        {
            BgColor = UITheme.BgPanel,
            BorderColor = UITheme.BorderDefault,
            BorderWidthRight = 1,
            ContentMarginLeft = UITheme.PanelPadding, ContentMarginRight = UITheme.PanelPadding,
            ContentMarginTop = UITheme.PanelPadding,  ContentMarginBottom = UITheme.PanelPadding,
        });

        var scroll = new ScrollContainer { Name = "Scroll", HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        AddChild(scroll);
        var box = new VBoxContainer { Name = "Content", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        box.AddThemeConstantOverride("separation", 2);
        scroll.AddChild(box);

        box.AddChild(Header("Filtros", UITheme.FontSizeTitle));
        box.AddChild(Hint("Nada marcado num grupo = todos."));

        Group(box, "Arquétipo", Enum.GetValues<Archetype>(), _archetypes, CardTexts.ArchetypeName);
        Group(box, "Elemento",  Enum.GetValues<Element>(),   _elements,   CardTexts.ElementName);
        Group(box, "Nível",     Enum.GetValues<CardLevel>(), _levels,     CardTexts.LevelName);
        Group(box, "Tipo de fusão", Enum.GetValues<FusionRecipeKind>(), _kinds, CardTexts.RecipeKindName);

        box.AddChild(Header("Lendárias", UITheme.FontSizeHud));
        _legendaryKind = new OptionButton { Name = "LegendaryKind", FocusMode = FocusModeEnum.None };
        _legendaryKind.AddItem("Todas", (int)LegendaryKindFilter.All);
        _legendaryKind.AddItem("Só especializadas", (int)LegendaryKindFilter.Specialized);
        _legendaryKind.AddItem("Só híbridas", (int)LegendaryKindFilter.Hybrid);
        _legendaryKind.ItemSelected += _ => Rebuild();
        box.AddChild(_legendaryKind);

        box.AddChild(new Control { CustomMinimumSize = new Vector2(0, 10) });
        var clear = new Button { Name = "ClearFilters", Text = "Limpar filtros", FocusMode = FocusModeEnum.None };
        clear.Pressed += ClearAll;
        box.AddChild(clear);
    }

    /// <summary>Unchecks everything (all visible).</summary>
    public void ClearAll()
    {
        _silent = true;
        foreach (var cb in _archetypes.Values.Concat<CheckBox>(_elements.Values).Concat(_levels.Values).Concat(_kinds.Values))
            cb.ButtonPressed = false;
        _legendaryKind.Select(0);
        _silent = false;
        Rebuild();
    }

    /// <summary>Checks or unchecks one archetype — used by the E2E driver.</summary>
    public void SetArchetype(Archetype archetype, bool on) => _archetypes[archetype].ButtonPressed = on;
    public void SetElement(Element element, bool on) => _elements[element].ButtonPressed = on;
    public void SetLevel(CardLevel level, bool on) => _levels[level].ButtonPressed = on;
    public void SetRecipeKind(FusionRecipeKind kind, bool on) => _kinds[kind].ButtonPressed = on;

    public void SetLegendaryKind(LegendaryKindFilter kind)
    {
        _legendaryKind.Select((int)kind);
        Rebuild();
    }

    private void Group<T>(VBoxContainer box, string title, IEnumerable<T> values,
        Dictionary<T, CheckBox> checks, Func<T, string> label) where T : notnull
    {
        box.AddChild(new Control { CustomMinimumSize = new Vector2(0, 6) });
        box.AddChild(Header(title, UITheme.FontSizeHud));
        foreach (var value in values)
        {
            var cb = new CheckBox { Name = $"{title}_{value}", Text = label(value), FocusMode = FocusModeEnum.None };
            cb.AddThemeFontSizeOverride("font_size", UITheme.FontSizeButton);
            cb.Toggled += _ => Rebuild();
            checks[value] = cb;
            box.AddChild(cb);
        }
    }

    private void Rebuild()
    {
        if (_silent) return;
        Filter = new AtlasFilter
        {
            Archetypes    = Checked(_archetypes),
            Elements      = Checked(_elements),
            Levels        = Checked(_levels),
            RecipeKinds   = Checked(_kinds),
            LegendaryKind = (LegendaryKindFilter)_legendaryKind.GetSelectedId(),
        };
        FilterChanged?.Invoke(Filter);
    }

    private static HashSet<T> Checked<T>(Dictionary<T, CheckBox> checks) where T : notnull =>
        checks.Where(kv => kv.Value.ButtonPressed).Select(kv => kv.Key).ToHashSet();

    private static Label Header(string text, int size)
    {
        var label = new Label { Text = text, MouseFilter = MouseFilterEnum.Ignore };
        label.AddThemeColorOverride("font_color", UITheme.TextPrimary);
        label.AddThemeFontSizeOverride("font_size", size);
        return label;
    }

    private static Label Hint(string text)
    {
        var label = new Label { Text = text, AutowrapMode = TextServer.AutowrapMode.WordSmart, MouseFilter = MouseFilterEnum.Ignore };
        label.AddThemeColorOverride("font_color", UITheme.TextMuted);
        label.AddThemeFontSizeOverride("font_size", UITheme.FontSizeStat);
        return label;
    }
}
