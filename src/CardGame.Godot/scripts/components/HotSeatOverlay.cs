using Godot;
using CardGame.Core.Domain;

namespace CardGame.Godot.Components;

/// <summary>
/// Full-screen overlay shown at the start of each turn to prevent the outgoing
/// player from seeing the new player's hand (DEC-UI-005).
/// Hides only after the new player confirms they are ready.
/// </summary>
public partial class HotSeatOverlay : Control
{
    private Label  _playerLabel = null!;
    private Button _readyButton = null!;
    private TextureRect _cardBack = null!;

    [Signal]
    public delegate void ReadyConfirmedEventHandler();

    public override void _Ready()
    {
        // Block all input below
        MouseFilter = MouseFilterEnum.Stop;

        var bg = new Panel();
        var bgStyle = new StyleBoxFlat();
        bgStyle.BgColor = new Color(0.04f, 0.04f, 0.07f, 0.92f);
        bg.AddThemeStyleboxOverride("panel", bgStyle);
        bg.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        bg.MouseFilter = MouseFilterEnum.Ignore;
        AddChild(bg);

        var center = new CenterContainer();
        center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        center.MouseFilter = MouseFilterEnum.Pass;
        AddChild(center);

        var vbox = new VBoxContainer();
        vbox.AddThemeConstantOverride("separation", 24);
        center.AddChild(vbox);

        // Card back of the incoming player's faction (issue #30)
        _cardBack = new TextureRect
        {
            ExpandMode  = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            CustomMinimumSize = new Vector2(160, 240),
            SizeFlagsHorizontal = SizeFlags.ShrinkCenter,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        vbox.AddChild(_cardBack);

        _playerLabel = new Label();
        _playerLabel.HorizontalAlignment = HorizontalAlignment.Center;
        _playerLabel.AddThemeFontSizeOverride("font_size", UITheme.FontSizeTitle + 8);
        _playerLabel.AddThemeColorOverride("font_color", UITheme.TextPrimary);
        vbox.AddChild(_playerLabel);

        var subLabel = new Label();
        subLabel.Text = "Passe o dispositivo para o jogador indicado.";
        subLabel.HorizontalAlignment = HorizontalAlignment.Center;
        subLabel.AddThemeFontSizeOverride("font_size", UITheme.FontSizeHud);
        subLabel.AddThemeColorOverride("font_color", UITheme.TextSecondary);
        vbox.AddChild(subLabel);

        _readyButton = new Button();
        _readyButton.Text = "Estou pronto";
        _readyButton.CustomMinimumSize = new Vector2(220, 52);
        _readyButton.SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
        _readyButton.AddThemeFontSizeOverride("font_size", UITheme.FontSizeButton);
        _readyButton.Pressed += OnReadyPressed;
        vbox.AddChild(_readyButton);

        Visible = false;
    }

    public void ShowForPlayer(PlayerId player, Faction faction)
    {
        _cardBack.Texture = UI.CardArt.CardBack(faction);
        _cardBack.Visible = _cardBack.Texture != null;
        _playerLabel.Text = player == PlayerId.Player1 ? "Vez do Jogador 1" : "Vez do Jogador 2";
        Show();
    }

    private void OnReadyPressed() => EmitSignal(SignalName.ReadyConfirmed);
}
