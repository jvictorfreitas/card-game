using Godot;
using CardGame.Core.Domain;
using CardGame.Core.Infrastructure;
using CardGame.Core.Services;
using CardGame.Godot.Components;

namespace CardGame.Godot.E2E;

/// <summary>
/// Deterministic scenario setup and state queries for headless end-to-end regression runs
/// (KI-004 / BUG-PT-004). Used only by res://e2e/*.tscn drivers; never referenced by game scenes.
///
/// Debug-only: every setup method refuses to run in release builds.
/// Must be called after GameManager.StartNewGame() and BEFORE GameScene is added to the tree,
/// so GameScene renders the prepared state and picks up any PendingChoice in _Ready.
/// Exclude "e2e/*" from export presets when they are created.
/// </summary>
public partial class E2EScenario : Node
{
    private static readonly PlayerId P1 = PlayerId.Player1;
    private static readonly PlayerId P2 = PlayerId.Player2;

    // ── Setups ───────────────────────────────────────────────────────────────

    /// <summary>
    /// P1 active, turn 1. Hand: Mago Base + Guerreiro. Board: ally Guerreiro at P1[0,4];
    /// enemy Guerreiro at P2[1,2].
    /// </summary>
    public string SetupMageBase()
    {
        var s = Reset();
        var mage  = Hand(s, P1, Def(Faction.Order, CardLevel.Base, "ability-mage"));
        Hand(s, P1, OrderWarrior());
        Place(s, new BoardPosition(P1, 0, 4), OrderWarrior());
        Place(s, new BoardPosition(P2, 1, 2), EnemyWarrior());
        return $"mage={Short(mage)} hand={s.Player1.Hand.Count}";
    }

    /// <summary>
    /// KI-014. P1 active, turn 1. Hand: Mago Base. Enemies at P2[1,1] and P2[1,2] (two valid targets
    /// for a 1-target choice).
    /// </summary>
    public string SetupMageBaseTwoEnemies()
    {
        var s = Reset();
        var mage = Hand(s, P1, Def(Faction.Order, CardLevel.Base, "ability-mage"));
        Place(s, new BoardPosition(P2, 1, 1), EnemyWarrior());
        Place(s, new BoardPosition(P2, 1, 2), EnemyWarrior());
        return $"mage={Short(mage)}";
    }

    /// <summary>
    /// P1 active, turn 1. Legendary specialized Mage already on P1[0,2] with its OnEnter resolved
    /// (PendingChoice for 2 targets). Enemies at P2[1,1], P2[1,2], P2[1,3]. Hand: Guerreiro.
    /// </summary>
    public string SetupMageLegendaryPending()
    {
        var s = Reset();
        Hand(s, P1, OrderWarrior());
        foreach (var col in new[] { 1, 2, 3 })
            Place(s, new BoardPosition(P2, 1, col), EnemyWarrior());
        var mage = Place(s, new BoardPosition(P1, 0, 2), Def(Faction.Order, CardLevel.Legendary, "ability-mage"));
        new AbilityResolver(new SeededRng(1)).OnEnter(s, mage, new BoardPosition(P1, 0, 2));
        return $"legendary={Short(mage)} pendingRequired={s.PendingChoice?.RequiredCount ?? 0}";
    }

    // ── Setups: playtest 2026-12-16 (KI-005, KI-006, KI-011, deck count) ────────

    /// <summary>
    /// P1 active. Combat lanes (all Warriors, Provocar): P1 Advanced at P1[1,1] vs P2 Base at P2[1,1]
    /// (defender dies, attacker survives damaged); P1 Base at P1[1,3] vs P2 Advanced at P2[1,3]
    /// (attacker dies, defender survives damaged).
    /// </summary>
    public string SetupCombatLanes()
    {
        var s = Reset();
        Place(s, new BoardPosition(P1, 1, 1), Def(Faction.Order, CardLevel.Advanced, only: Archetype.Warrior));
        Place(s, new BoardPosition(P2, 1, 1), EnemyWarrior());
        Place(s, new BoardPosition(P1, 1, 3), OrderWarrior());
        Place(s, new BoardPosition(P2, 1, 3), Def(Faction.Destruction, CardLevel.Advanced, only: Archetype.Warrior));
        return "combat lanes ready";
    }

    /// <summary>
    /// P1 active. P1 Warrior at P1[1,0] facing an empty enemy column 0 (direct attack available);
    /// stunned P1 Warrior at P1[1,4] facing enemy Warrior at P2[1,4].
    /// </summary>
    public string SetupDirectAndStunned()
    {
        var s = Reset();
        Place(s, new BoardPosition(P1, 1, 0), OrderWarrior());
        var stunned = Place(s, new BoardPosition(P1, 1, 4), OrderWarrior());
        stunned.IsStunned = true;
        stunned.StunExpiresTurnNumber = s.TurnNumber + 2;
        Place(s, new BoardPosition(P2, 1, 4), EnemyWarrior());
        return "direct + stunned ready";
    }

    /// <summary>
    /// P1 active. DEC-ABL-010: Order Dragon Base (Alcance) in P1's own back row at P1[0,2];
    /// enemy Mage at P2[1,2] (reachable) protecting enemy Mage at P2[0,2] (not a target).
    /// </summary>
    public string SetupRangeDragonBackRow()
    {
        var s = Reset();
        Place(s, new BoardPosition(P1, 0, 2), Def(Faction.Order, CardLevel.Base, "ability-dragon"));
        Place(s, new BoardPosition(P2, 1, 2), Def(Faction.Destruction, CardLevel.Base, "ability-mage"));
        Place(s, new BoardPosition(P2, 0, 2), Def(Faction.Destruction, CardLevel.Base, "ability-mage"));
        return "range dragon ready";
    }

    /// <summary>
    /// Issue #36. P1 active. Hand: Order Fada Base (Curar, OnEnter, 1 target ally). Damaged Order
    /// Guerreiro (1 damage) at P1[1,2] — the only heal target.
    /// </summary>
    public string SetupFairyHeal()
    {
        var s = Reset();
        Hand(s, P1, Def(Faction.Order, CardLevel.Base, "ability-fairy"));
        var hurt = Place(s, new BoardPosition(P1, 1, 2), OrderWarrior());
        hurt.AccumulatedDamage = 1;
        return $"hurt power={hurt.CurrentPower}";
    }

    /// <summary>
    /// Issue #36. P1 active. Hand: Order Dragão Avançado (Fogo) + Order Demônio Avançado (Terra) —
    /// their hand+hand fusion is the Legendary Chamas Abissais (OnEnter: 2 damage to a chosen enemy +
    /// 1 random discard). Enemy Guerreiro Avançado at P2[1,2] survives the 2 damage; P2 holds cards.
    /// </summary>
    public string SetupAbilityFusion()
    {
        var s = Reset();
        Hand(s, P1, Advanced(Faction.Order, Archetype.Dragon, Element.Fire));
        Hand(s, P1, Advanced(Faction.Order, Archetype.Demon,  Element.Earth));
        Place(s, new BoardPosition(P2, 1, 2), Def(Faction.Destruction, CardLevel.Advanced, only: Archetype.Warrior));
        if (s.Player2.Hand.Count == 0) Hand(s, P2, EnemyWarrior());
        return $"p2 hand={s.Player2.Hand.Count}";
    }

    private static CardDefinition Advanced(Faction faction, Archetype archetype, Element element) =>
        GameManager.Instance.Catalog.All.First(d => d.Faction == faction && d.Level == CardLevel.Advanced
            && d.Archetypes.SequenceEqual(new[] { archetype }) && d.Elements[0] == element);

    /// <summary>P1 active. Hand: two identical Order Warriors Base. P1[0,0] occupied (first free back-row column = 1).</summary>
    public string SetupHandHandFusion()
    {
        var s = Reset();
        Hand(s, P1, OrderWarrior());
        Hand(s, P1, OrderWarrior());
        Place(s, new BoardPosition(P1, 0, 0), Def(Faction.Order, CardLevel.Base, "ability-mage"));
        return $"hand={s.Player1.Hand.Count}";
    }

    /// <summary>
    /// DEC-UI-010. P1 active, empty hand. Two identical Order Warriors Base on the board:
    /// P1[0,1] (back row) and P1[1,3] (front row).
    /// </summary>
    public string SetupBoardBoardFusion()
    {
        var s = Reset();
        Place(s, new BoardPosition(P1, 0, 1), OrderWarrior());
        Place(s, new BoardPosition(P1, 1, 3), OrderWarrior());
        return "board+board ready";
    }

    /// <summary>P1 active. Hand: two identical Order Warriors Base. P1 back row full.</summary>
    public string SetupHandHandFusionBackRowFull()
    {
        var s = Reset();
        Hand(s, P1, OrderWarrior());
        Hand(s, P1, OrderWarrior());
        for (var col = 0; col < 5; col++)
            Place(s, new BoardPosition(P1, 0, col), Def(Faction.Order, CardLevel.Base, "ability-mage"));
        return "back row full";
    }

    /// <summary>
    /// DEC-FUS-006. P1 active, turn 1. Hand: Guerreiro Base Fogo + Mago Base Fogo (same element,
    /// different archetypes → the player chooses the Advanced result). Back row empty.
    /// </summary>
    public string SetupMixedBaseFusion()
    {
        var s = Reset();
        Hand(s, P1, CatalogDef("base-Order-Warrior-Fire"));
        Hand(s, P1, CatalogDef("base-Order-Mage-Fire"));
        return "hand: Warrior Fire + Mage Fire";
    }

    /// <summary>
    /// KI-005. P1 active, turn 1. Hand: Guerreiro Base Fogo + Guerreiro Base Água (different
    /// elements → Base+Base is invalid, with a PT-BR reason).
    /// </summary>
    public string SetupIncompatibleBaseFusion()
    {
        var s = Reset();
        Hand(s, P1, CatalogDef("base-Order-Warrior-Fire"));
        Hand(s, P1, CatalogDef("base-Order-Warrior-Water"));
        return "hand: Warrior Fire + Warrior Water";
    }

    /// <summary>Id of the card definition at a board position ("" when empty).</summary>
    public string DefinitionIdAt(int player, int row, int col) =>
        State.Board.GetAt(new BoardPosition((PlayerId)player, row, col))?.Definition.Id ?? "";

    private static CardDefinition CatalogDef(string id) =>
        GameManager.Instance.Catalog.GetById(id) ?? throw new InvalidOperationException($"'{id}' not in catalog");

    // ── Match log (PlaytestLog) ───────────────────────────────────────────────

    public string MatchLogPath() => CardGame.Godot.UI.PlaytestLog.CurrentPath ?? "";

    /// <summary>Reads a match log while the game still has it open (shared read).</summary>
    public string ReadLog(string path)
    {
        if (string.IsNullOrEmpty(path) || !System.IO.File.Exists(path)) return "";
        using var stream = new System.IO.FileStream(path, System.IO.FileMode.Open,
            System.IO.FileAccess.Read, System.IO.FileShare.ReadWrite | System.IO.FileShare.Delete);
        using var reader = new System.IO.StreamReader(stream);
        return reader.ReadToEnd();
    }

    // ── Replay of a playtest match log (MatchLogReplay) ───────────────────────

    /// <summary>Seed from the log header ("seed=N"), or 0 when absent.</summary>
    public int LogSeed(string path)
    {
        var m = System.Text.RegularExpressions.Regex.Match(ReadLog(path), @" seed=(-?\d+)");
        return m.Success ? int.Parse(m.Groups[1].Value) : 0;
    }

    /// <summary>Sends the logged commands; the match must have been started with <see cref="LogSeed"/>.</summary>
    public string ReplayMatchLog(string path, int maxCommands)
    {
        if (!OS.IsDebugBuild())
            throw new InvalidOperationException("E2EScenario is debug-only.");
        return MatchLogReplay.Replay(ReadLog(path), maxCommands);
    }

    public void PushTestError() => GD.PushError("E2E: erro de teste do log");

    /// <summary>Throws inside a Godot callback: Godot catches it and the game keeps running.</summary>
    public void ThrowInCallback() => throw new InvalidOperationException("E2E: exceção em callback");

    // ── Queries (read-only) ──────────────────────────────────────────────────

    /// <summary>
    /// Everything that defines the current match, as text (Etapa 09D): identity of the GameState
    /// object, seed, turn, phase, players (HP, action, every zone with instance ids in order) and
    /// every board cell (instance, damage, buffs, stun, actions). Two equal fingerprints mean the
    /// match did not change — used to prove the Fusion Atlas is read-only.
    /// </summary>
    public string StateFingerprint()
    {
        var s = State;
        var sb = new System.Text.StringBuilder();
        sb.Append($"obj={System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(s)} seed={GameManager.Instance.Seed} ");
        sb.Append($"turn={s.TurnNumber} phase={s.Phase} current={s.CurrentPlayer} result={s.Result} pending={s.PendingChoice?.AbilityId}\n");

        static string Zone(IEnumerable<CardInstance> cards) =>
            string.Join(",", cards.Select(c => $"{c.InstanceId}:{c.Definition.Id}"));

        foreach (var id in new[] { P1, P2 })
        {
            var p = s.GetPlayer(id);
            sb.Append($"{id} hp={p.LifePoints} action={p.SummonOrFuseActionAvailable}\n");
            sb.Append($"  deck={Zone(p.Deck)}\n  hand={Zone(p.Hand)}\n  grave={Zone(p.Graveyard)}\n");
            sb.Append($"  fusion={Zone(p.FusionZone)}\n  removed={Zone(p.RemovedFromGame)}\n");
            for (var row = 0; row < 2; row++)
            for (var col = 0; col < 5; col++)
            {
                var c = s.Board.GetAt(new BoardPosition(id, row, col));
                if (c is null) continue;
                sb.Append($"  [{row},{col}] {c.InstanceId}:{c.Definition.Id} dmg={c.AccumulatedDamage} " +
                          $"buff={c.PowerBuffs} debuff={c.PowerDebuffs} stun={c.IsStunned} move={c.CanMove} atk={c.CanAttack}\n");
            }
        }
        return sb.ToString();
    }

    public int CurrentPower(int player, int row, int col) =>
        State.Board.GetAt(new BoardPosition((PlayerId)player, row, col))?.CurrentPower ?? -1;

    public int LifePoints(int player) => State.GetPlayer((PlayerId)player).LifePoints;

    public int DeckCount(int player) => State.GetPlayer((PlayerId)player).Deck.Count;

    public int HandCount(int player) => State.GetPlayer((PlayerId)player).Hand.Count;

    public bool CanAttack(int player, int row, int col) =>
        State.Board.GetAt(new BoardPosition((PlayerId)player, row, col))?.CanAttack ?? false;

    /// <summary>Name shown in the CardDetailsPanel, or "" when the panel is hidden.</summary>
    public string DetailsName(Node root)
    {
        var panel = root.FindChildren("*", nameof(Panel), true, false).OfType<CardDetailsPanel>().FirstOrDefault();
        if (panel is null || !panel.Visible) return "";
        return panel.FindChildren("*", nameof(Label), true, false).OfType<Label>().FirstOrDefault()?.Text ?? "";
    }

    /// <summary>
    /// Issue #40: how the details panel draws the illustration. "inteira=sim" when the whole picture
    /// is shown (no cropping: centered fit in an area with the art proportion); "livre=sim" when the
    /// panel stays left of the board and within its height (does not cover HUDs, hand or board).
    /// </summary>
    public string DetailsArtLayout(Node root)
    {
        var panel = root.FindChildren("*", nameof(Panel), true, false).OfType<CardDetailsPanel>().FirstOrDefault();
        if (panel is null || !panel.Visible) return "";
        var art = panel.FindChild("Art", true, false) as TextureRect;
        if (art?.Texture is not { } tex) return "sem arte";

        var area  = art.GetGlobalRect();
        var whole = art.StretchMode == TextureRect.StretchModeEnum.KeepAspectCentered
                 && Mathf.Abs(area.Size.X / area.Size.Y - tex.GetWidth() / (float)tex.GetHeight()) < 0.01f;
        var board = root.GetNode<Control>("MainVBox/BoardHBox/BoardContainer").GetGlobalRect();
        var rect  = panel.GetGlobalRect();
        var clear = rect.End.X < board.Position.X && rect.Position.Y >= board.Position.Y - 8 && rect.End.Y <= board.End.Y + 8;
        return $"inteira={(whole ? "sim" : "não")} livre={(clear ? "sim" : "não")} " +
               $"arte={System.IO.Path.GetFileNameWithoutExtension(tex.ResourcePath)} área={area.Size.X:0}x{area.Size.Y:0}";
    }

    /// <summary>Issue #39: effect text (what the ability does) in the side details panel.</summary>
    public string DetailsEffect(Node root)
    {
        var panel = root.FindChildren("*", nameof(Panel), true, false).OfType<CardDetailsPanel>().FirstOrDefault();
        if (panel is null || !panel.Visible) return "";
        return (panel.FindChild("Effect", true, false) as Label)?.Text ?? "";
    }

    /// <summary>
    /// Issue #39: what the fusion preview details column shows — "" when hidden, "placeholder"
    /// before a mixed-fusion choice, otherwise "name | effect".
    /// </summary>
    public string PreviewDetails(Node root)
    {
        var column = root.FindChild("ResultDetails", true, false) as Control;
        if (column is null || !column.IsVisibleInTree()) return "";
        var view = column.GetChildren().OfType<CardDetailsView>().First();
        if (!view.Visible) return "placeholder";
        var name   = (view.FindChild("Name",   true, false) as Label)?.Text ?? "";
        var effect = (view.FindChild("Effect", true, false) as Label)?.Text ?? "";
        return $"{name} | {effect}";
    }

    /// <summary>
    /// Issue #39: every Core ability has a PT-BR name and effect, and no catalog card shows an
    /// unreplaced value placeholder. Returns "habilidades=N sem_texto=K placeholders=M".
    /// </summary>
    public string AbilityTextCoverage()
    {
        var missing = AbilityRegistry.All.Keys.Count(id => !CardGame.Godot.UI.AbilityTexts.Has(id));
        var leftovers = GameManager.Instance.Catalog.All
            .Select(d => CardGame.Godot.UI.AbilityTexts.Effect(CardInstance.Create(d, P1)))
            .Count(e => e == "" || e.Contains('{'));
        return $"habilidades={AbilityRegistry.All.Count} sem_texto={missing} placeholders={leftovers}";
    }

    /// <summary>PT-BR name and effect of the ability of a catalog card, e.g. a Legendary Mage.</summary>
    public string AbilityTextFor(string definitionId)
    {
        var card = CardInstance.Create(CatalogDef(definitionId), P1);
        return $"{CardGame.Godot.UI.AbilityTexts.Name(card.Definition.AbilityId)} | {CardGame.Godot.UI.AbilityTexts.Effect(card)}";
    }

    /// <summary>Shows a catalog card in the details panel (to check any art, e.g. a hybrid Legendary).</summary>
    public void PresentDetails(Node root, string definitionId)
    {
        var panel = root.FindChildren("*", nameof(Panel), true, false).OfType<CardDetailsPanel>().First();
        panel.Present(CardInstance.Create(CatalogDef(definitionId), P1));
    }

    public string CardName(int player, int row, int col) =>
        State.Board.GetAt(new BoardPosition((PlayerId)player, row, col))?.Definition.Name ?? "";

    public bool IsStunned(int player, int row, int col) =>
        State.Board.GetAt(new BoardPosition((PlayerId)player, row, col))?.IsStunned ?? false;

    public bool IsOccupied(int player, int row, int col) =>
        !State.Board.IsEmpty(new BoardPosition((PlayerId)player, row, col));

    public int AccumulatedDamage(int player, int row, int col) =>
        State.Board.GetAt(new BoardPosition((PlayerId)player, row, col))?.AccumulatedDamage ?? -1;

    public string PendingAbility() => State.PendingChoice?.AbilityId ?? "";

    /// <summary>Short (8-char) id of the unit at the position, as the match log writes it; "" if empty.</summary>
    public string ShortIdAt(int player, int row, int col) =>
        State.Board.GetAt(new BoardPosition((PlayerId)player, row, col)) is { } c ? Short(c) : "";

    public int TurnNumber() => State.TurnNumber;

    // ── Animation queue (issue #32) ──────────────────────────────────────────

    /// <summary>Animation speed for the run: E2E suites use 0 (instant) unless a scenario tests animations.</summary>
    public void SetAnimationSpeed(float speed) => CardGame.Godot.UI.AnimationSettings.Speed = speed;

    private static CardGame.Godot.UI.AnimationQueue Queue(Node root) =>
        (CardGame.Godot.UI.AnimationQueue)root.FindChild("AnimationQueue", true, false);

    public bool AnimationPlaying(Node root) => Queue(root).IsPlaying;

    public bool AnimationBlockerVisible(Node root) => Queue(root).Visible;

    /// <summary>Enqueues a test step that just waits <paramref name="seconds"/> (a stand-in for a real animation).</summary>
    public void EnqueueTestAnimation(Node root, float seconds)
    {
        var queue = Queue(root);
        queue.Enqueue(new CardGame.Godot.UI.AnimationStep
        {
            Name    = "E2E-teste",
            Animate = () =>
            {
                var tween = queue.CreateTween();
                tween.TweenInterval(seconds);
                return tween;
            },
        });
    }

    /// <summary>
    /// Board cards not back at rest after animations (offsets 4/-4, scale 1, z 0, opaque), as "Cell_i"
    /// names; "" when every card is at rest. Issue #34.
    /// </summary>
    public string CardsNotAtRest(Node root)
    {
        var bad = new List<string>();
        foreach (var node in root.FindChildren("Cell_*", "", true, false))
        {
            if (node is not BoardCell cell || cell.GetCardView() is not { } v) continue;
            bool rest = v.OffsetLeft == 4 && v.OffsetTop == 4 && v.OffsetRight == -4 && v.OffsetBottom == -4
                        && v.Scale == Vector2.One && v.ZIndex == 0 && Mathf.IsEqualApprox(v.Modulate.A, 1f);
            if (!rest) bad.Add(cell.Name);
        }
        return string.Join(",", bad);
    }

    /// <summary>Hand cards still transparent (a draw animation that did not reveal them).</summary>
    public int HiddenHandCards(Node root) =>
        root.GetNode("MainVBox/HandAreaSlot").GetChildren().OfType<CardView>()
            .Count(v => !v.IsQueuedForDeletion() && v.Modulate.A < 0.99f);

    /// <summary>Issue #36: the rotating stun ring is shown on the card in a board cell.</summary>
    public bool StunRingAt(Node root, int cellIndex) =>
        (root.FindChild($"Cell_{cellIndex}", true, false) as BoardCell)?.GetCardView()?.StunRingVisible ?? false;

    /// <summary>Issue #36: opacity of the end-of-game panel (-1 when not shown).</summary>
    public float GameEndAlpha(Node root) =>
        root.GetChildren().OfType<GameEndPanel>().FirstOrDefault() is { Visible: true } panel ? panel.Modulate.A : -1f;
    /// <summary>Leftover effect sprites, numbers or ghosts on the FX layer.</summary>
    public int FxLeftovers(Node root) =>
        root.FindChild("FxLayer", true, false)?.GetChildren().Count(c => !((Node)c).IsQueuedForDeletion()) ?? -1;

    /// <summary>Sends EndPhase for the current player straight to the Core (as the button would).</summary>
    public bool SendEndPhase() =>
        GameManager.Instance.Send(new CardGame.Core.Commands.EndPhaseCommand(State.CurrentPlayer)).IsSuccess;

    // ── Card art (issue #30) ─────────────────────────────────────────────────

    /// <summary>Art file name shown by the CardView in a board cell ("" when empty or hidden).</summary>
    public string ArtAt(Node root, int cellIndex) =>
        (root.FindChild($"Cell_{cellIndex}", true, false) as BoardCell)?.GetCardView()?.ArtName ?? "";

    /// <summary>Art name for a catalog definition id, e.g. "leg-Order-Mage+Zombie-Water" → "legend_mage_zombie".</summary>
    public string ArtNameFor(string definitionId) =>
        GameManager.Instance.Catalog.GetById(definitionId) is { } def ? CardGame.Godot.UI.CardArt.ArtName(def) : "?";

    /// <summary>"cartas=N artes=M sem_arte=K" over the whole catalog; K lists definitions whose art did not load.</summary>
    public string CatalogArtCoverage()
    {
        var all = GameManager.Instance.Catalog.All;
        var missing = all.Where(d => CardGame.Godot.UI.CardArt.ForCard(d) is null).Select(d => d.Id).ToList();
        var names = all.Select(CardGame.Godot.UI.CardArt.ArtName).Distinct().Count();
        return $"cartas={all.Count} artes={names} sem_arte={missing.Count}" +
               (missing.Count > 0 ? " " + string.Join(",", missing.Take(5)) : "");
    }

    public bool HasCardBacks() =>
        CardGame.Godot.UI.CardArt.CardBack(Faction.Order) is not null &&
        CardGame.Godot.UI.CardArt.CardBack(Faction.Destruction) is not null;

    public string GameResult() => State.Result.ToString();

    public int CurrentPlayer() => (int)State.CurrentPlayer;

    /// <summary>Counts board cells under <paramref name="root"/> with the given CellHighlight name.</summary>
    public int CountHighlights(Node root, string highlight)
    {
        var wanted = Enum.Parse<CellHighlight>(highlight);
        return root.FindChildren("*", nameof(Panel), true, false)
            .OfType<BoardCell>()
            .Count(c => c.CurrentHighlight == wanted);
    }

    // ── Helpers ──────────────────────────────────────────────────────────────

    private static GameState State => GameManager.Instance.State;

    private static GameState Reset()
    {
        if (!OS.IsDebugBuild())
            throw new InvalidOperationException("E2EScenario is debug-only.");

        var s = State;
        s.CurrentPlayer = P1;
        s.Phase = TurnPhase.Action;
        s.TurnNumber = 1;
        s.PendingChoice = null;
        s.Player1.SummonOrFuseActionAvailable = true;
        s.Player1.Hand.Clear();
        foreach (var player in new[] { P1, P2 })
            foreach (var (pos, _) in s.Board.GetPlayerCards(player).ToList())
                s.Board.Remove(pos);
        return s;
    }

    private static CardDefinition Def(Faction faction, CardLevel level, string? abilityId = null, Archetype? only = null) =>
        GameManager.Instance.Catalog.All.First(d => d.Faction == faction && d.Level == level
            && (abilityId is null || d.AbilityId == abilityId)
            && (only is null || d.Archetypes.SequenceEqual(new[] { only.Value })));

    private static CardDefinition OrderWarrior() => Def(Faction.Order, CardLevel.Base, only: Archetype.Warrior);
    private static CardDefinition EnemyWarrior() => Def(Faction.Destruction, CardLevel.Base, only: Archetype.Warrior);

    private static CardInstance Hand(GameState s, PlayerId owner, CardDefinition def)
    {
        var card = CardInstance.Create(def, owner);
        s.GetPlayer(owner).Hand.Add(card);
        return card;
    }

    private static CardInstance Place(GameState s, BoardPosition pos, CardDefinition def)
    {
        var card = CardInstance.Create(def, pos.Player);
        card.CanMove = true;
        card.CanAttack = true;
        s.Board.TryPlace(pos, card);
        return card;
    }

    private static string Short(CardInstance c) => c.InstanceId.ToString("N")[..8];
}
