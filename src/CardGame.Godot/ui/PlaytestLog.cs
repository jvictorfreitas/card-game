using System.Text;
using System.Text.RegularExpressions;
using Godot;
using CardGame.Core.Catalog;
using CardGame.Core.Commands;
using CardGame.Core.Domain;
using CardGame.Core.Events;
using CardGame.Core.Services;

namespace CardGame.Godot.UI;

/// <summary>
/// Per-match playtest log for post-session analysis.
///
/// One file per match: user://logs/playtests/match_yyyy-MM-dd_HH-mm-ss_fff.log
/// (Windows: %APPDATA%\Godot\app_userdata\Card Game\logs\playtests\).
///
/// Every line is flushed to disk as it is written, so the file survives a freeze or crash;
/// the timestamp of the last line shows where the session stopped.
///
/// Enabled in debug builds (editor runs) unless CARDGAME_MATCH_LOG=0. Never shown in the UI,
/// so it records full hands (decided by the Game Designer, 2026-12-16) without breaking
/// Hot Seat privacy (DEC-UI-005).
/// </summary>
public static class PlaytestLog
{
    private const string Folder = "user://logs/playtests";

    private static readonly object Gate = new();
    private static FileAccess? _file;
    private static string? _path;
    private static long _startTicks;

    [ThreadStatic] private static bool _writing; // prevents re-entry through the error logger

    public static bool Enabled { get; } =
        OS.IsDebugBuild() && System.Environment.GetEnvironmentVariable("CARDGAME_MATCH_LOG") != "0";

    /// <summary>Absolute path of the current match log, or null when none is open.</summary>
    public static string? CurrentPath => _path is null ? null : ProjectSettings.GlobalizePath(_path);

    // ── Match lifecycle ──────────────────────────────────────────────────────

    public static void StartMatch(GameState state, int seed, IReadOnlyList<GameEvent> initialEvents)
    {
        if (!Enabled) return;

        lock (Gate)
        {
            CloseFile("nova partida iniciada");
            DirAccess.MakeDirRecursiveAbsolute(Folder);
            _path = $"{Folder}/match_{DateTime.Now:yyyy-MM-dd_HH-mm-ss_fff}.log";
            _file = FileAccess.Open(_path, FileAccess.ModeFlags.Write);
            _startTicks = (long)Time.GetTicksMsec();
            if (_file is null)
            {
                _path = null;
                return;
            }
        }

        Write("=== PARTIDA INICIADA ===");
        Write($"data={DateTime.Now:yyyy-MM-dd HH:mm:ss} commit={GitCommit()} " +
              $"catalogo={CardCatalogGenerator.CatalogVersion} seed={seed} " +
              $"jogador_inicial={state.CurrentPlayer} godot={Engine.GetVersionInfo()["string"]}");
        Events(initialEvents);
        Snapshot(state);
    }

    /// <summary>Closes the current file with a reason (app closing, new match).</summary>
    public static void Close(string reason)
    {
        lock (Gate) CloseFile(reason);
    }

    private static void CloseFile(string reason)
    {
        if (_file is null) return;
        WriteLocked($"=== LOG ENCERRADO: {reason} ===");
        _file.Close();
        _file = null;
    }

    // ── Commands ─────────────────────────────────────────────────────────────

    public static void CommandSent(GameState state, GameCommand cmd)
    {
        if (!Enabled) return;
        Write($"CMD >> turno={state.TurnNumber} ativo={state.CurrentPlayer} fase={state.Phase} {Describe(cmd)}");
    }

    public static void CommandResult(GameState state, GameCommand cmd, bool success, string? error,
                                     IReadOnlyList<GameEvent> events)
    {
        if (!Enabled) return;
        var name = cmd.GetType().Name.Replace("Command", "");
        if (success)
        {
            Write($"CMD << {name} OK ({events.Count} eventos)");
            Events(events);
            Snapshot(state);
        }
        else
        {
            // A rejected command does not change the state (guardrail G03): no snapshot.
            Write($"CMD << {name} REJEITADO motivo=\"{error}\"");
        }
    }

    public static void Exception(string where, Exception ex)
    {
        if (!Enabled) return;
        Write($"EXCEÇÃO em {where}: {ex.GetType().Name}: {ex.Message}");
        foreach (var line in (ex.StackTrace ?? "").Split('\n'))
            if (!string.IsNullOrWhiteSpace(line)) Write($"   {line.TrimEnd()}");
    }

    // ── Fusion preview (KI-016) ──────────────────────────────────────────────

    /// <summary>Preview opened: materials, destination, validity and result or reason (DEC-UI-006).</summary>
    public static void FusionPreviewShown(FuseCommand cmd, FusionValidation validation,
                                          CardInstance? mat1, CardInstance? mat2)
    {
        if (!Enabled) return;
        var outcome = validation.IsValid
            ? $"válida=sim resultado={validation.ResultDefinition?.Name ?? "?"} " +
              $"({validation.ResultDefinition?.Level.ToString() ?? "?"}, base {validation.ResultDefinition?.BasePower ?? 0})"
            : $"válida=não motivo=\"{validation.Error}\"";
        Write($"FUSÃO  prévia aberta m1={Material(cmd.Material1, mat1)} m2={Material(cmd.Material2, mat2)} " +
              $"destino={cmd.Target} {outcome}");
    }

    /// <summary>Player picked which Advanced card a mixed Base+Base fusion creates (DEC-FUS-006).</summary>
    public static void FusionResultChosen(FuseCommand cmd)
    {
        if (!Enabled) return;
        Write($"FUSÃO  resultado escolhido arquétipo={cmd.ResultArchetype}");
    }

    /// <summary>Preview closed by the player (confirmed or cancelled).</summary>
    public static void FusionPreviewClosed(bool confirmed)
    {
        if (!Enabled) return;
        Write($"FUSÃO  prévia {(confirmed ? "confirmada" : "cancelada")}");
    }

    private static string Material(FusionMaterial m, CardInstance? card) =>
        $"{Id(m.InstanceId)}@{m.BoardPosition?.ToString() ?? "mão"}" +
        (card is null ? "" : $" {card.Definition.Name} ({card.Definition.Level})");

    /// <summary>Free-form line (UI clicks, selection modes, engine errors).</summary>
    public static void Line(string category, string text)
    {
        if (!Enabled) return;
        Write($"{category,-6} {text}");
    }

    // ── Formatting ───────────────────────────────────────────────────────────

    private static readonly Regex GuidPattern =
        new(@"[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}", RegexOptions.Compiled);

    /// <summary>Shortens Guids to the same 8-char ids used by the UI trace.</summary>
    private static string ShortIds(string text) => GuidPattern.Replace(text, m => m.Value[..8].ToLowerInvariant());

    private static string Id(Guid id) => id.ToString("N")[..8];

    private static void Events(IReadOnlyList<GameEvent> events)
    {
        foreach (var ev in events)
            Write($"EVENTO {Describe(ev)}");
    }

    // Records print collections as their type name ("System.Guid[]"): list them explicitly (KI-015).
    private static string Describe(GameEvent ev) => ev switch
    {
        TargetSelectedEvent t => $"TargetSelectedEvent {{ Player = {t.Player}, AbilitySourceId = {Id(t.AbilitySourceId)}, " +
                                 $"Targets = [{string.Join(",", t.Targets.Select(Id))}] }}",
        _                     => ShortIds(ev.ToString())
    };

    private static string Describe(GameCommand cmd) => cmd switch
    {
        SummonCommand s       => $"Summon(jogador={s.Player} carta={Id(s.InstanceId)} destino={s.Target})",
        MoveCommand m         => $"Move(jogador={m.Player} de={m.From} para={m.To})",
        AttackCommand a       => $"Attack(jogador={a.Player} atacante={a.Attacker} alvo={a.Target})",
        FuseCommand f         => $"Fuse(jogador={f.Player} m1={Id(f.Material1.InstanceId)}@{f.Material1.BoardPosition?.ToString() ?? "mão"} " +
                                 $"m2={Id(f.Material2.InstanceId)}@{f.Material2.BoardPosition?.ToString() ?? "mão"} destino={f.Target}" +
                                 (f.ResultArchetype is { } ra ? $" resultado={ra}" : "") + ")",
        SelectTargetCommand t => $"SelectTarget(jogador={t.Player} alvos=[{string.Join(",", t.SelectedTargets.Select(Id))}])",
        EndPhaseCommand e     => $"EndPhase(jogador={e.Player})",
        SurrenderCommand e    => $"Surrender(jogador={e.Player})",
        _                     => ShortIds(cmd.ToString())
    };

    private static void Snapshot(GameState state)
    {
        var sb = new StringBuilder();
        sb.Append($"ESTADO turno={state.TurnNumber} ativo={state.CurrentPlayer} fase={state.Phase} resultado={state.Result}");
        Write(sb.ToString());

        foreach (var player in new[] { state.Player1, state.Player2 })
        {
            Write($"   {player.Id}: HP={player.LifePoints} deck={player.Deck.Count} mão={player.Hand.Count} " +
                  $"cemitério={player.Graveyard.Count} invocar/fundir={(player.SummonOrFuseActionAvailable ? "sim" : "não")}");
            Write($"      mão: {(player.Hand.Count == 0 ? "(vazia)" : string.Join(" | ", player.Hand.Select(Card)))}");
            var units = state.Board.GetPlayerCards(player.Id).ToList();
            if (units.Count == 0)
                Write("      campo: (vazio)");
            foreach (var (pos, unit) in units)
                Write($"      {pos} {Card(unit)} poder={unit.CurrentPower} dano={unit.AccumulatedDamage} " +
                      $"buff={unit.PowerBuffs} debuff={unit.PowerDebuffs} mover={Flag(unit.CanMove)} " +
                      $"atacar={Flag(unit.CanAttack)} atordoado={Flag(unit.IsStunned)} " +
                      $"prevenção_usada={Flag(unit.HasUsedDestroyPrevention)}");
        }

        Write($"   escolha pendente: {Describe(state.PendingChoice)}");
        foreach (var queued in state.QueuedChoices)
            Write($"   escolha na fila: {Describe(queued)}");
    }

    private static string Card(CardInstance c) =>
        $"{Id(c.InstanceId)} {c.Definition.Name} ({c.Definition.Level}, base {c.Definition.BasePower}" +
        $"{(c.Definition.AbilityId is null ? "" : ", " + c.Definition.AbilityId)})";

    private static string Describe(PendingChoice? choice) => choice is null
        ? "nenhuma"
        : $"{choice.AbilityId} origem={Id(choice.SourceInstanceId)} dono={choice.ActivePlayer} quantidade={choice.RequiredCount} " +
          $"alvos=[{string.Join(",", choice.ValidTargets)}]";

    private static string Flag(bool b) => b ? "1" : "0";

    // ── Output ───────────────────────────────────────────────────────────────

    private static void Write(string line)
    {
        lock (Gate) WriteLocked(line);
    }

    private static void WriteLocked(string line)
    {
        if (_file is null || _writing) return;
        _writing = true;
        try
        {
            long elapsed = (long)Time.GetTicksMsec() - _startTicks;
            _file.StoreLine($"[{DateTime.Now:HH:mm:ss.fff} +{elapsed,8}ms] {line}");
            _file.Flush(); // on disk now: survives a freeze or crash
        }
        catch
        {
            // Logging must never break the game.
        }
        finally
        {
            _writing = false;
        }
    }

    /// <summary>Current commit, read from the repository when running from the editor; "?" otherwise.</summary>
    private static string GitCommit()
    {
        try
        {
            var gitDir = ProjectSettings.GlobalizePath("res://../../.git");
            var head = System.IO.File.ReadAllText(System.IO.Path.Combine(gitDir, "HEAD")).Trim();
            if (!head.StartsWith("ref: ")) return head[..Math.Min(7, head.Length)];

            var refName = head[5..];
            var refFile = System.IO.Path.Combine(gitDir, refName);
            string? hash = System.IO.File.Exists(refFile)
                ? System.IO.File.ReadAllText(refFile).Trim()
                : System.IO.File.ReadLines(System.IO.Path.Combine(gitDir, "packed-refs"))
                    .FirstOrDefault(l => l.EndsWith(" " + refName))?.Split(' ')[0];

            var branch = refName.Replace("refs/heads/", "");
            return hash is null ? branch : $"{hash[..7]} ({branch})";
        }
        catch
        {
            return "?";
        }
    }
}

/// <summary>
/// Routes engine errors (including C# exceptions Godot catches in callbacks, which do not crash
/// the game) into the match log. Registered once by GameManager via OS.AddLogger.
/// </summary>
public partial class PlaytestErrorLogger : Logger
{
    public override void _LogError(string function, string file, int line, string code, string rationale,
                                   bool editorNotify, int errorType,
                                   global::Godot.Collections.Array<ScriptBacktrace> scriptBacktraces)
    {
        var kind = errorType switch { 1 => "AVISO", 2 => "ERRO-SCRIPT", 3 => "ERRO-SHADER", _ => "ERRO" };
        var message = string.IsNullOrEmpty(rationale) ? code : $"{rationale} ({code})";
        PlaytestLog.Line(kind, $"{message} em {function} {file}:{line}");
    }
}
