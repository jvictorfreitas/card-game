using Godot;
using CardGame.Core.Domain;

namespace CardGame.Godot.Components;

/// <summary>
/// Modal confirmation before the active player gives up the match (DEC-GAM-001).
/// Blocks input to the board while open; Confirm emits SurrenderConfirmed, Cancel only closes.
/// </summary>
public partial class SurrenderConfirmPanel : Control
{
    private Label _messageLabel = null!;

    [Signal]
    public delegate void SurrenderConfirmedEventHandler();

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;

        var bg = new Panel();
        var bgStyle = new StyleBoxFlat { BgColor = new Color(0.04f, 0.04f, 0.07f, 0.80f) };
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

        _messageLabel = new Label { HorizontalAlignment = HorizontalAlignment.Center };
        _messageLabel.AddThemeFontSizeOverride("font_size", 28);
        _messageLabel.AddThemeColorOverride("font_color", UITheme.TextPrimary);
        vbox.AddChild(_messageLabel);

        var buttons = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        buttons.AddThemeConstantOverride("separation", 24);
        vbox.AddChild(buttons);

        var confirm = new Button { Text = "Desistir", CustomMinimumSize = new Vector2(160, 48) };
        confirm.AddThemeFontSizeOverride("font_size", UITheme.FontSizeButton);
        confirm.Pressed += OnConfirmPressed;
        buttons.AddChild(confirm);

        var cancel = new Button { Text = "Voltar", CustomMinimumSize = new Vector2(160, 48) };
        cancel.AddThemeFontSizeOverride("font_size", UITheme.FontSizeButton);
        cancel.Pressed += Hide;
        buttons.AddChild(cancel);

        Visible = false;
    }

    public void Present(PlayerId player)
    {
        var label = player == PlayerId.Player1 ? "Jogador 1" : "Jogador 2";
        _messageLabel.Text = $"{label}, desistir da partida?\nVocê perderá a partida.";
        Show();
    }

    private void OnConfirmPressed()
    {
        Hide();
        EmitSignal(SignalName.SurrenderConfirmed);
    }
}
