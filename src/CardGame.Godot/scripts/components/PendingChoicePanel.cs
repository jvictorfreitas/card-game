using Godot;
using CardGame.Core.Domain;
using CardGame.Godot.UI;

namespace CardGame.Godot.Components;

/// <summary>
/// Small floating panel shown when an ability requires target selection (DEC-ABL-003).
/// Purely informational — board cells handle clicks via SelectionController.
/// Uses MouseFilter.Ignore so clicks pass through to the board.
/// </summary>
public partial class PendingChoicePanel : Panel
{
    private Label  _instructionLabel = null!;
    private Label  _progressLabel    = null!;
    private Button _confirmButton    = null!;

    [Signal]
    public delegate void ConfirmRequestedEventHandler();

    public override void _Ready()
    {
        // This panel must not block board cell clicks
        MouseFilter = MouseFilterEnum.Ignore;

        var style = new StyleBoxFlat();
        style.BgColor = UITheme.BgPanel;
        style.SetBorderWidthAll(2);
        style.BorderColor = UITheme.TextPower;
        style.SetCornerRadiusAll(6);
        AddThemeStyleboxOverride("panel", style);

        var margin = new MarginContainer();
        margin.AddThemeConstantOverride("margin_left",   10);
        margin.AddThemeConstantOverride("margin_right",  10);
        margin.AddThemeConstantOverride("margin_top",    8);
        margin.AddThemeConstantOverride("margin_bottom", 8);
        margin.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        margin.MouseFilter = MouseFilterEnum.Ignore;
        AddChild(margin);

        var vbox = new VBoxContainer();
        vbox.AddThemeConstantOverride("separation", 6);
        vbox.MouseFilter = MouseFilterEnum.Ignore;
        margin.AddChild(vbox);

        var title = new Label { Text = "Escolha de Alvo" };
        title.AddThemeFontSizeOverride("font_size", UITheme.FontSizeHud);
        title.AddThemeColorOverride("font_color", UITheme.TextPower);
        title.MouseFilter = MouseFilterEnum.Ignore;
        vbox.AddChild(title);

        _instructionLabel = new Label();
        _instructionLabel.AddThemeFontSizeOverride("font_size", UITheme.FontSizeStat);
        _instructionLabel.AddThemeColorOverride("font_color", UITheme.TextPrimary);
        _instructionLabel.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _instructionLabel.MouseFilter  = MouseFilterEnum.Ignore;
        vbox.AddChild(_instructionLabel);

        _progressLabel = new Label();
        _progressLabel.AddThemeFontSizeOverride("font_size", UITheme.FontSizeStat);
        _progressLabel.AddThemeColorOverride("font_color", UITheme.TextSecondary);
        _progressLabel.MouseFilter = MouseFilterEnum.Ignore;
        vbox.AddChild(_progressLabel);

        _confirmButton = new Button { Text = "Confirmar Seleção" };
        _confirmButton.AddThemeFontSizeOverride("font_size", UITheme.FontSizeStat);
        _confirmButton.Disabled = true;
        _confirmButton.Pressed += () => EmitSignal(SignalName.ConfirmRequested);
        vbox.AddChild(_confirmButton);

        Visible = false;
    }

    public void Present(PendingChoice choice)
    {
        _instructionLabel.Text  = $"Selecione {choice.RequiredCount} alvo(s): {AbilityTexts.Name(choice.AbilityId)}";
        _progressLabel.Text     = $"0 / {choice.RequiredCount}";
        _confirmButton.Disabled = true;
        Show();
    }

    public void UpdateProgress(int selected, int required)
    {
        _progressLabel.Text     = $"{selected} / {required}";
        _confirmButton.Disabled = selected < required;
    }
}
