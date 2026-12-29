// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

namespace TCGEngine.Core;

/// <summary>Kinds of decision a card or the engine can ask a player to make.</summary>
public enum DecisionKind
{
    ChooseTarget = 0,
    ChooseCard = 1,
    ChooseOne = 2,
    ChooseAmount = 3,
    YesNo = 4,
    OrderCards = 5,
    SelectAttackers = 6,
    SelectBlockers = 7,
    ChooseReplacementEffect = 8,
    ChooseMode = 9,
    AssignDamage = 10,
    ChooseColor = 11,

    /// <summary>
    /// Choose how to pay a cost, or refuse to (CR 601.2a, 202.3b, 608).
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>A kind of its own, because it is a different shape of question.</b> Every other kind
    /// asks the player to pick from a list of things that exist - a card, a mode, a target. This
    /// one asks the player to describe something that does not exist yet: a combination of mana,
    /// or the answer "I cannot pay this and I am cancelling". No other option list can carry
    /// that, and a YesNo cannot carry the combinations.
    /// </para>
    /// <para>
    /// <b>The refusal is part of the question.</b> A player who cannot or will not pay must be
    /// able to say so, and the spell goes back to their hand with the mana they produced still in
    /// their pool. Without the refusal in the options there is no way to express it, and a
    /// player who changed their mind has no way to say so.
    /// </para>
    /// </remarks>
    PayMana = 12,
    ChooseBlockerPiles = 13,
}

public static class DecisionOptions
{
    /// <summary>
    /// The option id that means "I decline", whatever the question was.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>In the core, because a policy that has to know it would have to know the game.</b> The
    /// bots project lives in its own assembly and references Core and the modules; a
    /// <c>ChoicePolicy</c> that reached into one game module for one constant would be a game-specific
    /// name in a game-agnostic file, and the second game with a payment question would either
    /// duplicate the constant or import this one and depend on that module to read it.
    /// </para>
    /// <para>
    /// <b>One id for every kind, and that is the point.</b> "I decline" is the same answer to
    /// "do you want to pay?" and to "do you want to take this?" - a policy that has to recognise
    /// it per question is a policy with a rule per question, and the refusal it cannot recognise
    /// is the one it picks by accident.
    /// </para>
    /// </remarks>
    public const string Decline = "decline";

    /// <summary>
    /// The option id that leaves a payment to the server: it uses the payer's own sources until the cost is paid.
    /// </summary>
    /// <remarks>
    /// Offered beside the sources themselves, for a server whose costs are paid one source at a time. A client may
    /// start such a question with this answer chosen, because it is what a player means who just confirms.
    /// </remarks>
    public const string AutoPay = "auto-pay";
}

/// <summary>One selectable option inside a decision.</summary>
public sealed record DecisionOption(
    string Id,
    string Label,
    CardInstanceId? Card = null,
    int Amount = 0,
    bool Enabled = true,
    string? Group = null)
{
    /// <summary>Catalogue key of the option's text when the sender has one; the received English label stays the fallback.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? LabelKey { get; init; }

    /// <summary>The values <see cref="LabelKey"/> is filled with, as received.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<string>? LabelArgs { get; init; }
}

/// <summary>
/// A pending decision. Created by the server, sent to exactly one player, and blocks the match
/// until answered. The request never leaves the server for anyone else.
/// </summary>
public sealed class DecisionRequest
{
    public DecisionRequest(
        DecisionId id,
        PlayerId player,
        DecisionKind kind,
        string prompt,
        IReadOnlyList<DecisionOption> options,
        int minSelections = 1,
        int maxSelections = 1,
        string? abilityId = null)
    {
        Id = id;
        Player = player;
        Kind = kind;
        Prompt = prompt;
        Options = options;
        MinSelections = Math.Max(0, minSelections);
        MaxSelections = Math.Max(MinSelections, maxSelections);
        AbilityId = abilityId;
    }

    public DecisionId Id { get; }

    public PlayerId Player { get; }

    public DecisionKind Kind { get; }

    public string Prompt { get; }

    public IReadOnlyList<DecisionOption> Options { get; }

    public int MinSelections { get; }

    public int MaxSelections { get; }

    /// <summary>Set when the decision belongs to an ability, so the answer can be validated against it.</summary>
    public string? AbilityId { get; }

    public bool RequiresOrdering { get; init; }

    /// <summary>
    /// Where the chosen cards end up, for a decision that moves cards.
    /// </summary>
    /// <remarks>
    /// The effect that asked has already resolved by the time the answer arrives, so the answer still
    /// has to land somewhere and the request is the only thing left that knows. A client needs this
    /// too: showing "search your library" and then putting the card on the battlefield without being
    /// told so would be a UI inventing a rules outcome.
    /// Null when the decision does not move cards.
    /// </remarks>
    public ZoneId? MoveToZone { get; init; }

    /// <summary>Whether a card arriving in <see cref="MoveToZone"/> arrives tapped.</summary>
    public bool TapOnArrival { get; init; }
}

/// <summary>The player's answer to a <see cref="DecisionRequest"/>.</summary>
public sealed record DecisionAnswer(DecisionId Id, IReadOnlyList<string> SelectedOptionIds);

/// <summary>Outcome of validating an answer: a rejection is never a crash, always a structured result.</summary>
public sealed record DecisionValidation(bool Success, string? Error)
{
    public static readonly DecisionValidation Ok = new(true, null);

    public static DecisionValidation Fail(string error) => new(false, error);
}
