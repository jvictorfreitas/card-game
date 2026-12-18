using Godot;

namespace CardGame.Godot.UI;

/// <summary>
/// One step of the animation queue (DEC-UI-012). The Game Core has already resolved everything;
/// a step only shows it. Start runs first (immediate UI update), then the optional animation plays,
/// then Finish runs (e.g. remove a destroyed card only after it dissolved).
/// </summary>
public sealed class AnimationStep
{
    public required string Name { get; init; }
    public Action? Start { get; init; }
    /// <summary>Builds and returns a running Tween; null = nothing to animate. Not called when instant.</summary>
    public Func<Tween?>? Animate { get; init; }
    public Action? Finish { get; init; }
}

/// <summary>
/// Plays the UI reaction to Core events one step at a time (DEC-UI-012, issue #32).
/// While an animation plays, this full-screen control is shown on top of the scene and takes every
/// click: commands are blocked, and a click skips the current animation (jumps it to its end).
/// Steps enqueued meanwhile — including those caused by a step itself (e.g. auto-resolving an empty
/// pending choice) — run after the current one, in order. With AnimationSettings.Instant, or for steps
/// without animation, the queue drains synchronously inside Enqueue.
/// </summary>
public partial class AnimationQueue : Control
{
    private readonly Queue<AnimationStep> _steps = new();
    private AnimationStep? _current;
    private Tween? _tween;
    private bool _pumping;

    /// <summary>True while an animation is playing (input is blocked).</summary>
    public bool IsPlaying => _tween != null;

    /// <summary>Steps waiting behind the current one.</summary>
    public int Pending => _steps.Count;

    public override void _Ready()
    {
        Name = "AnimationQueue";
        MouseFilter = MouseFilterEnum.Stop;
        Visible = false;
    }

    public void Enqueue(AnimationStep step)
    {
        _steps.Enqueue(step);
        Pump();
    }

    private void Pump()
    {
        if (_pumping || _tween != null) return;   // re-entrant call or animation running: picked up later
        _pumping = true;
        try
        {
            while (_tween == null && _steps.Count > 0)
            {
                var step = _steps.Dequeue();
                step.Start?.Invoke();

                var tween = AnimationSettings.Instant ? null : step.Animate?.Invoke();
                if (tween is null || !tween.IsValid())
                {
                    step.Finish?.Invoke();
                    continue;
                }

                tween.SetSpeedScale(AnimationSettings.Speed);
                tween.Finished += OnTweenFinished;
                _current = step;
                _tween   = tween;
                Visible  = true;
                PlaytestLog.Line("ANIM", $"início {step.Name} (na fila: {_steps.Count})");
            }
        }
        finally
        {
            _pumping = false;
        }
        if (_tween == null) Visible = false;
    }

    private void OnTweenFinished()
    {
        var step = _current;
        _current = null;
        _tween   = null;
        PlaytestLog.Line("ANIM", $"fim {step?.Name}");
        step?.Finish?.Invoke();
        Pump();
    }

    /// <summary>Jumps the current animation to its end; the next step starts normally.</summary>
    public void SkipCurrent()
    {
        if (_tween is not { } tween || !tween.IsValid()) return;
        PlaytestLog.Line("ANIM", $"pulou {_current?.Name}");
        tween.CustomStep(1_000_000);   // runs every tweener to its end and emits Finished
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (@event is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true })
        {
            SkipCurrent();
            AcceptEvent();
        }
    }
}
