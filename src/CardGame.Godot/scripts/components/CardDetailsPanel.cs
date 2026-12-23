using Godot;
using CardGame.Core.Domain;
using CardGame.Godot.UI;

namespace CardGame.Godot.Components;

/// <summary>
/// Floating panel showing full details of the selected card (UI_INTERACTIONS.md §2).
/// Shown when a hand card or board unit is selected; hidden on deselect.
/// All text in PT-BR.
/// </summary>
public partial class CardDetailsPanel : Panel
{
    /// <summary>
    /// Illustration area, in the 2:3 proportion of the card art (512×768). The whole picture is
    /// shown, never cropped (issue #40).
    /// </summary>
    public static readonly Vector2 ArtSize = new(200, 300);

    private Label _nameLabel      = null!;
    private Label _levelLabel     = null!;
    private Label _factionLabel   = null!;
    private Label _archetypeLabel = null!;
    private Label _elementLabel   = null!;
    private Label _powerLabel     = null!;
    private Label _abilityLabel   = null!;
    private Label _statusLabel    = null!;
    private TextureRect _art      = null!;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;

        var style = new StyleBoxFlat();
        style.BgColor = new Color(UITheme.BgPanel.R, UITheme.BgPanel.G, UITheme.BgPanel.B, 0.93f);
        style.SetBorderWidthAll(1);
        style.BorderColor = UITheme.BorderDefault;
        style.SetCornerRadiusAll(4);
        AddThemeStyleboxOverride("panel", style);

        var margin = new MarginContainer();
        margin.AddThemeConstantOverride("margin_left",   10);
        margin.AddThemeConstantOverride("margin_right",  10);
        margin.AddThemeConstantOverride("margin_top",    8);
        margin.AddThemeConstantOverride("margin_bottom", 8);
        margin.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        margin.MouseFilter = MouseFilterEnum.Ignore;
        AddChild(margin);

        var vbox = new VBoxContainer();
        vbox.AddThemeConstantOverride("separation", 5);
        vbox.MouseFilter = MouseFilterEnum.Ignore;
        margin.AddChild(vbox);

        // Illustration at the top (issue #30), whole card without cropping (issue #40)
        _art = new TextureRect
        {
            Name        = "Art",
            ExpandMode  = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            CustomMinimumSize   = ArtSize,
            SizeFlagsHorizontal = SizeFlags.ShrinkCenter,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        vbox.AddChild(_art);

        _nameLabel      = MakeLabel(UITheme.TextPrimary,   UITheme.FontSizeHud);
        _levelLabel     = MakeLabel(UITheme.TextSecondary, UITheme.FontSizeStat);
        _factionLabel   = MakeLabel(UITheme.TextSecondary, UITheme.FontSizeStat);
        _archetypeLabel = MakeLabel(UITheme.TextSecondary, UITheme.FontSizeStat);
        _elementLabel   = MakeLabel(UITheme.TextSecondary, UITheme.FontSizeStat);
        _powerLabel     = MakeLabel(UITheme.TextPower,     UITheme.FontSizeHud);
        _abilityLabel   = MakeLabel(UITheme.TextPrimary,   UITheme.FontSizeStat);
        _statusLabel    = MakeLabel(UITheme.TextMuted,     UITheme.FontSizeStat);

        _abilityLabel.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _statusLabel.AutowrapMode  = TextServer.AutowrapMode.WordSmart;

        foreach (var lbl in new[] { _nameLabel, _levelLabel, _factionLabel, _archetypeLabel,
                                    _elementLabel, _powerLabel, _abilityLabel, _statusLabel })
        {
            lbl.MouseFilter = MouseFilterEnum.Ignore;
            vbox.AddChild(lbl);
        }

        Visible = false;
    }

    public void Present(CardInstance card)
    {
        var def = card.Definition;

        _art.Texture         = CardArt.ForCard(def);
        _nameLabel.Text      = def.Name;
        _levelLabel.Text     = $"Nível: {LevelName(def.Level)}";
        _factionLabel.Text   = $"Facção: {FactionName(def.Faction)}";
        _archetypeLabel.Text = $"Arquétipo: {string.Join("/", def.Archetypes.Select(ArchetypeName))}";
        _elementLabel.Text   = $"Elemento: {string.Join("/", def.Elements.Select(ElementName))}";
        _powerLabel.Text     = $"Poder: {card.CurrentPower}  (base {def.BasePower})";
        _abilityLabel.Text   = def.AbilityId != null ? $"Habilidade: {AbilityNames.Get(def.AbilityId)}" : "";

        var parts = new System.Collections.Generic.List<string>();
        if (card.IsStunned)   parts.Add("Atordoado");
        if (card.CanMove)     parts.Add("Pode Mover");
        if (card.CanAttack)   parts.Add("Pode Atacar");
        _statusLabel.Text = parts.Count > 0 ? string.Join(" · ", parts) : "Sem ações";

        Show();
    }

    public void Clear() => Hide();

    // ── Helpers ───────────────────────────────────────────────────────────────

    private static Label MakeLabel(Color color, int fontSize)
    {
        var lbl = new Label();
        lbl.AddThemeFontSizeOverride("font_size", fontSize);
        lbl.AddThemeColorOverride("font_color", color);
        return lbl;
    }

    private static string LevelName(CardLevel level) => level switch
    {
        CardLevel.Base      => "Base",
        CardLevel.Advanced  => "Avançada",
        CardLevel.Legendary => "Lendária",
        _                   => level.ToString(),
    };

    private static string FactionName(Faction faction) => faction switch
    {
        Faction.Order       => "Ordem",
        Faction.Destruction => "Destruição",
        _                   => faction.ToString(),
    };

    private static string ArchetypeName(Archetype a) => a switch
    {
        Archetype.Warrior => "Guerreiro",
        Archetype.Mage    => "Mago",
        Archetype.Dragon  => "Dragão",
        Archetype.Zombie  => "Zumbi",
        Archetype.Fairy   => "Fada",
        Archetype.Demon   => "Demônio",
        _                 => a.ToString(),
    };

    private static string ElementName(Element e) => e switch
    {
        Element.Water => "Água",
        Element.Earth => "Terra",
        Element.Fire  => "Fogo",
        Element.Air   => "Ar",
        _             => e.ToString(),
    };
}
