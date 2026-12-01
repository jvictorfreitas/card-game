using CardGame.Core.Events;

namespace CardGame.Core.Services;

public sealed record CommandResult
{
    public bool IsSuccess { get; init; }
    public string? Error { get; init; }
    public IReadOnlyList<GameEvent> Events { get; init; } = Array.Empty<GameEvent>();

    public static CommandResult Ok(params GameEvent[] events) =>
        new() { IsSuccess = true, Events = events };

    public static CommandResult Fail(string error) =>
        new() { IsSuccess = false, Error = error };
}
