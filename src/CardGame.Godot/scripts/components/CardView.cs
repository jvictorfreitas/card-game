using Godot;
using CardGame.Core.Domain;
using CardGame.Godot.UI;

namespace CardGame.Godot.Components;

/// <summary>
/// Visual representation of a card in any context (hand or board).
/// UI_DESIGN.md section 6 — states in section 7. Art layout (issue #30, DEC-UI-001 revised):
/// illustration filling the card, faction-colored frame, level pips (1/2/3), element glow at the
/// bottom (two halves for two elements) and the Power in a badge. Texts live in CardDetailsPanel.
/// Nodes are built in code; "PowerLabel" and "StunnedOverlay" keep their names (E2E reads them).
/// </summary>
public partial class CardView : PanelContainer
{
    private TextureRect   _art         = null!;
    private TextureRect   _back        = null!;
    private HBoxContainer _glow        = null!;
    private HBoxContainer _pips        = null!;
    private Panel         _powerBadge  = null!;
    private Label         _powerLabel  = null!;
    private ColorRect     _stunnedOverlay = null!;
    private TextureRect   _stunRing    = null!;   // Phase 4 (issue #36): rotates while stunned

    private StyleBoxFlat _panelStyle = null!;

    private CardVisualState _currentState = CardVisualState.Normal;
    private bool _isHovered = false;

    public CardInstance? Instance { get; private set; }

    /// <summary>True when the card is in the hand area (uses hand sizes, no state overlay).
    /// Also defines input routing: only hand cards receive clicks (see ApplyInputRouting).</summary>
    public bool IsHandCard
    {
        get => _isHandCard;
        set
        {
            _isHandCard = value;
            if (IsNodeReady()) ApplyInputRouting();
        }
    }
    private bool _isHandCard;

    /// <summary>Name of the art file shown (e.g. "legend_mage_zombie"); empty when hidden. Read by E2E.</summary>
    public string ArtName { get; private set; } = "";

    /// <summary>Power currently drawn on the badge (the value before a pending re-render; used for damage numbers).</summary>
    public int ShownPower { get; private set; }

    [Signal]
    public delegate void CardClickedEventHandler(CardView card);

    public override void _Ready()
    {
        _panelStyle = new StyleBoxFlat();
        _panelStyle.BgColor = IsHandCard ? UITheme.BgCardHand : UITheme.BgCard;
        _panelStyle.SetBorderWidthAll(3);
        _panelStyle.BorderColor = UITheme.BorderDefault;
        _panelStyle.SetCornerRadiusAll(6);
        AddThemeStyleboxOverride("panel", _panelStyle);

        // Content area inside the frame; clips the art to the card
        var content = new Control { ClipContents = true };
        AddChild(content);

        _art = FullRectTexture();
        content.AddChild(_art);

        // Element glow: bottom 45% of the card, one gradient per element
        _glow = new HBoxContainer();
        _glow.AddThemeConstantOverride("separation", 0);
        _glow.SetAnchorsPreset(LayoutPreset.FullRect);
        _glow.AnchorTop = 0.55f;
        content.AddChild(_glow);

        // Level pips, top-left
        _pips = new HBoxContainer { Position = new Vector2(4, 4) };
        _pips.AddThemeConstantOverride("separation", 3);
        content.AddChild(_pips);

        // Power badge, bottom-right
        _powerBadge = new Panel { CustomMinimumSize = new Vector2(30, 30) };
        _powerBadge.SetAnchorsPreset(LayoutPreset.BottomRight);
        _powerBadge.OffsetLeft = -32; _powerBadge.OffsetTop = -32;
        _powerBadge.OffsetRight = -2; _powerBadge.OffsetBottom = -2;
        var badgeStyle = new StyleBoxFlat { BgColor = new Color(UITheme.BgDeep, 0.88f) };
        badgeStyle.SetCornerRadiusAll(15);
        badgeStyle.SetBorderWidthAll(2);
        badgeStyle.BorderColor = UITheme.TextPower;
        _powerBadge.AddThemeStyleboxOverride("panel", badgeStyle);
        content.AddChild(_powerBadge);

        _powerLabel = new Label
        {
            Name = "PowerLabel",
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment   = VerticalAlignment.Center,
        };
        _powerLabel.SetAnchorsPreset(LayoutPreset.FullRect);
        _powerLabel.AddThemeFontSizeOverride("font_size", 17);
        _powerLabel.AddThemeColorOverride("font_color", UITheme.TextPower);
        _powerLabel.AddThemeColorOverride("font_outline_color", Colors.Black);
        _powerLabel.AddThemeConstantOverride("outline_size", 4);
        _powerBadge.AddChild(_powerLabel);

        _back = FullRectTexture();
        _back.Visible = false;
        content.AddChild(_back);

        _stunnedOverlay = new ColorRect { Name = "StunnedOverlay", Color = new Color(UITheme.StateStunned, 0.65f), Visible = false };
        _stunnedOverlay.SetAnchorsPreset(LayoutPreset.FullRect);
        content.AddChild(_stunnedOverlay);

        // Phase 4 (issue #36): stun ring spinning over the card while it is stunned (content is not a container)
        _stunRing = new TextureRect
        {
            Name        = "StunRing",
            Texture     = CardArt.Effect("stun"),
            ExpandMode  = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            Modulate    = new Color("#C8A0FF", 0.8f),
            Material    = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add },
            Visible     = false,
        };
        content.AddChild(_stunRing);
        SetProcess(false);

        MouseEntered += OnMouseEntered;
        MouseExited  += OnMouseExited;

        ApplyInputRouting();
    }

    private static TextureRect FullRectTexture()
    {
        var rect = new TextureRect
        {
            ExpandMode  = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
        };
        rect.SetAnchorsPreset(LayoutPreset.FullRect);
        return rect;
    }

    /// <summary>
    /// F2 (KI-003…KI-006, interaction-audit S1): the BoardCell is the single input entry
    /// point for the board. A non-hand CardView (board, previews) must not consume clicks,
    /// otherwise BoardCell only receives clicks on its 4 px margin. Hand cards keep the
    /// default PanelContainer behavior (STOP) and emit CardClicked.
    /// </summary>
    private void ApplyInputRouting()
    {
        MouseFilter = _isHandCard ? MouseFilterEnum.Stop : MouseFilterEnum.Ignore;
        // Children never take clicks: the root (hand) or the BoardCell (board) handles them.
        SetSubtreeMouseFilterIgnore(this);
    }

    private static void SetSubtreeMouseFilterIgnore(Node node)
    {
        foreach (var child in node.GetChildren())
        {
            if (child is Control control)
                control.MouseFilter = MouseFilterEnum.Ignore;
            SetSubtreeMouseFilterIgnore(child);
        }
    }

    /// <summary>Binds a revealed card instance (hand or board).</summary>
    public void Bind(CardInstance instance)
    {
        Instance = instance;
        _currentState = CardVisualState.Normal;
        _isHovered    = false;

        var def = instance.Definition;

        ArtName = CardArt.ArtName(def);
        _art.Texture = CardArt.ForCard(def);
        _art.Visible = true;
        _back.Visible = false;
        _powerBadge.Visible = true;

        // Power: lower than base (damage/debuff) in red, higher (buff) in green
        ShownPower = instance.CurrentPower;
        _powerLabel.Text = instance.CurrentPower.ToString();
        _powerLabel.AddThemeColorOverride("font_color",
            instance.CurrentPower < def.BasePower ? UITheme.TextHpLow
            : instance.CurrentPower > def.BasePower ? UITheme.TextHpOk
            : UITheme.TextPower);

        BuildPips(def.Level);
        BuildGlow(def.Elements);

        _panelStyle.BorderColor = FactionColor(def.Faction);
        AddThemeStyleboxOverride("panel", _panelStyle);

        // Stunned overlay (board cards only)
        _stunnedOverlay.Visible = !IsHandCard && instance.IsStunned;
        SetStunRing(!IsHandCard && instance.IsStunned);

        // Dim cards without any available action (board cards only)
        if (!IsHandCard)
            Modulate = (instance.CanMove || instance.CanAttack)
                ? Colors.White
                : new Color(0.55f, 0.55f, 0.55f, 1f);

        ApplyInputRouting();
    }

    /// <summary>Shows the face-down card back of a faction (deck, opponent hand).</summary>
    public void BindHidden(Faction faction)
    {
        Instance = null;
        ArtName  = "";
        _currentState = CardVisualState.Normal;
        _isHovered    = false;

        _back.Texture = CardArt.CardBack(faction);
        _back.Visible = true;
        _art.Visible  = false;
        _powerBadge.Visible = false;
        ClearChildren(_pips);
        ClearChildren(_glow);
        _stunnedOverlay.Visible = false;
        SetStunRing(false);

        _panelStyle.BgColor     = UITheme.BgCardHand;
        _panelStyle.BorderColor = UITheme.BorderDefault;
        AddThemeStyleboxOverride("panel", _panelStyle);
    }

/// <summary>True while the stun ring is shown (read by E2E).</summary>
    public bool StunRingVisible => _stunRing.Visible;

    private void SetStunRing(bool on)
    {
        _stunRing.Visible = on;
        SetProcess(on);
    }

    public override void _Process(double delta)
    {
        var area = _stunRing.GetParent<Control>().Size;
        float side = Math.Min(area.X, area.Y) * 0.9f;
        _stunRing.Size        = new Vector2(side, side);
        _stunRing.Position    = (area - _stunRing.Size) / 2;
        _stunRing.PivotOffset = _stunRing.Size / 2;
        _stunRing.Rotation   += (float)delta * 1.6f;
    }

    private void BuildPips(CardLevel level)
    {
        ClearChildren(_pips);
        var (count, color) = level switch
        {
            CardLevel.Base     => (1, UITheme.PipBase),
            CardLevel.Advanced => (2, UITheme.PipAdvanced),
            _                  => (3, UITheme.PipLegendary),
        };
        for (int i = 0; i < count; i++)
        {
            var pip = new Panel { CustomMinimumSize = new Vector2(9, 9) };
            var style = new StyleBoxFlat { BgColor = color };
            style.SetCornerRadiusAll(5);   // round pip (containers reset rotation, so no diamond)
            style.SetBorderWidthAll(1);
            style.BorderColor = Colors.Black;
            pip.AddThemeStyleboxOverride("panel", style);
            _pips.AddChild(pip);
        }
    }

    private void BuildGlow(IReadOnlyList<Element> elements)
    {
        ClearChildren(_glow);
        foreach (var element in elements.Distinct())
        {
            var gradient = new Gradient();
            gradient.SetColor(0, new Color(UITheme.ElementColor(element), 0f));
            gradient.SetColor(1, new Color(UITheme.ElementColor(element), 0.75f));
            var texture = new GradientTexture2D
            {
                Gradient = gradient,
                FillFrom = new Vector2(0, 0),
                FillTo   = new Vector2(0, 1),
                Width = 8, Height = 64,
            };
            var rect = new TextureRect
            {
                Texture = texture,
                ExpandMode  = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.Scale,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                SizeFlagsVertical   = SizeFlags.ExpandFill,
            };
            _glow.AddChild(rect);
        }
    }

    private static void ClearChildren(Node node)
    {
        foreach (var child in node.GetChildren())
        {
            node.RemoveChild(child);
            child.QueueFree();
        }
    }

    /// <summary>Applies the visual state (selected, valid target, enemy, etc.).</summary>
    public void SetVisualState(CardVisualState state)
    {
        _currentState = state;
        _panelStyle.BorderColor = state switch
        {
            CardVisualState.Selected       => UITheme.BorderSelected,
            CardVisualState.FusionMaterial => UITheme.BorderMaterial,
            CardVisualState.ValidTarget    => UITheme.BorderValid,
            CardVisualState.EnemyTarget    => UITheme.BorderEnemy,
            _ when Instance != null        => FactionColor(Instance.Definition.Faction),
            _                              => UITheme.BorderDefault
        };
        if (_isHovered && state == CardVisualState.Normal)
            _panelStyle.BorderColor = UITheme.BorderHover;
        AddThemeStyleboxOverride("panel", _panelStyle);
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (@event is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true })
        {
            InteractionTrace.Input("CardView",
                $"{(IsHandCard ? "hand" : "board")} card={(Instance is null ? "hidden" : InteractionTrace.Id(Instance.InstanceId))}");
            EmitSignal(SignalName.CardClicked, this);
        }
    }

    private void OnMouseEntered()
    {
        _isHovered = true;
        if (_currentState == CardVisualState.Normal)
        {
            _panelStyle.BorderColor = UITheme.BorderHover;
            AddThemeStyleboxOverride("panel", _panelStyle);
        }
    }

    private void OnMouseExited()
    {
        _isHovered = false;
        if (_currentState == CardVisualState.Normal)
        {
            _panelStyle.BorderColor = Instance is null
                ? UITheme.BorderDefault
                : FactionColor(Instance.Definition.Faction);
            AddThemeStyleboxOverride("panel", _panelStyle);
        }
    }

    private static Color FactionColor(Faction faction) =>
        faction == Faction.Order ? UITheme.FactionOrder : UITheme.FactionDestruction;
}

public enum CardVisualState
{
    Normal, Hover, Selected, FusionMaterial, ValidTarget, EnemyTarget, NoAction
}
