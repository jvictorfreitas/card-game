using Godot;

namespace CardGame.Godot;

/// <summary>
/// Main menu controller (UI_DESIGN §4.1).
/// Provides "Iniciar Partida" and "Sair" actions.
/// Signal connections are defined in MainMenu.tscn.
/// </summary>
public partial class MainMenu : CanvasLayer
{
    public override void _Ready() =>
        GameScene.AddBackgroundArt(GetNode<Control>("Background"), "menu");   // issue #30

    // Called by the "pressed" signal of StartButton (connected in .tscn)
    private void _OnStartButtonPressed()
    {
        GameManager.Instance.ClearSubscriptions();
        GameManager.Instance.StartNewGame();
        GetTree().ChangeSceneToFile("res://scenes/GameScene.tscn");
    }

    // Called by the "pressed" signal of QuitButton (connected in .tscn)
    private void _OnQuitButtonPressed()
    {
        GetTree().Quit();
    }
}
