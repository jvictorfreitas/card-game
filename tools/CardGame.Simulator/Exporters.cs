using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace CardGame.Simulator;

public static class Exporters
{
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    // ── JSON ───────────────────────────────────────────────────────────────────

    public static void WriteJson(IReadOnlyList<GameRecord> records, SimulationConfig config,
        string runId, DateTime runAt, string path)
    {
        var payload = new
        {
            runId,
            runAt          = runAt.ToString("o"),
            gameVersion    = config.GameVersion,
            catalogVersion = config.CatalogVersion,
            gitCommit      = config.GitCommit,
            config = new
            {
                config.GamesPerCombination,
                config.SeedStart,
                config.MaxTurns,
            },
            summary    = BuildSummary(records),
            games      = records,
        };

        var json = JsonSerializer.Serialize(payload, JsonOpts);
        File.WriteAllText(path, json, Encoding.UTF8);
    }

    // ── CSV ────────────────────────────────────────────────────────────────────

    public static void WriteCsv(IReadOnlyList<GameRecord> records, string path)
    {
        var sb = new StringBuilder();
        sb.AppendLine("run_id,game_version,catalog_version,git_commit,seed," +
                      "combination_index,game_index,policy_p1,policy_p2," +
                      "first_player,faction_p1,faction_p2," +
                      "result,end_condition,turns," +
                      "fusions_p1,fusions_p2,abilities_triggered,error");

        foreach (var r in records)
        {
            sb.AppendLine(string.Join(",",
                CsvEscape(r.RunId),
                CsvEscape(r.GameVersion),
                CsvEscape(r.CatalogVersion),
                CsvEscape(r.GitCommit),
                r.Seed,
                r.CombinationIndex,
                r.GameIndex,
                CsvEscape(r.PolicyP1),
                CsvEscape(r.PolicyP2),
                CsvEscape(r.FirstPlayer),
                CsvEscape(r.FactionP1),
                CsvEscape(r.FactionP2),
                CsvEscape(r.Result),
                CsvEscape(r.EndCondition),
                r.Turns,
                r.FusionsP1,
                r.FusionsP2,
                r.AbilitiesTriggered,
                CsvEscape(r.Error ?? "")));
        }

        File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
    }

    // ── Markdown ───────────────────────────────────────────────────────────────

    public static void WriteMarkdown(IReadOnlyList<GameRecord> records, SimulationConfig config,
        string runId, DateTime runAt, string path)
    {
        var sb = new StringBuilder();
        var summary = BuildSummary(records);

        sb.AppendLine($"# Simulation Report — {runId}");
        sb.AppendLine();
        sb.AppendLine($"- **Run at:** {runAt:yyyy-MM-dd HH:mm:ss} UTC");
        sb.AppendLine($"- **Game version:** {config.GameVersion}");
        sb.AppendLine($"- **Catalog version:** {config.CatalogVersion}");
        sb.AppendLine($"- **Git commit:** {config.GitCommit}");
        sb.AppendLine($"- **Seeds:** start={config.SeedStart}");
        sb.AppendLine($"- **Games per combination:** {config.GamesPerCombination}");
        sb.AppendLine($"- **Max turns:** {config.MaxTurns}");
        sb.AppendLine();

        sb.AppendLine("## Overall Results");
        sb.AppendLine();
        sb.AppendLine($"| Metric | Value |");
        sb.AppendLine($"|---|---|");
        sb.AppendLine($"| Total games | {summary.TotalGames} |");
        sb.AppendLine($"| Completed | {summary.CompletedGames} |");
        sb.AppendLine($"| Interrupted (max turns) | {summary.InterruptedGames} |");
        sb.AppendLine($"| Errors | {summary.ErrorGames} |");
        sb.AppendLine($"| P1 wins | {summary.P1Wins} ({Pct(summary.P1Wins, summary.CompletedGames)}) |");
        sb.AppendLine($"| P2 wins | {summary.P2Wins} ({Pct(summary.P2Wins, summary.CompletedGames)}) |");
        sb.AppendLine($"| Draws | {summary.Draws} ({Pct(summary.Draws, summary.CompletedGames)}) |");
        sb.AppendLine($"| Avg turns (completed) | {summary.AvgTurns:F1} |");
        sb.AppendLine($"| Total fusions P1 | {summary.TotalFusionsP1} |");
        sb.AppendLine($"| Total fusions P2 | {summary.TotalFusionsP2} |");
        sb.AppendLine($"| Total abilities | {summary.TotalAbilities} |");
        sb.AppendLine($"| Interruption rate | {Pct(summary.InterruptedGames, summary.TotalGames)} |");
        sb.AppendLine();

        sb.AppendLine("## Results by Policy Combination");
        sb.AppendLine();
        sb.AppendLine("| P1 Policy | P2 Policy | Games | P1 Wins | P2 Wins | Draws | Interrupted | Avg Turns |");
        sb.AppendLine("|---|---|---|---|---|---|---|---|");

        var grouped = records
            .GroupBy(r => (r.PolicyP1, r.PolicyP2))
            .OrderBy(g => g.Key.PolicyP1).ThenBy(g => g.Key.PolicyP2);

        foreach (var g in grouped)
        {
            var completed = g.Where(r => r.Result is "p1_wins" or "p2_wins" or "draw").ToList();
            var p1Wins    = g.Count(r => r.Result == "p1_wins");
            var p2Wins    = g.Count(r => r.Result == "p2_wins");
            var draws     = g.Count(r => r.Result == "draw");
            var interrupted = g.Count(r => r.Result == "interrupted");
            var avgTurns  = completed.Count > 0 ? completed.Average(r => r.Turns) : 0;

            sb.AppendLine($"| {g.Key.PolicyP1} | {g.Key.PolicyP2} | {g.Count()} | {p1Wins} | {p2Wins} | {draws} | {interrupted} | {avgTurns:F1} |");
        }

        sb.AppendLine();
        sb.AppendLine("## End Conditions");
        sb.AppendLine();
        sb.AppendLine("| Condition | Count | % |");
        sb.AppendLine("|---|---|---|");

        foreach (var g in records.GroupBy(r => r.EndCondition).OrderByDescending(g => g.Count()))
            sb.AppendLine($"| {g.Key} | {g.Count()} | {Pct(g.Count(), records.Count)} |");

        sb.AppendLine();
        sb.AppendLine("## Notes");
        sb.AppendLine();
        sb.AppendLine("- Initiative bias control: games 0–19 of each combination → P1 starts; 20–39 → P2 starts (DEC-PT-001).");
        sb.AppendLine("- P1 = Order faction; P2 = Destruction faction.");
        sb.AppendLine("- 'Interrupted' games are not counted as draws (DEC-PT-001).");
        sb.AppendLine("- Policies use only Game Core commands; no private opponent information accessed (DEC-PT-002).");

        File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
    }

    // ── Helpers ────────────────────────────────────────────────────────────────

    private static ReportSummary BuildSummary(IReadOnlyList<GameRecord> records)
    {
        var completed = records.Where(r => r.Result is "p1_wins" or "p2_wins" or "draw").ToList();
        return new ReportSummary
        {
            TotalGames      = records.Count,
            CompletedGames  = completed.Count,
            InterruptedGames= records.Count(r => r.Result == "interrupted"),
            ErrorGames      = records.Count(r => r.Result == "error"),
            P1Wins          = records.Count(r => r.Result == "p1_wins"),
            P2Wins          = records.Count(r => r.Result == "p2_wins"),
            Draws           = records.Count(r => r.Result == "draw"),
            AvgTurns        = completed.Count > 0 ? completed.Average(r => r.Turns) : 0,
            TotalFusionsP1  = records.Sum(r => r.FusionsP1),
            TotalFusionsP2  = records.Sum(r => r.FusionsP2),
            TotalAbilities  = records.Sum(r => r.AbilitiesTriggered),
        };
    }

    private static string Pct(int part, int total) =>
        total == 0 ? "—" : $"{100.0 * part / total:F1}%";

    private static string CsvEscape(string? s)
    {
        s ??= "";
        if (s.Contains(',') || s.Contains('"') || s.Contains('\n'))
            return $"\"{s.Replace("\"", "\"\"")}\"";
        return s;
    }

    private sealed class ReportSummary
    {
        public int TotalGames       { get; init; }
        public int CompletedGames   { get; init; }
        public int InterruptedGames { get; init; }
        public int ErrorGames       { get; init; }
        public int P1Wins           { get; init; }
        public int P2Wins           { get; init; }
        public int Draws            { get; init; }
        public double AvgTurns      { get; init; }
        public int TotalFusionsP1   { get; init; }
        public int TotalFusionsP2   { get; init; }
        public int TotalAbilities   { get; init; }
    }
}
