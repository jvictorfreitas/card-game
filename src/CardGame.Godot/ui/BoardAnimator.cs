using Godot;
using CardGame.Godot.Components;

namespace CardGame.Godot.UI;

/// <summary>
/// Builds the action animations of Phase 3 (DEC-UI-012, issue #34). Every method returns a running
/// Tween for the AnimationQueue; none reads or changes game state — callers pass in what the Core
/// already resolved and do the final UI update in the step's Finish (so a skipped or instant step
/// ends in the same place). Board cards are animated in place (BoardCell is not a container) with a
/// raised ZIndex so they pass over neighbouring cells; effects, numbers and ghosts go to the FX layer.
/// </summary>
public sealed class BoardAnimator
{
    // Match-speed durations (DEC-UI-012); the queue scales them by AnimationSettings.Speed.
    public const float SummonTime      = 0.35f;
    public const float MoveTime        = 0.25f;
    public const float LungeTime       = 0.22f;
    public const float ImpactHold      = 0.18f;
    public const float ReturnTime      = 0.22f;
    public const float RetaliationTime = 0.25f;
    public const float DestroyTime     = 0.5f;
    public const float PlayerHitTime   = 0.45f;
    public const float DrawTime        = 0.35f;
    public const float DrawStagger     = 0.08f;

    /// <summary>Resting offset of a CardView inside its BoardCell (BoardCell.PlaceCard).</summary>
    public static readonly Vector2 Rest = new(4, 4);

    private const int RaisedZ = 10;

    private readonly Control _fx;

    /// <param name="fxLayer">Full-screen, click-through layer drawn above the board.</param>
    public BoardAnimator(Control fxLayer) => _fx = fxLayer;

    // ── Actions ───────────────────────────────────────────────────────────────

    /// <summary>The new board card flies from where it was in the hand (or fades in without one).</summary>
    public Tween Summon(CardView view, Vector2? fromGlobal)
    {
        var tween = _fx.CreateTween();
        view.ZIndex = RaisedZ;
        if (fromGlobal is { } from)
        {
            view.Position = Rest + (from - view.GlobalPosition);
            view.Scale = new Vector2(0.9f, 0.9f);
            tween.SetParallel();
            tween.TweenProperty(view, "position", Rest, SummonTime)
                 .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
            tween.TweenProperty(view, "scale", Vector2.One, SummonTime);
            tween.SetParallel(false);
        }
        else
        {
            view.Modulate = new Color(view.Modulate, 0f);
            tween.TweenProperty(view, "modulate:a", 1f, SummonTime);
        }
        tween.TweenCallback(Callable.From(() => Lower(view)));
        return tween;
    }

    /// <summary>The card slides from the origin cell (offset relative to its new cell).</summary>
    public Tween Move(CardView view, Vector2 fromOffset)
    {
        view.ZIndex = RaisedZ;
        view.Position = Rest + fromOffset;
        var tween = _fx.CreateTween();
        tween.TweenProperty(view, "position", Rest, MoveTime)
             .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.InOut);
        tween.TweenCallback(Callable.From(() => Lower(view)));
        return tween;
    }

    /// <summary>
    /// Attacker lunges toward the target cell, <paramref name="impact"/> runs at the hit (re-render,
    /// numbers, effects), the attacker returns, then <paramref name="retaliation"/> (if any) runs.
    /// </summary>
    public Tween Attack(CardView? attacker, Control attackerCell, Control targetCell,
                        Action impact, Action? retaliation)
    {
        var tween = _fx.CreateTween();
        if (attacker is not null)
        {
            attacker.ZIndex = RaisedZ;
            var reach = (targetCell.GlobalPosition - attackerCell.GlobalPosition) * 0.6f;
            tween.TweenProperty(attacker, "position", Rest + reach, LungeTime)
                 .SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.In);
        }
        tween.TweenCallback(Callable.From(impact));
        tween.TweenInterval(ImpactHold);
        if (attacker is not null)
            tween.TweenProperty(attacker, "position", Rest, ReturnTime)
                 .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        if (retaliation is not null)
        {
            tween.TweenCallback(Callable.From(retaliation));
            tween.TweenInterval(RetaliationTime);
        }
        if (attacker is not null)
            tween.TweenCallback(Callable.From(() => Lower(attacker)));
        return tween;
    }

    /// <summary>The card shrinks and fades out over a puff of smoke.</summary>
    public Tween Destroy(CardView view, Vector2 center)
    {
        view.ZIndex = RaisedZ;
        view.PivotOffset = view.Size / 2;
        Effect("destroy", center, view.Size.X * 1.8f, DestroyTime + 0.2f);
        var tween = _fx.CreateTween().SetParallel();
        tween.TweenProperty(view, "modulate:a", 0f, DestroyTime);
        tween.TweenProperty(view, "scale", new Vector2(0.7f, 0.7f), DestroyTime)
             .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
        return tween;
    }

    /// <summary>The player's HUD shakes and shows the damage taken.</summary>
    public Tween PlayerHit(Control hud, Vector2 numberAt, int amount)
    {
        Shake(hud, 8f);
        FloatingText($"-{amount}", UITheme.LogDamage, numberAt, 34);
        var tween = _fx.CreateTween();
        tween.TweenInterval(PlayerHitTime);
        return tween;
    }

    /// <summary>
    /// After "Estou pronto": face-down cards fly from the deck to each drawn card's slot in the hand,
    /// then the card is revealed. Targets are read every frame, so the hand layout may settle meanwhile.
    /// </summary>
    public Tween? Draw(IReadOnlyList<CardView> views, Rect2 deckRect, Texture2D? back)
    {
        if (views.Count == 0) return null;
        var tween = _fx.CreateTween().SetParallel();
        for (int i = 0; i < views.Count; i++)
        {
            var view = views[i];
            view.Modulate = new Color(view.Modulate, 0f);
            var ghost = new TextureRect
            {
                Texture     = back,
                ExpandMode  = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                MouseFilter = Control.MouseFilterEnum.Ignore,
                Size        = deckRect.Size,
                Visible     = false,
            };
            _fx.AddChild(ghost);
            ghost.GlobalPosition = deckRect.Position;

            float delay = i * DrawStagger;
            tween.TweenCallback(Callable.From(() => ghost.Visible = true)).SetDelay(delay);
            tween.TweenMethod(Callable.From<float>(p =>
            {
                if (!GodotObject.IsInstanceValid(view)) return;
                ghost.GlobalPosition = deckRect.Position.Lerp(view.GlobalPosition, p);
                ghost.Size           = deckRect.Size.Lerp(view.Size, p);
            }), 0f, 1f, DrawTime).SetDelay(delay)
                 .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
            tween.TweenCallback(Callable.From(() =>
            {
                ghost.QueueFree();
                if (GodotObject.IsInstanceValid(view)) view.Modulate = new Color(view.Modulate, 1f);
            })).SetDelay(delay + DrawTime);
        }
        return tween;
    }

    // ── Abilities and states (Phase 4, issue #36) ─────────────────────────────

    public const float StunTime     = 0.45f;
    public const float HealTime     = 0.5f;
    public const float AbilityHit   = 0.15f;
    public const float AbilityTime  = 0.45f;
    public const float TriggerTime  = 0.35f;
    public const float FuseGather   = 0.45f;
    public const float FuseReveal   = 0.35f;
    public const float DiscardTime  = 0.5f;
    public const float BannerSlide  = 0.25f;
    public const float BannerHold   = 0.6f;
    public const float GameEndTime  = 0.6f;

    /// <summary>Ring of stun energy and a "Atordoado" word over the card; the card pulses.</summary>
    public Tween Stun(CardView view, Vector2 center)
    {
        Effect("stun", center, view.Size.X * 1.6f, StunTime + 0.2f, new Color("#C8A0FF"));
        FloatingText("Atordoado", new Color("#C8A0FF"), center, 22);
        return Pulse(view, 1.1f, StunTime);
    }

    /// <summary>
    /// Effect + floating number at a card; <paramref name="hit"/> runs at the hit (re-render).
    /// Used for healing (green "+N") and ability damage ("-N", with a shake).
    /// </summary>
    public Tween Burst(CardView? view, Vector2 center, float size, string fx, Color? tint,
                       string text, Color textColor, bool shake, Action hit, float duration)
    {
        var tween = _fx.CreateTween();
        Effect(fx, center, size * 1.5f, duration + 0.15f, tint);
        tween.TweenInterval(AbilityHit);
        tween.TweenCallback(Callable.From(() =>
        {
            hit();
            FloatingText(text, textColor, center);
            if (shake && view is not null && GodotObject.IsInstanceValid(view)) Shake(view);
        }));
        tween.TweenInterval(Math.Max(0.05f, duration - AbilityHit));
        return tween;
    }

    /// <summary>The ability's source card pulses and the ability name floats above it.</summary>
    public Tween AbilityTriggered(CardView view, Vector2 center, string abilityName)
    {
        FloatingText(abilityName, UITheme.LogAbility, center - new Vector2(0, view.Size.Y * 0.35f), 20);
        return Pulse(view, 1.08f, TriggerTime);
    }

    /// <summary>
    /// Fusion: ghosts of the materials (their art, where they were) converge on the result cell and
    /// fade into a spiral, then the result card appears with a pop.
    /// </summary>
    public Tween Fuse(IReadOnlyList<(Texture2D? Art, Rect2 Rect)> materials, CardView result, Vector2 center)
    {
        var tween = _fx.CreateTween();
        result.ZIndex = RaisedZ;
        result.PivotOffset = result.Size / 2;
        result.Modulate = new Color(result.Modulate, 0f);
        result.Scale = new Vector2(0.6f, 0.6f);

        var ghosts = new List<TextureRect>();
        foreach (var (art, rect) in materials)
        {
            var ghost = new TextureRect
            {
                Texture     = art,
                ExpandMode  = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
                MouseFilter = Control.MouseFilterEnum.Ignore,
                Size        = rect.Size,
                PivotOffset = rect.Size / 2,
            };
            _fx.AddChild(ghost);
            ghost.GlobalPosition = rect.Position;
            ghosts.Add(ghost);
        }

        tween.SetParallel();
        foreach (var ghost in ghosts)
        {
            var target = center - ghost.Size / 2 - _fx.GlobalPosition;
            tween.TweenProperty(ghost, "position", target, FuseGather)
                 .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.In);
            tween.TweenProperty(ghost, "scale", new Vector2(0.5f, 0.5f), FuseGather);
            tween.TweenProperty(ghost, "modulate:a", 0.3f, FuseGather).SetEase(Tween.EaseType.In);
        }
        tween.SetParallel(false);
        tween.TweenCallback(Callable.From(() =>
        {
            foreach (var g in ghosts) g.QueueFree();
            Effect("fusion", center, result.Size.X * 2.2f, FuseReveal + 0.35f);
        }));
        tween.TweenProperty(result, "modulate:a", 1f, FuseReveal);
        tween.Parallel().TweenProperty(result, "scale", Vector2.One, FuseReveal)
             .SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
        tween.TweenCallback(Callable.From(() => Lower(result)));
        return tween;
    }

    /// <summary>A discarded card (its art, or the face-down back for a hidden hand) burns and fades.</summary>
    public Tween Discard(Texture2D? texture, Rect2 rect)
    {
        var ghost = new TextureRect
        {
            Texture     = texture,
            ExpandMode  = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            Size        = rect.Size,
        };
        _fx.AddChild(ghost);
        ghost.GlobalPosition = rect.Position;
        Effect("fire", rect.GetCenter(), rect.Size.Y * 1.3f, DiscardTime + 0.2f);

        var tween = _fx.CreateTween().SetParallel();
        tween.TweenProperty(ghost, "modulate", new Color(1f, 0.45f, 0.2f, 0f), DiscardTime)
             .SetEase(Tween.EaseType.In);
        tween.TweenProperty(ghost, "position:y", ghost.Position.Y - 24, DiscardTime);
        tween.Chain().TweenCallback(Callable.From(ghost.QueueFree));
        return tween;
    }

    /// <summary>"Turno N — Jogador X" strip that slides across the middle of the screen.</summary>
    public Tween TurnBanner(string text)
    {
        var screen = _fx.Size;
        var strip = new PanelContainer { Name = "TurnBanner", MouseFilter = Control.MouseFilterEnum.Ignore };
        var style = new StyleBoxFlat { BgColor = new Color(UITheme.BgDeep, 0.85f) };
        style.BorderWidthTop = style.BorderWidthBottom = 2;
        style.BorderColor = UITheme.LogAbility;
        style.ContentMarginTop = style.ContentMarginBottom = 14;
        strip.AddThemeStyleboxOverride("panel", style);
        var label = new Label
        {
            Text = text,
            HorizontalAlignment = HorizontalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        label.AddThemeFontSizeOverride("font_size", 36);
        label.AddThemeColorOverride("font_color", UITheme.TextPrimary);
        label.AddThemeColorOverride("font_outline_color", Colors.Black);
        label.AddThemeConstantOverride("outline_size", 6);
        strip.AddChild(label);
        _fx.AddChild(strip);
        strip.Size = new Vector2(screen.X, 0);
        strip.ResetSize();
        strip.Size = new Vector2(screen.X, strip.Size.Y);
        var y = (screen.Y - strip.Size.Y) / 2;
        strip.Position = new Vector2(-screen.X, y);

        var tween = _fx.CreateTween();
        tween.TweenProperty(strip, "position:x", 0f, BannerSlide)
             .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        tween.TweenInterval(BannerHold);
        tween.TweenProperty(strip, "position:x", screen.X, BannerSlide)
             .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.In);
        tween.TweenCallback(Callable.From(strip.QueueFree));
        return tween;
    }

    /// <summary>The end-of-game panel fades in.</summary>
    public Tween GameEnd(Control panel)
    {
        panel.Modulate = new Color(panel.Modulate, 0f);
        var tween = _fx.CreateTween();
        tween.TweenProperty(panel, "modulate:a", 1f, GameEndTime).SetEase(Tween.EaseType.Out);
        return tween;
    }

    /// <summary>Scale up and back around the card's center.</summary>
    private Tween Pulse(CardView view, float peak, float duration)
    {
        view.ZIndex = RaisedZ;
        view.PivotOffset = view.Size / 2;
        var tween = _fx.CreateTween();
        tween.TweenProperty(view, "scale", new Vector2(peak, peak), duration / 2)
             .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
        tween.TweenProperty(view, "scale", Vector2.One, duration / 2)
             .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
        tween.TweenCallback(Callable.From(() => Lower(view)));
        return tween;
    }

    /// <summary>Effect texture name for an element (fx_fire, fx_water, fx_earth, fx_air).</summary>
    public static string ElementFx(CardGame.Core.Domain.Element element) => element.ToString().ToLowerInvariant();

    // ── Pieces (fire-and-forget: not part of the step's duration) ─────────────

    /// <summary>Additive effect sprite (fx_{name}) that grows and fades at a point.</summary>
    public void Effect(string name, Vector2 center, float size, float duration = 0.45f, Color? tint = null)
    {
        if (CardArt.Effect(name) is not { } texture) return;
        var sprite = new TextureRect
        {
            Texture     = texture,
            ExpandMode  = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            Modulate    = tint ?? Colors.White,
            Material    = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add },
        };
        _fx.AddChild(sprite);
        // Grows by resizing around the center (no Scale/pivot: scaled sprites ended off-center)
        void Grow(float factor)
        {
            sprite.Size           = new Vector2(size, size) * factor;
            sprite.GlobalPosition = center - sprite.Size / 2;
        }
        Grow(0.6f);
        var tween = _fx.CreateTween().SetParallel();
        tween.TweenMethod(Callable.From<float>(Grow), 0.6f, 1.15f, duration)
             .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        tween.TweenProperty(sprite, "modulate:a", 0f, duration).SetEase(Tween.EaseType.In);
        tween.Chain().TweenCallback(Callable.From(sprite.QueueFree));
    }

    /// <summary>Number or word that floats up and fades.</summary>
    public void FloatingText(string text, Color color, Vector2 center, int fontSize = 26)
    {
        var label = new Label
        {
            Text = text,
            HorizontalAlignment = HorizontalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        label.AddThemeFontSizeOverride("font_size", fontSize);
        label.AddThemeColorOverride("font_color", color);
        label.AddThemeColorOverride("font_outline_color", Colors.Black);
        label.AddThemeConstantOverride("outline_size", 6);
        _fx.AddChild(label);
        label.ResetSize();
        label.GlobalPosition = center - label.Size / 2;
        var tween = _fx.CreateTween().SetParallel();
        tween.TweenProperty(label, "position:y", label.Position.Y - 48, 0.9f)
             .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        tween.TweenProperty(label, "modulate:a", 0f, 0.9f).SetEase(Tween.EaseType.In);
        tween.Chain().TweenCallback(Callable.From(label.QueueFree));
    }

    /// <summary>Quick horizontal shake that ends exactly where it started.</summary>
    public void Shake(Control target, float strength = 6f)
    {
        var basePos = target.Position;
        var tween = _fx.CreateTween();
        foreach (var dx in new[] { strength, -strength, strength * 0.6f, -strength * 0.6f })
            tween.TweenProperty(target, "position", basePos + new Vector2(dx, 0), 0.04f);
        tween.TweenProperty(target, "position", basePos, 0.04f);
    }

    private static void Lower(CardView view)
    {
        if (GodotObject.IsInstanceValid(view)) view.ZIndex = 0;
    }
}
