using Godot;
using CardGame.Core.Domain;

namespace CardGame.Godot.Components;

/// <summary>
/// Displays one player's HP, name, and status.
/// When isOpponent=true shows only hand count; when false shows SummonOrFuse availability.
/// UI_DESIGN.md section 4.2 — PlayerHUD and OpponentHUD.
/// </summary>
public partial class PlayerHUD : Panel
{
    private Label _nameLabel   = null!;
    private Label _hpLabel     = null!;
    private Label _deckLabel   = null!;
    private Label _handLabel   = null!;
    private Label _actionLabel = null!;
    private TextureRect _deckBack = null!;

    public override void _Ready()
    {
        _nameLabel   = GetNode<Label>("MarginContainer/HBoxContainer/NameLabel");
        _hpLabel     = GetNode<Label>("MarginContainer/HBoxContainer/HpLabel");
        _deckLabel   = GetNode<Label>("MarginContainer/HBoxContainer/DeckLabel");
        _handLabel   = GetNode<Label>("MarginContainer/HBoxContainer/HandLabel");
        _actionLabel = GetNode<Label>("MarginContainer/HBoxContainer/ActionLabel");

        // Face-down card next to the deck count, with the player's faction back (issue #30)
        _deckBack = new TextureRect
        {
            ExpandMode  = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            CustomMinimumSize = new Vector2(30, 44),
            SizeFlagsVertical = SizeFlags.ShrinkCenter,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        _deckLabel.AddSibling(_deckBack);
        _deckLabel.GetParent().MoveChild(_deckBack, _deckLabel.GetIndex());

        var style = new StyleBoxFlat();
        style.BgColor = UITheme.BgPanel;
        style.SetBorderWidthAll(1);
        style.BorderColor = UITheme.BorderDefault;
        AddThemeStyleboxOverride("panel", style);

        foreach (var l in new[] { _nameLabel, _hpLabel, _deckLabel, _handLabel, _actionLabel })
        {
            l.AddThemeColorOverride("font_color", UITheme.TextPrimary);
            l.AddThemeFontSizeOverride("font_size", UITheme.FontSizeHud);
        }
    }

    /// <summary>Screen rect of the face-down deck card (draw animation start).</summary>
    public Rect2 DeckRect => _deckBack.GetGlobalRect();

    /// <summary>Screen center of the HP text (damage number position).</summary>
    public Vector2 HpCenter => _hpLabel.GetGlobalRect().GetCenter();

    /// <summary>Screen center of the hand count (opponent discard animation position).</summary>
    public Vector2 HandCenter => _handLabel.GetGlobalRect().GetCenter();

    /// <summary>Refreshes the HUD from the current PlayerState.</summary>
    public void Refresh(PlayerState player, bool isOpponent)
    {
        _nameLabel.Text = player.Id == PlayerId.Player1 ? "Jogador 1" : "Jogador 2";

        float ratio = (float)player.LifePoints / PlayerState.StartingLifePoints;
        _hpLabel.Text = $"HP: {player.LifePoints}/{PlayerState.StartingLifePoints}";
        _hpLabel.AddThemeColorOverride("font_color",
            ratio >= 0.5f ? UITheme.TextHpOk : UITheme.TextHpLow);

        // Cards left in the deck — public count for both players (UI_DESIGN §4.2)
        int deck = player.Deck.Count;
        _deckBack.Texture = UI.CardArt.CardBack(UI.CardArt.FactionOf(player));
        _deckBack.Visible = deck > 0;
        _deckLabel.Text = $"Deck: {deck} {(deck == 1 ? "carta" : "cartas")}";

        if (isOpponent)
        {
            // DEC-UI-005: opponent hand count only, no details
            _handLabel.Text   = $"Mão: {player.Hand.Count}";
            _actionLabel.Text = "";
        }
        else
        {
            _handLabel.Text   = "";
            _actionLabel.Text = player.SummonOrFuseActionAvailable
                ? "Invocar ✓"
                : "Invocar ✗";
            _actionLabel.AddThemeColorOverride("font_color",
                player.SummonOrFuseActionAvailable ? UITheme.TextHpOk : UITheme.TextMuted);
        }
    }
}
