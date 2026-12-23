using Godot;
using CardGame.Core.Domain;
using CardGame.Godot.UI;

namespace CardGame.Godot.Components;

/// <summary>
/// Floating panel showing full details of the selected card (UI_INTERACTIONS.md §2).
/// Shown when a hand card or board unit is selected; hidden on deselect.
/// The content (art, attributes, ability name and effect) is a shared <see cref="CardDetailsView"/>.
/// </summary>
public partial class CardDetailsPanel : Panel
{
    /// <summary>Illustration area of the panel (issue #40).</summary>
    public static Vector2 ArtSize => CardDetailsView.ArtSize;

    private CardDetailsView _view = null!;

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

        _view = new CardDetailsView(showArt: true, showStatus: true);
        margin.AddChild(_view);

        Visible = false;
    }

    public void Present(CardInstance card)
    {
        _view.Present(card);
        Show();
    }

    public void Clear() => Hide();
}
