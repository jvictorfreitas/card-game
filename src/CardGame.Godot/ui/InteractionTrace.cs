using Godot;
using CardGame.Core.Commands;
using CardGame.Core.Domain;
using CardGame.Core.Events;

namespace CardGame.Godot.UI;

/// <summary>
/// TEMPORARY diagnostic instrumentation for the Godot ↔ Core interaction layer
/// (reports/playtests/interaction-audit.md §5, step F1).
///
/// Enabled only in debug builds AND when one of these is present:
///   - command-line user argument  --trace-interaction   (e.g. godot --path . -- --trace-interaction)
///   - environment variable        CARDGAME_TRACE_INTERACTION=1
///
/// Output: Godot console (GD.Print) and user://logs/interaction_trace.log.
/// Never rendered in the player-facing UI.
///
/// Privacy: hand cards are identified only by a short instance id; no card names
/// or definitions from any hand are logged. Board state is public information.
///
/// Remove in a single commit once the audit findings are validated.
/// </summary>
public static class InteractionTrace
{
    private const string LogPath = "user://logs/interaction_trace.log";

    public static bool Enabled { get; } = ComputeEnabled();

    private static bool ComputeEnabled()
    {
        if (!OS.IsDebugBuild()) return false;
        if (OS.GetCmdlineUserArgs().Contains("--trace-interaction")) return true;
        if (OS.GetCmdlineArgs().Contains("--trace-interaction")) return true;
        return System.Environment.GetEnvironmentVariable("CARDGAME_TRACE_INTERACTION") == "1";
    }

    // ── Input receipt (which component actually received the click) ─────────

    public static void Input(string component, string detail)
    {
        if (!Enabled) return;
        Write($"INPUT  {component} {detail}");
    }

    // ── Interaction mode transitions ─────────────────────────────────────────

    public static void Mode(string operation, string before, string after, string selection)
    {
        if (!Enabled) return;
        var changed = before == after ? "=" : "→";
        Write($"MODE   {operation}: {before} {changed} {after} | {selection}");
    }

    // ── Commands ────────────────────────────────────────────────────────────

    public static void CommandBefore(GameState state, GameCommand cmd)
    {
        if (!Enabled) return;
        Write($"CMD >> turn={state.TurnNumber} active={state.CurrentPlayer} phase={state.Phase} " +
              $"{Describe(cmd)} | pending(before)={Describe(state.PendingChoice)}");
    }

    public static void CommandAfter(GameState state, GameCommand cmd, bool success, string? error,
                                    IReadOnlyList<GameEvent> events)
    {
        if (!Enabled) return;
        var outcome = success
            ? $"OK events=[{string.Join(",", events.Select(e => e.GetType().Name.Replace("Event", "")))}]"
            : $"REJECTED reason=\"{error}\"";
        Write($"CMD << {cmd.GetType().Name.Replace("Command", "")} {outcome} | " +
              $"pending(after)={Describe(state.PendingChoice)} | result={state.Result}");
        Write($"UNITS  {state.CurrentPlayer}: {DescribeUnits(state, state.CurrentPlayer)}");
    }

    // ── Formatting helpers ──────────────────────────────────────────────────

    public static string Id(Guid id) => id.ToString("N")[..8];

    public static string Pos(BoardPosition? pos) =>
        pos is { } p ? $"{(p.Player == PlayerId.Player1 ? "P1" : "P2")}[{p.Row},{p.Column}]" : "hand";

    private static string Describe(GameCommand cmd) => cmd switch
    {
        SummonCommand s       => $"Summon(player={s.Player} card={Id(s.InstanceId)} to={Pos(s.Target)})",
        MoveCommand m         => $"Move(player={m.Player} from={Pos(m.From)} to={Pos(m.To)})",
        AttackCommand a       => $"Attack(player={a.Player} attacker={Pos(a.Attacker)} target={Pos(a.Target)})",
        FuseCommand f         => $"Fuse(player={f.Player} m1={Id(f.Material1.InstanceId)}@{Pos(f.Material1.BoardPosition)} " +
                                 $"m2={Id(f.Material2.InstanceId)}@{Pos(f.Material2.BoardPosition)} to={Pos(f.Target)})",
        SelectTargetCommand t => $"SelectTarget(player={t.Player} targets=[{string.Join(",", t.SelectedTargets.Select(Id))}])",
        EndPhaseCommand e     => $"EndPhase(player={e.Player})",
        _                     => cmd.GetType().Name
    };

    private static string Describe(PendingChoice? choice) => choice is null
        ? "none"
        : $"{choice.AbilityId} owner={choice.ActivePlayer} required={choice.RequiredCount} " +
          $"targets=[{string.Join(",", choice.ValidTargets.Select(p => Pos(p)))}]";

    private static string DescribeUnits(GameState state, PlayerId player)
    {
        var units = state.Board.GetPlayerCards(player)
            .Select(u => $"{Pos(u.Position)}#{Id(u.Card.InstanceId)}" +
                         $"(mv={Flag(u.Card.CanMove)} atk={Flag(u.Card.CanAttack)} stun={Flag(u.Card.IsStunned)})")
            .ToList();
        return units.Count == 0 ? "(no units)" : string.Join(" ", units);
    }

    private static string Flag(bool b) => b ? "1" : "0";

    // ── Output ──────────────────────────────────────────────────────────────

    private static void Write(string line)
    {
        var stamped = $"[trace {Time.GetTicksMsec(),8}ms] {line}";
        GD.Print(stamped);
        try
        {
            DirAccess.MakeDirRecursiveAbsolute("user://logs");
            using var file = FileAccess.FileExists(LogPath)
                ? FileAccess.Open(LogPath, FileAccess.ModeFlags.ReadWrite)
                : FileAccess.Open(LogPath, FileAccess.ModeFlags.Write);
            if (file is null) return;
            file.SeekEnd();
            file.StoreLine(stamped);
        }
        catch (Exception ex)
        {
            GD.PrintErr($"[InteractionTrace] failed to write log: {ex.Message}");
        }
    }
}
