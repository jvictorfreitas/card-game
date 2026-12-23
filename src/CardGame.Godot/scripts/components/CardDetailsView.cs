using Godot;
using CardGame.Core.Domain;
using CardGame.Godot.UI;

namespace CardGame.Godot.Components;

/// <summary>
/// Card details content: illustration, name, level, faction, archetypes, elements, Power, ability
/// (name and what it does) and status. Shared by the side <see cref="CardDetailsPanel"/>
/// (UI_INTERACTIONS §2) and the <see cref="FusionPreview"/> (issue #39). All text in PT-BR.
/// </summary>
public partial class CardDetailsView : VBoxContainer
{
    /// <summary>
    /// Illustration area, in the 2:3 proportion of the card art (512×768). The whole picture is
    /// shown, never cropped (issue #40).
    /// </summary>
    public static readonly Vector2 ArtSize = new(200, 300);

    private readonly bool _showArt;
    private readonly bool _showStatus;

    private TextureRect _art = null!;
    private Label _nameLabel      = null!;
    private Label _levelLabel     = null!;
    private Label _factionLabel   = null!;
    private Label _archetypeLabel = null!;
    private Label _elementLabel   = null!;
    private Label _powerLabel     = null!;
    private Label _abilityLabel   = null!;
    private Label _effectLabel    = null!;
    private Label _statusLabel    = null!;

    /// <param name="showArt">Show the illustration (the fusion preview already shows the card).</param>
    /// <param name="showStatus">Show what the unit can do now (not meaningful for a preview).</param>
    public CardDetailsView(bool showArt = true, bool showStatus = true)
    {
        _showArt    = showArt;
        _showStatus = showStatus;
        Build();
    }

    // Godot needs a parameterless constructor to instantiate the type.
    public CardDetailsView() : this(true, true) { }

    private void Build()
    {
        AddThemeConstantOverride("separation", 5);
        MouseFilter = MouseFilterEnum.Ignore;

        // Illustration at the top (issue #30), whole card without cropping (issue #40)
        _art = new TextureRect
        {
            Name        = "Art",
            ExpandMode  = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            CustomMinimumSize   = ArtSize,
            SizeFlagsHorizontal = SizeFlags.ShrinkCenter,
            MouseFilter = MouseFilterEnum.Ignore,
            Visible     = _showArt,
        };
        AddChild(_art);

        _nameLabel      = AddLabel("Name",      UITheme.TextPrimary,   UITheme.FontSizeHud);
        _levelLabel     = AddLabel("Level",     UITheme.TextSecondary, UITheme.FontSizeStat);
        _factionLabel   = AddLabel("Faction",   UITheme.TextSecondary, UITheme.FontSizeStat);
        _archetypeLabel = AddLabel("Archetype", UITheme.TextSecondary, UITheme.FontSizeStat);
        _elementLabel   = AddLabel("Element",   UITheme.TextSecondary, UITheme.FontSizeStat);
        _powerLabel     = AddLabel("Power",     UITheme.TextPower,     UITheme.FontSizeHud);
        _abilityLabel   = AddLabel("Ability",   UITheme.TextPrimary,   UITheme.FontSizeStat);
        _effectLabel    = AddLabel("Effect",    UITheme.TextSecondary, UITheme.FontSizeStat);
        _statusLabel    = AddLabel("Status",    UITheme.TextMuted,     UITheme.FontSizeStat);
        _statusLabel.Visible = _showStatus;
    }

    public void Present(CardInstance card)
    {
        var def = card.Definition;

        _art.Texture         = _showArt ? CardArt.ForCard(def) : null;
        _nameLabel.Text      = def.Name;
        _levelLabel.Text     = $"Nível: {LevelName(def.Level)}";
        _factionLabel.Text   = $"Facção: {FactionName(def.Faction)}";
        _archetypeLabel.Text = $"Arquétipo: {string.Join("/", def.Archetypes.Select(ArchetypeName))}";
        _elementLabel.Text   = $"Elemento: {string.Join("/", def.Elements.Select(ElementName))}";
        _powerLabel.Text     = $"Poder: {card.CurrentPower}  (base {def.BasePower})";
        _abilityLabel.Text   = def.AbilityId != null ? $"Habilidade: {AbilityTexts.Name(def.AbilityId)}" : "";
        _effectLabel.Text    = AbilityTexts.Effect(card);
        _effectLabel.Visible = _effectLabel.Text != "";

        if (_showStatus)
        {
            var parts = new List<string>();
            if (card.IsStunned)   parts.Add("Atordoado");
            if (card.CanMove)     parts.Add("Pode Mover");
            if (card.CanAttack)   parts.Add("Pode Atacar");
            _statusLabel.Text = parts.Count > 0 ? string.Join(" · ", parts) : "Sem ações";
        }
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private Label AddLabel(string name, Color color, int fontSize)
    {
        var lbl = new Label { Name = name, MouseFilter = MouseFilterEnum.Ignore };
        lbl.AddThemeFontSizeOverride("font_size", fontSize);
        lbl.AddThemeColorOverride("font_color", color);
        lbl.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        AddChild(lbl);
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
