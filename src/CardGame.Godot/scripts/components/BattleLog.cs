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
        // Prune old entries. KI-013: QueueFree is deferred to the end of the frame, so the child
        // must be detached first — otherwise the count never drops and this loop never ends.
        while (_entries.GetChildCount() >= MaxEntries)
        {
            var oldest = _entries.GetChild(0);
            _entries.RemoveChild(oldest);
            oldest.QueueFree();
        }

        var label = new Label();
        label.Text = text;
        label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        label.AddThemeColorOverride("font_color", color);
        label.AddThemeFontSizeOverride("font_size", UITheme.FontSizeLog);
        _entries.AddChild(label);

        // Scroll to bottom after the layout pass
        Callable.From(ScrollToBottom).CallDeferred();
    }

    /// <summary>Number of entries currently shown (E2E regression for KI-013).</summary>
    public int EntryCount => _entries.GetChildCount();

    private void ScrollToBottom() =>
        _scroll.ScrollVertical = (int)_scroll.GetVScrollBar().MaxValue;
}
