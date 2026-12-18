using Godot;
using CardGame.Core.Domain;

namespace CardGame.Godot.Components;

/// <summary>
/// One cell of the 5×4 board grid. Owns at most one CardView child.
/// Highlight states follow UI_DESIGN.md section 7.
/// </summary>
public partial class BoardCell : Panel
{
    private StyleBoxFlat _style = null!;
    private CardView? _cardView;

    /// <summary>Domain board position assigned by BoardCoordinates (DEC-UI-004).</summary>
    public BoardPosition? DomainPos { get; private set; }

    /// <summary>Current highlight state — read by SelectionController on cell click.</summary>
    public CellHighlight CurrentHighlight { get; private set; } = CellHighlight.None;

    [Signal]
    public delegate void CellClickedEventHandler(BoardCell cell);

    public override void _Ready()
    {
        _style = new StyleBoxFlat();
        _style.BgColor = UITheme.BgCard;
        _style.SetBorderWidthAll(1);
        _style.BorderColor = UITheme.BorderDefault;
        _style.SetCornerRadiusAll(2);
        AddThemeStyleboxOverride("panel", _style);

        CustomMinimumSize = new Vector2(UITheme.BoardCellW, UITheme.BoardCellH);

        MouseEntered += OnMouseEntered;
        MouseExited  += OnMouseExited;
    }

    public void SetDomainPos(BoardPosition pos) => DomainPos = pos;

    /// <summary>Places a CardView inside the cell, removing any previous one.</summary>
    public void PlaceCard(CardView cardView)
    {
        _cardView?.QueueFree();
        _cardView = cardView;
        AddChild(cardView);
        cardView.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        cardView.OffsetLeft   = 4;
        cardView.OffsetTop    = 4;
        cardView.OffsetRight  = -4;
        cardView.OffsetBottom = -4;
    }

    /// <summary>Puts the CardView back at rest (offsets, scale, z, opacity) after an animation (DEC-UI-012).</summary>
    public void ResetCardLayout()
    {
        if (_cardView is null) return;
        _cardView.OffsetLeft   = 4;
        _cardView.OffsetTop    = 4;
        _cardView.OffsetRight  = -4;
        _cardView.OffsetBottom = -4;
        _cardView.Scale    = Vector2.One;
        _cardView.ZIndex   = 0;
        _cardView.Modulate = new Color(_cardView.Modulate, 1f);
    }

    /// <summary>Removes and frees the current CardView, if any.</summary>
    public void ClearCard()
    {
        _cardView?.QueueFree();
        _cardView = null;
    }

    public CardView? GetCardView() => _cardView;

    /// <summary>Applies a highlight border state (DEC-UI-007).</summary>
    public void SetHighlight(CellHighlight state)
    {
        CurrentHighlight = state;
        (_style.BorderColor, var width) = state switch
        {
            CellHighlight.ValidDestination => (UITheme.BorderValid,    2),
            CellHighlight.EnemyTarget      => (UITheme.BorderEnemy,    2),
            CellHighlight.AttackPreview    => (UITheme.BorderEnemy,    1),
            CellHighlight.Selected         => (UITheme.BorderSelected, 2),
            CellHighlight.FusionMaterial   => (UITheme.BorderMaterial, 2),
            CellHighlight.PendingTarget    => (UITheme.TextPower,      2),
            _                              => (UITheme.BorderDefault,  1)
        };
        _style.SetBorderWidthAll(width);
        AddThemeStyleboxOverride("panel", _style);
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (@event is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true })
        {
            UI.InteractionTrace.Input("BoardCell",
                $"{Name} pos={UI.InteractionTrace.Pos(DomainPos)} highlight={CurrentHighlight} occupied={_cardView != null}");
            EmitSignal(SignalName.CellClicked, this);
        }
    }

    private void OnMouseEntered()
    {
        if (CurrentHighlight == CellHighlight.None)
        {
            _style.BorderColor = UITheme.BorderHover;
            _style.SetBorderWidthAll(2);
            AddThemeStyleboxOverride("panel", _style);
        }
    }

    private void OnMouseExited()
    {
        if (CurrentHighlight == CellHighlight.None)
        {
            _style.BorderColor = UITheme.BorderDefault;
            _style.SetBorderWidthAll(1);
            AddThemeStyleboxOverride("panel", _style);
        }
    }
}

/// <remarks>
/// EnemyTarget: clickable attack target (unit or, for a direct attack, the empty enemy front cell).
/// AttackPreview: informative only — targets of a unit that cannot attack now (stunned or already
/// attacked); clicking it never sends an attack.
/// </remarks>
public enum CellHighlight { None, ValidDestination, EnemyTarget, AttackPreview, Selected, FusionMaterial, PendingTarget }
