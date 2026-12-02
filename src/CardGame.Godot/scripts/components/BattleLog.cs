using Godot;

namespace CardGame.Godot.Components;

/// <summary>
/// Scrollable battle log. Entries are appended via AddEntry.
/// Auto-scrolls to the latest entry. Maximum MaxEntries entries retained.
/// UI_DESIGN.md section 4.2 — BattleLog.
/// </summary>
public partial class BattleLog : Panel
{
    private ScrollContainer _scroll   = null!;
    private VBoxContainer   _entries  = null!;

    private const int MaxEntries = 60;

    public override void _Ready()
    {
        _scroll  = GetNode<ScrollContainer>("ScrollContainer");
        _entries = GetNode<VBoxContainer>("ScrollContainer/EntriesContainer");

        var style = new StyleBoxFlat();
        style.BgColor = UITheme.BgPanel;
        style.SetBorderWidthAll(1);
        style.BorderColor = UITheme.BorderDefault;
        AddThemeStyleboxOverride("panel", style);
    }

    /// <summary>Appends a text entry in the given color.</summary>
    public void AddEntry(string text, Color color)
    {
        // Prune old entries
        while (_entries.GetChildCount() >= MaxEntries)
            _entries.GetChild(0).QueueFree();

        var label = new Label();
        label.Text = text;
        label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        label.AddThemeColorOverride("font_color", color);
        label.AddThemeFontSizeOverride("font_size", UITheme.FontSizeLog);
        _entries.AddChild(label);

        // Scroll to bottom after the layout pass
        Callable.From(ScrollToBottom).CallDeferred();
    }

    private void ScrollToBottom() =>
        _scroll.ScrollVertical = (int)_scroll.GetVScrollBar().MaxValue;
}
