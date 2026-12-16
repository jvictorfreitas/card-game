using Godot;
using CardGame.Core.Domain;
using CardGame.Godot.UI;

namespace CardGame.Godot.Components;

/// <summary>
/// Visual representation of a card in any context (hand or board).
/// UI_DESIGN.md section 6 — states in section 7.
/// </summary>
public partial class CardView : PanelContainer
{
    private Label _nameLabel    = null!;
    private Label _levelLabel   = null!;
    private Label _powerLabel   = null!;
    private Label _factionLabel = null!;
    private Label _archLabel    = null!;
    private Label _abilityLabel = null!;
    private ColorRect _stunnedOverlay = null!;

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

    [Signal]
    public delegate void CardClickedEventHandler(CardView card);

    public override void _Ready()
    {
        _nameLabel    = GetNode<Label>("MarginContainer/VBoxContainer/NameLabel");
        _levelLabel   = GetNode<Label>("MarginContainer/VBoxContainer/LevelLabel");
        _powerLabel   = GetNode<Label>("MarginContainer/VBoxContainer/PowerLabel");
        _factionLabel = GetNode<Label>("MarginContainer/VBoxContainer/FactionLabel");
        _archLabel    = GetNode<Label>("MarginContainer/VBoxContainer/ArchLabel");
        _abilityLabel = GetNode<Label>("MarginContainer/VBoxContainer/AbilityLabel");
        _stunnedOverlay = GetNode<ColorRect>("StunnedOverlay");

        _panelStyle = new StyleBoxFlat();
        _panelStyle.BgColor = IsHandCard ? UITheme.BgCardHand : UITheme.BgCard;
        _panelStyle.SetBorderWidthAll(2);
        _panelStyle.BorderColor = UITheme.BorderDefault;
        _panelStyle.SetCornerRadiusAll(4);
        AddThemeStyleboxOverride("panel", _panelStyle);

        _nameLabel.AddThemeColorOverride("font_color", UITheme.TextPrimary);
        _levelLabel.AddThemeColorOverride("font_color", UITheme.TextSecondary);
        _powerLabel.AddThemeColorOverride("font_color", UITheme.TextPower);
        _factionLabel.AddThemeColorOverride("font_color", UITheme.TextSecondary);
        _archLabel.AddThemeColorOverride("font_color", UITheme.TextSecondary);
        _abilityLabel.AddThemeColorOverride("font_color", UITheme.TextMuted);

        MouseEntered += OnMouseEntered;
        MouseExited  += OnMouseExited;

        ApplyInputRouting();
    }

    /// <summary>
    /// F2 (KI-003…KI-006, interaction-audit S1): the BoardCell is the single input entry
    /// point for the board. A non-hand CardView (board, previews) must not consume clicks,
    /// otherwise BoardCell only receives clicks on its 4 px margin. Hand cards keep the
    /// default PanelContainer behavior (STOP) and emit CardClicked.
    /// </summary>
    private void ApplyInputRouting()
    {
        // Hand: root STOP receives the click whether children are PASS (default) or IGNORE.
        MouseFilter = _isHandCard ? MouseFilterEnum.Stop : MouseFilterEnum.Ignore;
        if (!_isHandCard)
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

        _nameLabel.Text = def.Name;
        _nameLabel.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        _nameLabel.ClipText = true;
        _powerLabel.Text   = instance.CurrentPower.ToString();
        _factionLabel.Text = def.Faction.ToString();
        _archLabel.Text    = string.Join("+", def.Archetypes.Take(2).Select(ArchetypeName));
        _abilityLabel.Text = AbilityNames.Get(def.AbilityId);

        _levelLabel.Text = def.Level.ToString();
        _levelLabel.AddThemeColorOverride("font_color", def.Level switch
        {
            CardLevel.Base      => UITheme.LevelBase,
            CardLevel.Advanced  => UITheme.LevelAdvanced,
            _                   => UITheme.LevelLegendary
        });

        // Faction border color
        _panelStyle.BorderColor = def.Faction == Faction.Order
            ? UITheme.FactionOrder
            : UITheme.FactionDestruction;
        AddThemeStyleboxOverride("panel", _panelStyle);

        // Stunned overlay (board cards only)
        _stunnedOverlay.Visible = !IsHandCard && instance.IsStunned;

        // Dim cards without any available action (board cards only)
        if (!IsHandCard)
            Modulate = (instance.CanMove || instance.CanAttack)
                ? Colors.White
                : new Color(0.55f, 0.55f, 0.55f, 1f);
    }

    /// <summary>Shows face-down representation (opponent hand).</summary>
    public void BindHidden()
    {
        Instance = null;
        _currentState = CardVisualState.Normal;
        _isHovered    = false;

        _nameLabel.Text    = "■ ■ ■ ■";
        _levelLabel.Text   = "?";
        _powerLabel.Text   = "—";
        _factionLabel.Text = "";
        _archLabel.Text    = "";
        _abilityLabel.Text = "";
        _stunnedOverlay.Visible = false;

        _panelStyle.BgColor     = UITheme.BgCardHand;
        _panelStyle.BorderColor = UITheme.BorderDefault;
        AddThemeStyleboxOverride("panel", _panelStyle);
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
            _ when Instance != null        => Instance.Definition.Faction == Faction.Order
                                                ? UITheme.FactionOrder
                                                : UITheme.FactionDestruction,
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
            _panelStyle.BorderColor = Instance?.Definition.Faction == Faction.Order
                ? UITheme.FactionOrder : UITheme.FactionDestruction;
            AddThemeStyleboxOverride("panel", _panelStyle);
        }
    }

    private static string ArchetypeName(Archetype arch) => arch switch
    {
        Archetype.Warrior => "Guerreiro",
        Archetype.Mage    => "Mago",
        Archetype.Dragon  => "Dragão",
        Archetype.Zombie  => "Zumbi",
        Archetype.Fairy   => "Fada",
        Archetype.Demon   => "Demônio",
        _                 => arch.ToString()
    };
}

public enum CardVisualState
{
    Normal, Hover, Selected, FusionMaterial, ValidTarget, EnemyTarget, NoAction
}
