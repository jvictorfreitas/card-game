using System.Diagnostics;
using CardGame.Simulator;

// ── Parse arguments ────────────────────────────────────────────────────────────

var cliArgs = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
for (var i = 0; i < Environment.GetCommandLineArgs().Length - 1; i++)
{
    var a = Environment.GetCommandLineArgs()[i];
    if (a.StartsWith("--"))
        cliArgs[a[2..]] = Environment.GetCommandLineArgs()[i + 1];
}

static string Arg(Dictionary<string, string> a, string key, string def) =>
    a.TryGetValue(key, out var v) ? v : def;

static int ArgInt(Dictionary<string, string> a, string key, int def) =>
    a.TryGetValue(key, out var v) && int.TryParse(v, out var n) ? n : def;

var config = new SimulationConfig
{
    GamesPerCombination = ArgInt(cliArgs, "games-per-combination", 40),
    SeedStart           = ArgInt(cliArgs, "seed-start", 42),
    MaxTurns            = ArgInt(cliArgs, "max-turns", 200),
    OutputDir           = Arg(cliArgs, "output", "results"),
    GameVersion         = Arg(cliArgs, "game-version", "v0.1.0-alpha"),
    CatalogVersion      = Arg(cliArgs, "catalog-version", "1.0.0"),
    GitCommit           = Arg(cliArgs, "git-commit", GetGitCommit()),
};

// ── Prepare output directory ───────────────────────────────────────────────────

var runAt  = DateTime.UtcNow;
var runId  = $"run_{runAt:yyyyMMdd_HHmmss}";
var outDir = Path.Combine(config.OutputDir, runId);
Directory.CreateDirectory(outDir);

// ── Load catalog ───────────────────────────────────────────────────────────────

Console.WriteLine($"[{runId}] Loading catalog…");
var catalog = CardCatalogLoader.LoadEmbedded();
Console.WriteLine($"[{runId}] Catalog loaded: {catalog.Count} definitions.");

// ── Run simulations ────────────────────────────────────────────────────────────

var totalGames = PolicyFactory.AllCombinations().Count * config.GamesPerCombination;
Console.WriteLine($"[{runId}] Starting {totalGames} games ({PolicyFactory.AllCombinations().Count} combinations × {config.GamesPerCombination} games each)…");

var sw       = Stopwatch.StartNew();
var lastPct  = -1;
var progress = new Progress<(int done, int total)>(p =>
{
    var pct = p.done * 100 / p.total;
    if (pct != lastPct && pct % 10 == 0)
    {
        lastPct = pct;
        Console.WriteLine($"  {pct}% ({p.done}/{p.total}) — {sw.Elapsed:mm\\:ss} elapsed");
    }
});

var runner  = new SimulationRunner(config, catalog, runId);
var records = runner.Run(progress);
sw.Stop();

// ── Export results ─────────────────────────────────────────────────────────────

Console.WriteLine($"[{runId}] Simulation complete in {sw.Elapsed:mm\\:ss}. Exporting…");

var jsonPath = Path.Combine(outDir, "games.json");
var csvPath  = Path.Combine(outDir, "games.csv");
var mdPath   = Path.Combine(outDir, "report.md");

Exporters.WriteJson(records, config, runId, runAt, jsonPath);
Exporters.WriteCsv(records, csvPath);
Exporters.WriteMarkdown(records, config, runId, runAt, mdPath);

// ── Summary ────────────────────────────────────────────────────────────────────

var completed    = records.Count(r => r.Result is "p1_wins" or "p2_wins" or "draw");
var interrupted  = records.Count(r => r.Result == "interrupted");
var errors       = records.Count(r => r.Result == "error");
var p1Wins       = records.Count(r => r.Result == "p1_wins");
var p2Wins       = records.Count(r => r.Result == "p2_wins");
var draws        = records.Count(r => r.Result == "draw");
var interruptPct = records.Count > 0 ? 100.0 * interrupted / records.Count : 0;

Console.WriteLine();
Console.WriteLine($"Results ({records.Count} games):");
Console.WriteLine($"  Completed  : {completed}");
Console.WriteLine($"  Interrupted: {interrupted} ({interruptPct:F1}%)");
Console.WriteLine($"  Errors     : {errors}");
Console.WriteLine($"  P1 wins    : {p1Wins}");
Console.WriteLine($"  P2 wins    : {p2Wins}");
Console.WriteLine($"  Draws      : {draws}");
Console.WriteLine();
Console.WriteLine($"Output: {Path.GetFullPath(outDir)}");
Console.WriteLine($"  {Path.GetFileName(jsonPath)}");
Console.WriteLine($"  {Path.GetFileName(csvPath)}");
Console.WriteLine($"  {Path.GetFileName(mdPath)}");

if (interruptPct >= 5)
    Console.WriteLine($"\nWARNING: interruption rate {interruptPct:F1}% >= 5% — investigate game loops (DEC-PT-001).");

// ── Helpers ────────────────────────────────────────────────────────────────────

static string GetGitCommit()
{
    try
    {
        var psi = new ProcessStartInfo("git", "rev-parse --short HEAD")
        {
            RedirectStandardOutput = true,
            UseShellExecute        = false,
            CreateNoWindow         = true,
        };
        using var proc = Process.Start(psi);
        if (proc is null) return "unknown";
        proc.WaitForExit(3000);
        return proc.StandardOutput.ReadToEnd().Trim();
    }
    catch
    {
        return "unknown";
    }
}
