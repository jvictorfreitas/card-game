using System.Text.RegularExpressions;
using CardGame.Core.Commands;
using CardGame.Core.Domain;

namespace CardGame.Godot.E2E;

/// <summary>
/// Replays the commands of a playtest match log (ui/PlaytestLog) through GameManager.Send.
/// The match must have been started with the seed from the log header
/// (GameManager.StartNewGameWithSeed). Instance ids differ between runs, so each card id in a
/// command is resolved through the state snapshot written before it: hand index of the player,
/// or board position. The card name is checked against the log so a divergence stops the replay.
/// Debug-only diagnostic tool for E2E drivers.
/// </summary>
public static class MatchLogReplay
{
    private static readonly Regex CmdLine      = new(@"CMD >> .*? (\w+)\((.*)\)$");
    private static readonly Regex PlayerHeader = new(@"^\[[^\]]+\]\s+(Player[12]): HP=");
    private static readonly Regex HandLine     = new(@"^\[[^\]]+\]\s+mão: (.*)$");
    private static readonly Regex BoardLine    = new(@"^\[[^\]]+\]\s+(Player[12])\[(\d),(\d)\] ([0-9a-f]{8}) (.+?) \(");
    private static readonly Regex HandCard     = new(@"^([0-9a-f]{8}) (.+?) \(");
    private static readonly Regex Pos          = new(@"(Player[12])\[(\d),(\d)\]");

    private sealed class Snapshot
    {
        public readonly Dictionary<string, (PlayerId Player, int Index, string Name)> Hand = new();
        public readonly Dictionary<string, (BoardPosition Pos, string Name)> Board = new();
    }

    /// <summary>Replays up to <paramref name="maxCommands"/> commands (≤ 0 = all).</summary>
    public static string Replay(string logText, int maxCommands)
    {
        var snap = new Snapshot();
        PlayerId? header = null;
        int sent = 0;

        foreach (var raw in logText.Split('\n'))
        {
            var line = raw.TrimEnd('\r');

            if (line.Contains("] ESTADO ")) { snap = new Snapshot(); header = null; continue; }

            var h = PlayerHeader.Match(line);
            if (h.Success) { header = Enum.Parse<PlayerId>(h.Groups[1].Value); continue; }

            var hand = HandLine.Match(line);
            if (hand.Success && header is { } owner)
            {
                var cards = hand.Groups[1].Value.Split(" | ");
                for (var i = 0; i < cards.Length; i++)
                {
                    var c = HandCard.Match(cards[i]);
                    if (c.Success) snap.Hand[c.Groups[1].Value] = (owner, i, c.Groups[2].Value);
                }
                continue;
            }

            var b = BoardLine.Match(line);
            if (b.Success)
            {
                snap.Board[b.Groups[4].Value] = (ParsePos(b), b.Groups[5].Value);
                continue;
            }

            var cmd = CmdLine.Match(line);
            if (!cmd.Success) continue;

            if (maxCommands > 0 && sent >= maxCommands) break;

            GameCommand command;
            try { command = Build(cmd.Groups[1].Value, cmd.Groups[2].Value, snap); }
            catch (Exception ex) { return $"FAIL cmd #{sent + 1} ({cmd.Groups[1].Value}): {ex.Message}"; }

            var result = GameManager.Instance.Send(command);
            if (!result.IsSuccess)
                return $"FAIL cmd #{sent + 1} {command.GetType().Name} rejeitado: {result.Error}";
            sent++;
        }
        return $"OK {sent} comandos";
    }

    private static GameCommand Build(string type, string args, Snapshot snap)
    {
        var player = Enum.Parse<PlayerId>(Arg(args, "jogador"));
        return type switch
        {
            "Summon"       => new SummonCommand(player, HandId(snap, Arg(args, "carta")), ParsePos(Arg(args, "destino"))),
            "Move"         => new MoveCommand(player, ParsePos(Arg(args, "de")), ParsePos(Arg(args, "para"))),
            "Attack"       => new AttackCommand(player, ParsePos(Arg(args, "atacante")), ParsePos(Arg(args, "alvo"))),
            "EndPhase"     => new EndPhaseCommand(player),
            "Surrender"    => new SurrenderCommand(player),
            "SelectTarget" => new SelectTargetCommand(player,
                                  Arg(args, "alvos").Trim('[', ']').Split(',', StringSplitOptions.RemoveEmptyEntries)
                                      .Select(id => BoardId(snap, id)).ToList()),
            "Fuse"         => new FuseCommand(player, Material(snap, Arg(args, "m1")), Material(snap, Arg(args, "m2")),
                                  ParsePos(Arg(args, "destino")),
                                  OptArg(args, "resultado") is { } ra ? Enum.Parse<Archetype>(ra) : null),
            _ => throw new InvalidOperationException($"comando desconhecido '{type}'")
        };
    }

    private static FusionMaterial Material(Snapshot snap, string value)
    {
        var parts = value.Split('@');
        return parts[1] == "mão"
            ? new FusionMaterial(HandId(snap, parts[0]), null)
            : new FusionMaterial(BoardId(snap, parts[0]), ParsePos(parts[1]));
    }

    private static Guid HandId(Snapshot snap, string shortId)
    {
        if (!snap.Hand.TryGetValue(shortId, out var e))
            throw new InvalidOperationException($"carta {shortId} não está na mão do snapshot");
        var card = State.GetPlayer(e.Player).Hand[e.Index];
        if (card.Definition.Name != e.Name)
            throw new InvalidOperationException($"divergência: mão[{e.Index}] = {card.Definition.Name}, log = {e.Name}");
        return card.InstanceId;
    }

    private static Guid BoardId(Snapshot snap, string shortId)
    {
        if (!snap.Board.TryGetValue(shortId, out var e))
            throw new InvalidOperationException($"unidade {shortId} não está no tabuleiro do snapshot");
        var card = State.Board.GetAt(e.Pos)
            ?? throw new InvalidOperationException($"divergência: {e.Pos} vazio");
        if (card.Definition.Name != e.Name)
            throw new InvalidOperationException($"divergência: {e.Pos} = {card.Definition.Name}, log = {e.Name}");
        return card.InstanceId;
    }

    private static string Arg(string args, string name)
    {
        var m = Regex.Match(args, $@"(?:^|\s){name}=(\[[^\]]*\]|\S+)");
        if (!m.Success) throw new InvalidOperationException($"argumento '{name}' ausente");
        return m.Groups[1].Value;
    }

    /// <summary>Optional argument (absent in logs written before it existed).</summary>
    private static string? OptArg(string args, string name)
    {
        var m = Regex.Match(args, $@"(?:^|\s){name}=(\S+)");
        return m.Success ? m.Groups[1].Value : null;
    }

    private static BoardPosition ParsePos(string text) => ParsePos(Pos.Match(text));

    private static BoardPosition ParsePos(Match m) =>
        new(Enum.Parse<PlayerId>(m.Groups[1].Value), int.Parse(m.Groups[2].Value), int.Parse(m.Groups[3].Value));

    private static GameState State => GameManager.Instance.State;
}
