using Godot;
using CardGame.Core.Atlas;
using CardGame.Core.Domain;
using CardGame.Godot.UI;

namespace CardGame.Godot.Components;

/// <summary>
/// Right panel of the Fusion Atlas (Etapa 09C): the selected card (art, attributes, ability, the
/// recipes that produce it and the recipes that use it) or the selected recipe. Every card and
/// recipe listed is a link that selects it on the map. Read-only.
/// </summary>
public partial class AtlasSidePanel : PanelContainer
{
    private FusionAtlasGraph? _graph;
    private VBoxContainer _content = null!;
    private Label _title = null!;
    private Label _hint = null!;
    private CardDetailsView _details = null!;
    private VBoxContainer _lists = null!;

    /// <summary>A card name was clicked.</summary>
    public event Action<string>? CardLinkPressed;

    /// <summary>A recipe marker was clicked.</summary>
    public event Action<string>? RecipeLinkPressed;

    /// <summary>Text of the recipe rows shown, for the E2E checks.</summary>
    public IReadOnlyList<string> RowTexts => _rowTexts;

    /// <summary>Godot-visible copies for the E2E driver.</summary>
    public string[] RowTextArray => _rowTexts.ToArray();
    public string TitleText => _title.Text;
    private readonly List<string> _rowTexts = [];

    public override void _Ready()
    {
        var style = new StyleBoxFlat
        {
            BgColor = UITheme.BgPanel,
            BorderColor = UITheme.BorderDefault,
            BorderWidthLeft = 1,
            ContentMarginLeft = UITheme.PanelPadding, ContentMarginRight = UITheme.PanelPadding,
            ContentMarginTop = UITheme.PanelPadding,  ContentMarginBottom = UITheme.PanelPadding,
        };
        AddThemeStyleboxOverride("panel", style);

        var scroll = new ScrollContainer
        {
            Name = "Scroll",
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            SizeFlagsVertical = SizeFlags.ExpandFill,
        };
        AddChild(scroll);

        _content = new VBoxContainer { Name = "Content", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _content.AddThemeConstantOverride("separation", 8);
        scroll.AddChild(_content);

        _title = NewLabel("Title", UITheme.TextPrimary, UITheme.FontSizeTitle);
        _content.AddChild(_title);

        _hint = NewLabel("Hint", UITheme.TextSecondary, UITheme.FontSizeStat);
        _content.AddChild(_hint);

        _details = new CardDetailsView(showArt: true, showStatus: false) { Name = "Details" };
        _content.AddChild(_details);

        _lists = new VBoxContainer { Name = "Lists" };
        _lists.AddThemeConstantOverride("separation", 6);
        _content.AddChild(_lists);

        ShowNothing(0, 0);
    }

    public void SetGraph(FusionAtlasGraph graph) => _graph = graph;

    /// <summary>No selection: how to use the map and what is visible.</summary>
    public void ShowNothing(int visibleCards, int visibleRecipes)
    {
        ClearLists();
        _title.Text = "Receitas de fusão";
        _hint.Text =
            $"{visibleCards} cartas e {visibleRecipes} receitas visíveis.\n\n" +
            "Clique numa carta ou receita para ver os detalhes.\n" +
            "Roda do mouse: zoom · Arrastar: mover o mapa · Esc: limpar seleção.\n\n" +
            "◆ receita   ◇ receita com escolha do resultado\n" +
            "Bordas: cinza Base · dourada Avançada · lilás Lendária (dupla = híbrida).";
        _hint.Visible = true;
        _details.Visible = false;
    }

    public void ShowCard(CardNode card)
    {
        ClearLists();
        _title.Text = card.Name;
        var kind = CardTexts.LegendaryKindName(card.Definition);
        _hint.Text = kind == "" ? "" : $"Lendária {kind.ToLowerInvariant()}";
        _hint.Visible = _hint.Text != "";

        // A detached instance only feeds the shared details view; it belongs to no match.
        _details.Present(CardInstance.Create(card.Definition, PlayerId.Player1));
        _details.Visible = true;

        var producing = _graph!.RecipesProducing(card.Id);
        var usedIn    = _graph.RecipesUsing(card.Id);

        // The card itself is the result of every "produced by" row, so those rows list only the materials.
        AddSection($"Produzida por ({producing.Count})",
            producing.Count == 0 ? "Carta Base: não é produzida por fusão." : null, producing, showResult: false);
        AddSection($"Usada em ({usedIn.Count})",
            usedIn.Count == 0 ? "Lendárias não são materiais de fusão." : null, usedIn, showResult: true);
    }

    public void ShowRecipe(FusionRecipeNode recipe)
    {
        ClearLists();
        _title.Text = "Receita";
        var lines = new List<string> { $"Tipo: {CardTexts.RecipeKindName(recipe.Kind)}" };
        if (recipe.IsSameCard)
            lines.Add("Usa 2 cópias da mesma carta.");
        if (recipe.IsResultChoice)
            lines.Add("Escolha: os mesmos materiais também podem gerar a Avançada do outro arquétipo; o jogador escolhe na fusão.");
        _hint.Text = string.Join("\n", lines);
        _hint.Visible = true;

        AddSection("Ingredientes e resultado", null, [recipe], showResult: true);

        var result = _graph!.GetCard(recipe.ResultId)!;
        _details.Present(CardInstance.Create(result.Definition, PlayerId.Player1));
        _details.Visible = true;
        _content.MoveChild(_details, _content.GetChildCount() - 1);
    }

    // ── Rows ──────────────────────────────────────────────────────────────────

    private void AddSection(string header, string? emptyText, IReadOnlyList<FusionRecipeNode> recipes, bool showResult)
    {
        _lists.AddChild(new Control { CustomMinimumSize = new Vector2(0, 6) });
        _lists.AddChild(NewLabel("SectionHeader", UITheme.TextPrimary, UITheme.FontSizeHud, header));
        if (emptyText is not null)
            _lists.AddChild(NewLabel("Empty", UITheme.TextMuted, UITheme.FontSizeStat, emptyText));
        foreach (var r in recipes)
            _lists.AddChild(RecipeRow(r, showResult));
    }

    /// <summary>
    /// One recipe as a single rich-text line with links: "◆ A + B" (or "◆ A ×2") and, when
    /// <paramref name="showResult"/>, "→ R" on the next line. Card names select the card; the
    /// marker selects the recipe.
    /// </summary>
    private Control RecipeRow(FusionRecipeNode recipe, bool showResult)
    {
        var muted = UITheme.TextMuted.ToHtml(false);
        var marker = $"[color=#{UITheme.AtlasRecipeColor(recipe.Kind).ToHtml(false)}][url=recipe:{recipe.Id}]" +
                     $"{(recipe.IsResultChoice ? "◇" : "◆")}[/url][/color]";

        var text = $"{marker}  {CardLink(recipe.IngredientAId)}";
        text += recipe.IsSameCard
            ? $" [color=#{UITheme.TextPower.ToHtml(false)}][b]×2[/b][/color]"
            : $" [color=#{muted}]+[/color] {CardLink(recipe.IngredientBId)}";
        if (recipe.IsResultChoice)
            text += $" [color=#{muted}](escolha)[/color]";
        if (showResult)
            text += $"\n      [color=#{muted}]→[/color] {CardLink(recipe.ResultId)}";

        var row = new RichTextLabel
        {
            Name = "RecipeRow",
            BbcodeEnabled = true,
            FitContent = true,
            ScrollActive = false,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            MetaUnderlined = true,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            TooltipText = $"{CardTexts.RecipeKindName(recipe.Kind)} — clique num nome para ir à carta, ou em ◆ para ver a receita",
            Text = text,
        };
        row.AddThemeFontSizeOverride("normal_font_size", UITheme.FontSizeStat + 1);
        row.AddThemeFontSizeOverride("bold_font_size", UITheme.FontSizeStat + 1);
        row.MetaClicked += meta => ActivateLink(meta.AsString());

        _rowTexts.Add(RowText(recipe));
        return row;
    }

    /// <summary>Follows a link of a recipe row: "card:{id}" or "recipe:{id}". Public for the E2E driver.</summary>
    public void ActivateLink(string link)
    {
        if (link.StartsWith("card:", StringComparison.Ordinal))
            CardLinkPressed?.Invoke(link["card:".Length..]);
        else if (link.StartsWith("recipe:", StringComparison.Ordinal))
            RecipeLinkPressed?.Invoke(link["recipe:".Length..]);
    }

    private string RowText(FusionRecipeNode r)
    {
        string N(string id) => CardTexts.NameWithLevel(_graph!.GetCard(id)!.Definition);
        var ingredients = r.IsSameCard ? $"{N(r.IngredientAId)} ×2" : $"{N(r.IngredientAId)} + {N(r.IngredientBId)}";
        return $"{ingredients} → {N(r.ResultId)}{(r.IsResultChoice ? " (escolha)" : "")}";
    }

    /// <summary>Card name in its level colour, as a link to the card.</summary>
    private string CardLink(string cardId)
    {
        var def = _graph!.GetCard(cardId)!.Definition;
        return $"[url=card:{cardId}][color=#{UITheme.LevelPip(def.Level).ToHtml(false)}]{CardTexts.NameWithLevel(def)}[/color][/url]";
    }

    private void ClearLists()
    {
        _rowTexts.Clear();
        foreach (var child in _lists.GetChildren())
        {
            _lists.RemoveChild(child);
            child.QueueFree();
        }
        _content.MoveChild(_details, 2);
    }

    private static Label NewLabel(string name, Color color, int size, string text = "")
    {
        var label = new Label
        {
            Name = name,
            Text = text,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            MouseFilter = MouseFilterEnum.Ignore,
            VerticalAlignment = VerticalAlignment.Center,
        };
        label.AddThemeColorOverride("font_color", color);
        label.AddThemeFontSizeOverride("font_size", size);
        return label;
    }
}
