using CardGame.Core.Domain;

namespace CardGame.Godot.UI;

/// <summary>
/// UI interaction trace for the Godot ↔ Core layer: which component received each click and
/// how the selection state machine changed (origin: interaction audit 08C, step F1).
///
/// Since 2026-12-16 it writes into the per-match <see cref="PlaytestLog"/> (lines "INPUT" and
/// "MODO"), enabled under the same conditions; the separate interaction_trace.log is gone.
/// </summary>
public static class InteractionTrace
{
    public static bool Enabled => PlaytestLog.Enabled;

    /// <summary>Input receipt: which component actually received the click.</summary>
    public static void Input(string component, string detail) =>
        PlaytestLog.Line("INPUT", $"{component} {detail}");

    /// <summary>Selection mode transition.</summary>
    public static void Mode(string operation, string before, string after, string selection)
    {
        var changed = before == after ? "=" : "→";
        PlaytestLog.Line("MODO", $"{operation}: {before} {changed} {after} | {selection}");
    }

    public static string Id(Guid id) => id.ToString("N")[..8];

    public static string Pos(BoardPosition? pos) =>
        pos is { } p ? $"{(p.Player == PlayerId.Player1 ? "P1" : "P2")}[{p.Row},{p.Column}]" : "hand";
}
