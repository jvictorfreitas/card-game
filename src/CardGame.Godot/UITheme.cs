using Godot;

namespace CardGame.Godot;

/// <summary>
/// Centralized Design Tokens (DEC-UI-001).
/// All colors, font sizes and dimensions referenced in component scripts come from here.
/// Token names mirror docs/UI_DESIGN.md section 2.
/// The corresponding Godot theme resource lives in res://themes/main_theme.tres.
/// </summary>
public static class UITheme
{
    // ── Background ────────────────────────────────────────────────────────────
    public static readonly Color BgDeep      = new("#0A0A12");
    public static readonly Color BgPanel     = new("#141420");
    public static readonly Color BgCard      = new("#1A1A2E");
    public static readonly Color BgCardHand  = new("#161624");

    // ── Borders ───────────────────────────────────────────────────────────────
    public static readonly Color BorderDefault  = new("#2A2A45");
    public static readonly Color BorderHover    = new("#6B8FCF");
    public static readonly Color BorderSelected = new("#4A6FA5");
    public static readonly Color BorderValid    = new("#2D6B4A");
    public static readonly Color BorderEnemy    = new("#6B2D2D");
    public static readonly Color BorderMaterial = new("#8B6B1A");

    // ── Text ──────────────────────────────────────────────────────────────────
    public static readonly Color TextPrimary   = new("#E8E8F0");
    public static readonly Color TextSecondary = new("#9898B8");
    public static readonly Color TextMuted     = new("#5A5A80");
    public static readonly Color TextPower     = new("#FFD980");
    public static readonly Color TextHpOk      = new("#80E0A0");
    public static readonly Color TextHpLow     = new("#E08060");

    // ── State overlays ────────────────────────────────────────────────────────
    public static readonly Color StateStunned = new("#5A4A6B");

    // ── Faction accents ───────────────────────────────────────────────────────
    public static readonly Color FactionOrder       = new("#C4A44A");
    public static readonly Color FactionDestruction = new("#8B3030");

    // ── Level indicators ──────────────────────────────────────────────────────
    public static readonly Color LevelBase      = new("#4A5A6B");
    public static readonly Color LevelAdvanced  = new("#7A6040");
    public static readonly Color LevelLegendary = new("#7A4A7A");

    // ── Level pips on the card art (brighter than the Level* text colors) ─────
    public static readonly Color PipBase      = new("#A8B8C8");
    public static readonly Color PipAdvanced  = new("#E0B060");
    public static readonly Color PipLegendary = new("#D890E8");

    // ── Element glow (DEC-UI-012) ─────────────────────────────────────────────
    public static readonly Color ElementFire  = new("#E0703A");
    public static readonly Color ElementWater = new("#3A8FE0");
    public static readonly Color ElementAir   = new("#A8D8C8");
    public static readonly Color ElementEarth = new("#8A6A3A");

    public static Color ElementColor(CardGame.Core.Domain.Element element) => element switch
    {
        CardGame.Core.Domain.Element.Fire  => ElementFire,
        CardGame.Core.Domain.Element.Water => ElementWater,
        CardGame.Core.Domain.Element.Air   => ElementAir,
        _                                  => ElementEarth,
    };

    // ── Battle Log entries ────────────────────────────────────────────────────
    public static readonly Color LogEvent   = new("#A0A0C8");
    public static readonly Color LogDamage  = new("#E07070");
    public static readonly Color LogHeal    = new("#70C090");
    public static readonly Color LogAbility = new("#A070D0");

    // ── Fusion Atlas (Etapa 09C) ──────────────────────────────────────────────
    public static readonly Color AtlasBackdrop        = new("#0A0A12E6");
    public static readonly Color AtlasGuide           = new("#9898B81A");   // rings and sector lines
    public static readonly Color AtlasSectorLabel     = new("#9898B8B0");
    public static readonly Color AtlasLinkAdvanced    = new("#E0B06026");   // far zoom, card → Advanced
    public static readonly Color AtlasLinkLegendary   = new("#D890E81C");   // far zoom, card → Legendary
    public static readonly Color AtlasEdge            = new("#9898B830");   // recipe edges, mid/close zoom
    public static readonly Color AtlasEdgeHighlight   = new("#E8E8F0D0");
    public static readonly Color AtlasRecipeBaseBase  = new("#E0B060");
    public static readonly Color AtlasRecipeAdvBase   = new("#6BC4B0");
    public static readonly Color AtlasRecipeAdvAdv    = new("#D890E8");
    public static readonly Color AtlasSelection       = new("#FFD980");
    public const float AtlasDimmedAlpha = 0.14f;

    public static Color AtlasRecipeColor(CardGame.Core.Atlas.FusionRecipeKind kind) => kind switch
    {
        CardGame.Core.Atlas.FusionRecipeKind.BaseBase     => AtlasRecipeBaseBase,
        CardGame.Core.Atlas.FusionRecipeKind.AdvancedBase => AtlasRecipeAdvBase,
        _                                                 => AtlasRecipeAdvAdv,
    };

    public static Color LevelPip(CardGame.Core.Domain.CardLevel level) => level switch
    {
        CardGame.Core.Domain.CardLevel.Base     => PipBase,
        CardGame.Core.Domain.CardLevel.Advanced => PipAdvanced,
        _                                       => PipLegendary,
    };

    // ── Size tokens (pixels at 1920×1080 reference) ───────────────────────────
    public const int CardWidthBoard  = 100;
    public const int CardHeightBoard = 140;
    public const int CardWidthHand   = 90;
    public const int CardHeightHand  = 126;
    public const int BoardCellW      = 112;
    public const int BoardCellH      = 152;
    public const int Gutter          = 8;
    public const int PanelPadding    = 12;

    // ── Font sizes ────────────────────────────────────────────────────────────
    public const int FontSizeTitle    = 24;
    public const int FontSizeHud      = 16;
    public const int FontSizeCardName = 14;
    public const int FontSizeStat     = 12;
    public const int FontSizeLog      = 11;
    public const int FontSizeButton   = 14;
}
