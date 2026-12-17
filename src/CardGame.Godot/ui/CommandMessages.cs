namespace CardGame.Godot.UI;

/// <summary>
/// Player-facing PT-BR text for any command rejected by the Game Core (KI-017, UI_INTERACTIONS §12).
/// The Core reports reasons in English; this maps them for display only — no rule is evaluated here.
/// Fusion reasons come from <see cref="FusionMessages"/>.
/// </summary>
public static class CommandMessages
{
    private const string Fallback = "Ação não permitida.";

    private static readonly Dictionary<string, string> Exact = new()
    {
        // Turn engine
        ["The game has ended and no further commands are accepted."] = "A partida terminou.",
        ["A pending target selection must be resolved first."] = "Escolha o alvo da habilidade antes.",
        ["There is no pending target selection."] = "Não há escolha de alvo pendente.",
        ["Invalid target selection."] = "Seleção de alvo inválida.",
        ["Only the active player can end the turn."] = "Só o jogador da vez pode encerrar o turno.",
        ["Only the active player can surrender."] = "Só o jogador da vez pode desistir.",
        ["EndPhase is only allowed during the Action phase."] = "Só é possível encerrar o turno na fase de ação.",

        // Summon
        ["Only the active player can summon."] = "Só o jogador da vez pode invocar.",
        ["Summoning is only allowed during the Action phase."] = "A invocação só é permitida na fase de ação.",
        ["The summon/fuse action has already been used this turn."] = "A ação de invocar/fundir já foi usada neste turno.",
        ["The specified card is not in the player's hand."] = "A carta não está mais na mão.",
        ["Legendary cards cannot be summoned directly."] = "Cartas Lendárias não podem ser invocadas diretamente.",
        ["The target position does not belong to the active player."] = "O destino precisa ser do seu lado do tabuleiro.",
        ["Units must be summoned to the back row (row 0)."] = "Invoque na retaguarda.",
        ["The target position is already occupied."] = "Essa posição já está ocupada.",

        // Move
        ["Movement is only allowed during the Action phase."] = "O movimento só é permitido na fase de ação.",
        ["Only the active player can move."] = "Só o jogador da vez pode mover.",
        ["No unit at the source position."] = "Não há unidade nessa posição.",
        ["The unit does not belong to the active player."] = "Essa unidade não é sua.",
        ["This unit has already moved or cannot move this turn."] = "Essa unidade já se moveu ou não pode se mover neste turno.",
        ["Stunned units cannot move."] = "Unidades atordoadas não podem se mover.",
        ["Units can only move within their own territory."] = "Só é possível mover dentro do seu território.",
        ["Movement must be exactly one orthogonal step."] = "Mova uma casa na horizontal ou na vertical.",
        ["The destination position is already occupied."] = "O destino já está ocupado.",

        // Attack
        ["Attacks are only allowed during the Action phase."] = "O ataque só é permitido na fase de ação.",
        ["Only the active player can attack."] = "Só o jogador da vez pode atacar.",
        ["No unit at the attacker position."] = "Não há unidade atacante nessa posição.",
        ["The attacking unit does not belong to the active player."] = "A unidade atacante não é sua.",
        ["Only units in the front row (or with Range) can attack."] = "Só unidades na linha de frente (ou com Alcance) podem atacar.",
        ["This unit has already attacked or cannot attack this turn."] = "Essa unidade já atacou ou não pode atacar neste turno.",
        ["Stunned units cannot attack."] = "Unidades atordoadas não podem atacar.",
        ["Attack target must belong to the opponent."] = "O alvo precisa ser do adversário.",
        ["Direct attack is not available; the opponent's column is not empty."] = "Ataque direto indisponível: a coluna adversária não está vazia.",
        ["Direct attack must target the opponent's column matching the attacker."] = "O ataque direto é na coluna do atacante.",
        ["Target is out of lateral range (max 1 column distance)."] = "Alvo fora do alcance lateral (no máximo 1 coluna).",
        ["The target is protected by the front row unit in the same column."] = "O alvo está protegido pela unidade da frente na mesma coluna.",
        ["A Taunt unit must be attacked first."] = "Ataque primeiro a unidade com Provocar.",
    };

    public static string ToPortuguese(string? coreMessage)
    {
        if (string.IsNullOrEmpty(coreMessage)) return Fallback;
        if (Exact.TryGetValue(coreMessage, out var pt)) return pt;
        var fusion = FusionMessages.ToPortuguese(coreMessage);
        return fusion == "Fusão inválida." ? Fallback : fusion;
    }
}
