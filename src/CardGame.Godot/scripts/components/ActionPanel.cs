using Godot;
using CardGame.Core.Commands;
using CardGame.Core.Domain;

namespace CardGame.Godot.Components;

/// <summary>
/// Bottom action bar with End Turn and Cancel buttons (UI_INTERACTIONS.md §7).
/// Emits CancelRequested so GameScene can delegate to SelectionController.
/// </summary>
public partial class ActionPanel : Panel
{
    private Button _endTurnButton = null!;
    private Button _cancelButton  = null!;
    private Label  _feedbackLabel = null!;

    [Signal]
    public delegate void CancelRequestedEventHandler();

    public override void _Ready()
    {
        _endTurnButton = GetNode<Button>("MarginContainer/HBoxContainer/EndTurnButton");
        _cancelButton  = GetNode<Button>("MarginContainer/HBoxContainer/CancelButton");
        _feedbackLabel = GetNode<Label>("MarginContainer/HBoxContainer/FeedbackLabel");

        _endTurnButton.Pressed += OnEndTurnPressed;
        _cancelButton.Pressed  += OnCancelPressed;

        // Style
        _endTurnButton.AddThemeFontSizeOverride("font_size", UITheme.FontSizeButton);
        _cancelButton.AddThemeFontSizeOverride("font_size", UITheme.FontSizeButton);
        _feedbackLabel.AddThemeFontSizeOverride("font_size", UITheme.FontSizeLog);
        _feedbackLabel.AddThemeColorOverride("font_color", UITheme.TextMuted);
    }

    /// <summary>Shows a transient feedback message (auto-cleared on next action).</summary>
    public void ShowFeedback(string message, Color color)
    {
        _feedbackLabel.Text = message;
        _feedbackLabel.AddThemeColorOverride("font_color", color);
    }

    public void ClearFeedback() => _feedbackLabel.Text = string.Empty;

    private void OnEndTurnPressed()
    {
        ClearFeedback();
        var result = GameManager.Instance.Send(
            new EndPhaseCommand(GameManager.Instance.State.CurrentPlayer));
        if (!result.IsSuccess)
            ShowFeedback(result.Error ?? "Não é possível encerrar o turno.", UITheme.TextHpLow);
    }

    private void OnCancelPressed()
    {
        ClearFeedback();
        EmitSignal(SignalName.CancelRequested);
    }
}
