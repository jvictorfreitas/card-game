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
    private Button _fundirButton  = null!;
    private Button _surrenderButton = null!;
    private Label  _feedbackLabel = null!;

    [Signal]
    public delegate void CancelRequestedEventHandler();

    /// <summary>The active player asked to give up; GameScene asks for confirmation (DEC-GAM-001).</summary>
    [Signal]
    public delegate void SurrenderRequestedEventHandler();

    [Signal]
    public delegate void FusionRequestedEventHandler();

    public override void _Ready()
    {
        _endTurnButton = GetNode<Button>("MarginContainer/HBoxContainer/EndTurnButton");
        _cancelButton  = GetNode<Button>("MarginContainer/HBoxContainer/CancelButton");
        _fundirButton  = GetNode<Button>("MarginContainer/HBoxContainer/FundirButton");
        _feedbackLabel = GetNode<Label>("MarginContainer/HBoxContainer/FeedbackLabel");
        _surrenderButton = GetNode<Button>("MarginContainer/HBoxContainer/SurrenderButton");

        _endTurnButton.Pressed += OnEndTurnPressed;
        _cancelButton.Pressed  += OnCancelPressed;
        _fundirButton.Pressed  += OnFundirPressed;
        _surrenderButton.Pressed += OnSurrenderPressed;
        _surrenderButton.AddThemeFontSizeOverride("font_size", UITheme.FontSizeButton);

        // Style
        _endTurnButton.AddThemeFontSizeOverride("font_size", UITheme.FontSizeButton);
        _cancelButton.AddThemeFontSizeOverride("font_size", UITheme.FontSizeButton);
        _fundirButton.AddThemeFontSizeOverride("font_size", UITheme.FontSizeButton);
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
            ShowFeedback(UI.CommandMessages.ToPortuguese(result.Error), UITheme.TextHpLow);
    }

    private void OnCancelPressed()
    {
        ClearFeedback();
        EmitSignal(SignalName.CancelRequested);
    }

    private void OnFundirPressed()
    {
        ClearFeedback();
        EmitSignal(SignalName.FusionRequested);
    }

    private void OnSurrenderPressed()
    {
        ClearFeedback();
        EmitSignal(SignalName.SurrenderRequested);
    }
}
