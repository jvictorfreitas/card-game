using Godot;
using CardGame.Core.Domain;

namespace CardGame.Godot.Components;

/// <summary>
/// Full-screen overlay shown when the game ends (DEC-07F).
/// Displays the winner and a button to return to the main menu.
/// </summary>
public partial class GameEndPanel : Control
{
    private Label  _resultLabel = null!;
    private Button _menuButton  = null!;

    [Signal]
    public delegate void MainMenuRequestedEventHandler();

    public override void _Ready()
    {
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
        vbox.AddThemeConstantOverride("separation", 32);
        center.AddChild(vbox);

        _resultLabel = new Label();
        _resultLabel.HorizontalAlignment = HorizontalAlignment.Center;
        _resultLabel.AddThemeFontSizeOverride("font_size", 42);
        _resultLabel.AddThemeColorOverride("font_color", UITheme.TextPrimary);
        vbox.AddChild(_resultLabel);

        _menuButton = new Button { Text = "Voltar ao Menu" };
        _menuButton.CustomMinimumSize    = new Vector2(220, 56);
        _menuButton.SizeFlagsHorizontal  = SizeFlags.ShrinkCenter;
        _menuButton.AddThemeFontSizeOverride("font_size", UITheme.FontSizeButton);
        _menuButton.Pressed += OnMenuPressed;
        vbox.AddChild(_menuButton);

        Visible = false;
    }

    public void Present(GameResult result)
    {
        _resultLabel.Text = result switch
        {
            GameResult.Player1Wins => "Jogador 1 Venceu!",
            GameResult.Player2Wins => "Jogador 2 Venceu!",
            GameResult.Draw        => "Empate!",
            _                      => "Fim de Jogo"
        };
        Show();
    }

    private void OnMenuPressed() => EmitSignal(SignalName.MainMenuRequested);
}
