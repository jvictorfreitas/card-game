namespace CardGame.Godot.UI;

/// <summary>
/// Player-facing PT-BR text for fusion rejections (KI-005). The Game Core reports reasons in
/// English (coding standards: identifiers in English, interface text in Portuguese); this maps
/// them for display only — no rule is evaluated here.
/// </summary>
public static class FusionMessages
{
    private static readonly Dictionary<string, string> Exact = new()
    {
        ["The game has ended."] = "A partida terminou.",
        ["Only the active player can fuse."] = "Só o jogador da vez pode fundir.",
        ["Fusion is only allowed during the Action phase."] = "A fusão só é permitida na fase de ação.",
        ["The summon/fuse action has already been used this turn."] = "A ação de invocar/fundir já foi usada neste turno.",
        ["A card instance cannot be used as both fusion materials."] = "Escolha duas cartas diferentes.",
        ["Material 1 was not found in the expected zone."] = "O Material 1 não está mais disponível.",
        ["Material 2 was not found in the expected zone."] = "O Material 2 não está mais disponível.",
        ["Legendary cards cannot be used as fusion materials."] = "Cartas Lendárias não podem ser usadas como material.",
        ["Both fusion materials must belong to the same faction."] = "Os materiais precisam ser da mesma facção.",
        ["Base+Base fusion requires matching elements."] = "Base + Base exige o mesmo elemento.",
        ["Choose the result archetype: these materials can produce more than one Advanced card."] = "Escolha qual Avançada a fusão vai criar.",
        ["A result archetype can only be chosen in a Base+Base fusion."] = "Só a fusão Base + Base permite escolher o resultado.",
        ["The chosen result archetype must be the archetype of one of the materials."] = "O resultado precisa ter o arquétipo de um dos materiais.",
        ["Invalid level combination for fusion."] = "Combinação de níveis inválida para fusão.",
        ["Target position must belong to the active player."] = "O destino precisa ser do seu lado do tabuleiro.",
        ["Hand+Hand fusion result must be placed in the back row."] = "Fusão mão + mão vai para a retaguarda.",
        ["Target position is already occupied."] = "Não há posição livre na retaguarda.",
        ["Board+Hand fusion result must be placed at the board material's position."] = "O resultado fica na posição do material em campo.",
        ["Hand+Board fusion result must be placed at the board material's position."] = "O resultado fica na posição do material em campo.",
        ["Board+Board fusion result must be placed at one of the two material positions (DEC-FUS-002)."] = "O resultado fica em uma das posições dos materiais.",
    };

    public static string ToPortuguese(string? coreMessage)
    {
        if (string.IsNullOrEmpty(coreMessage)) return "Fusão inválida.";
        if (Exact.TryGetValue(coreMessage, out var pt)) return pt;
        if (coreMessage.StartsWith("Elements ") && coreMessage.EndsWith(" are incompatible for fusion."))
            return "Os elementos dos materiais são incompatíveis.";
        return "Fusão inválida.";
    }
}
