using System.Collections.Generic;
using Godot;
using CardGame.Core.Domain;
using CardGame.Core.Events;

namespace CardGame.Godot;

/// <summary>
/// Game scene controller — stub for 07A.
/// Full implementation in increments 07B–07F.
/// </summary>
public partial class GameScene : Node
{
    public override void _Ready()
    {
        var state = GameManager.Instance.State;

        GD.Print($"[GameScene 07A] Turn={state.TurnNumber}  CurrentPlayer={state.CurrentPlayer}");
        GD.Print($"[GameScene 07A] P1 HP={state.Player1.LifePoints}  Hand={state.Player1.Hand.Count}  Deck={state.Player1.Deck.Count}");
        GD.Print($"[GameScene 07A] P2 HP={state.Player2.LifePoints}  Hand={state.Player2.Hand.Count}  Deck={state.Player2.Deck.Count}");

        // Subscribe to future events (will be wired to visual components in 07B–07E)
        GameManager.Instance.EventsDispatched += OnEventsDispatched;
    }

    public override void _ExitTree()
    {
        // Unsubscribe to prevent dangling handlers
        if (GameManager.Instance is not null)
            GameManager.Instance.EventsDispatched -= OnEventsDispatched;
    }

    private void OnEventsDispatched(IReadOnlyList<GameEvent> events)
    {
        foreach (var ev in events)
            GD.Print($"[GameScene 07A] Event: {ev}");
    }

    // Called by BackToMenuButton (stub — not wired yet in 07A)
    private void _OnBackToMenuPressed()
    {
        GameManager.Instance.ClearSubscriptions();
        GetTree().ChangeSceneToFile("res://scenes/MainMenu.tscn");
    }
}
