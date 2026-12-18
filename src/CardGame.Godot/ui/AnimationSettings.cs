using Godot;

namespace CardGame.Godot.UI;

/// <summary>
/// Animation speed (DEC-UI-012): 1 = normal, 2 = twice as fast, 0 = instant (no animation at all).
/// Read once from user://settings.cfg, section [animacao], key velocidade; default 1.
/// Automated tests set it to 0 so they never wait for animations.
/// </summary>
public static class AnimationSettings
{
    public const string ConfigPath = "user://settings.cfg";

    private static float? _speed;

    public static float Speed
    {
        get => _speed ??= Load();
        set => _speed = Mathf.Max(0f, value);
    }

    /// <summary>True when animations are disabled: every step applies at once.</summary>
    public static bool Instant => Speed <= 0f;

    private static float Load()
    {
        var config = new ConfigFile();
        if (config.Load(ConfigPath) != Error.Ok) return 1f;
        return Mathf.Max(0f, config.GetValue("animacao", "velocidade", 1f).AsSingle());
    }
}
