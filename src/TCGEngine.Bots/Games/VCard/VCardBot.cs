// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;
using TCGEngine.Games.VCard;

namespace TCGEngine.Bots;

/// <summary>
/// A bot that plays VCard through the ordinary rules engine, from the seat's own view.
/// </summary>
/// <remarks>
/// <para>
/// <b>The same contract as every other bot</b> (see <see cref="ITcgBot"/>): it returns one of the offers the
/// engine made to its seat, or null to pass, and never overrides a rule. Rooms use the observation interfaces
/// (<see cref="IPlayerViewActionBot"/>, <see cref="IPlayerViewDecisionBot"/>); the full-state method is kept for
/// callers that only have offers.
/// </para>
/// <para>
/// <b>What it plays, and why that is enough for this build.</b> The VCard rules here decide combat by the
/// Active VTuber's Power Level (7.2.0.2, 7.3.0.1); printed card text is not executed yet. So the moves that
/// matter are exactly the ones the rules count: a VTuber in the Active Spot, evolving it (PL8 to PL9 to PL10,
/// 4.1.1.3b - the PL8 to PL9 step also draws a card, 4.1.1.5b), a Mascot of the Active VTuber's element (+1,
/// 4.1.2.5), and VTubers on the Backstage, which decide a tied combat (7.3.1.x). Supports and a World are
/// played after those, because they cost nothing and a player who holds them forever looks broken; a World
/// already on the table is not replaced, because replacing it changes nothing the rules read.
/// </para>
/// <para>
/// <b>Everything it reads is in the view.</b> A disclosed card's <see cref="CardView.Types"/> carries the
/// VCard kind and element, and its <see cref="CardView.Power"/> carries the Power Level the rules project
/// (<see cref="VCardRules.GetCardStatsForView"/>), so the bot needs neither the catalogue nor hidden state.
/// The only evolution it considers is one the engine offered, so it cannot pick an illegal line.
/// </para>
/// <para>
/// <b>A question asked to its seat is its move.</b> Rooms ask <see cref="DecideDecision"/> first, but a driver that
/// only calls <see cref="DecideAction"/> (the lesson screen for its sparring seat, a test playing a human seat the
/// bot's way) would stand on a question with no offer to pass: while a card effect waits for an answer the rules offer
/// nothing (4.6.4.7). So <see cref="DecideAction"/> returns the answer to the seat's own open question as an
/// <see cref="ApplyDecisionAction"/> - the one exception to "an exact offer of the view", and one the engine accepts
/// through Submit like any answer.
/// </para>
/// </remarks>
public sealed partial class VCardBot : ITcgBot, IPlayerViewActionBot, IPlayerViewDecisionBot
{
    private readonly BotDifficulty _difficulty;
    private readonly Random? _random;

    public VCardBot(BotDifficulty difficulty = BotDifficulty.Normal, int? seed = null)
    {
        _difficulty = difficulty;

        // Ties between equally good plays, and the Casual bot's occasional wild pick: with a seed both are
        // deterministic, so a seeded match replays the same.
        _random = seed.HasValue ? new Random(seed.Value) : null;
    }

    public string Name => $"VCard ({_difficulty})";

    /// <summary>
    /// What the bot knows about one disclosed card: its VCard kind, element and Power Level, and whether its printed
    /// effect runs (the <c>vcard:effect-supported</c> keyword of <see cref="VCardRules.GetCardKeywordsForView"/>).
    /// </summary>
    private readonly record struct Known(string Kind, string? Element, int Level, bool EffectRuns = false, string? EffectType = null);

    /// <summary>The seat's board as far as it matters for a choice.</summary>
    private sealed record Board(
        IReadOnlyDictionary<CardInstanceId, Known> Cards,
        Known? Active,
        bool HasMascot,
        bool WorldTaken,
        Known? Mascot = null,
        IReadOnlyList<CardInstanceId>? Hand = null,
        IReadOnlyList<CardInstanceId>? ActiveIds = null);

    public GameAction? DecideAction(PlayerView view)
    {
        ArgumentNullException.ThrowIfNull(view);

        if (view.Outcome is null && view.Viewer.IsValid && view.PendingDecisions.Count > 0)
        {
            // The view carries only this seat's questions (PlayerView filters them by player).
            var question = view.PendingDecisions[0];
            if (DecideDecision(view, question.Id) is not { } answer)
                return null;
            var request = new DecisionRequest(question.Id, view.Viewer, question.Kind, question.Prompt, question.Options,
                question.MinSelections, question.MaxSelections) { RequiresOrdering = question.RequiresOrdering };
            return new ApplyDecisionAction(request, answer) { Player = view.Viewer };
        }

        if (view.Outcome is not null || !view.Viewer.IsValid
            || view.Players.Count(player => player.Id == view.Viewer) != 1
            || view.Players.Any(player => player.Id == view.Viewer && player.HasLost))
            return null;

        var offers = view.LegalActions.Where(offer => offer.Action.Player == view.Viewer).ToArray();
        // Hard (and Ultra, VCard's strongest level) adds its own judgement (VCardBot.Hard.cs); Casual and Normal never
        // take this branch.
        if (_difficulty is BotDifficulty.Hard or BotDifficulty.Ultra)
            return ChooseHard(offers, view);
        return Choose(offers, Observe(view));
    }

    /// <summary>
    /// Answers every question the VCard rules ask: targets, board spots, yes/no for "may" (4.5.2.7), cards to
    /// discard or to take from the deck, the Backstage VTuber that moves up after combat (7.4.1.2) and the
    /// discard down to seven (7.4.1.4) - and, since rules version 10, the Board Setup (6.1.1.5a).
    /// </summary>
    /// <remarks>
    /// <para>
    /// The rules order every option list best-first for the asked player (their own VTuber first for a bonus, the
    /// opponent's first for a penalty, the strongest Backstage VTuber first to move up, "Yes" before "No"), so the
    /// first options as many as the question requires is a sound answer and never an illegal one; a question the
    /// view does not carry answers null, which the engine treats as no answer rather than a stall.
    /// </para>
    /// <para>
    /// <b>Two questions get the bot's own judgement.</b> In the Setup Phase it places the PL8 VTuber the rules list
    /// first (one whose evolution it holds) in the Active Spot and every other PL8 VTuber it may on the Backstage: a
    /// VTuber on the Backstage counts in a tie (7.3.1.1), moves up after combat (7.4.1.2) and triggers its effect when it
    /// is revealed (6.1.1.6c), while one kept in hand does none of that. And a choice of cards from its own hand outside
    /// the setup is always a discard (an effect's, the hand limit's, or discarding three, 6.2.2.2a): it discards the
    /// cards it values least, keeping VTubers - the bodies combat is decided by.
    /// </para>
    /// </remarks>
    public DecisionAnswer? DecideDecision(PlayerView view, DecisionId id)
    {
        ArgumentNullException.ThrowIfNull(view);
        var question = view.Outcome is null ? view.PendingDecisions.FirstOrDefault(asked => asked.Id == id) : null;
        if ((_difficulty is BotDifficulty.Hard or BotDifficulty.Ultra) && question is not null && DecideHard(view, question) is { } hard)
            return hard;
        if (question is { Kind: DecisionKind.ChooseCard } && OwnHandChoice(view, question) is { } cards)
        {
            var enabled = question.Options.Where(option => option.Enabled && option.Card is not null).ToList();
            if (view.Phase == VCardRules.PhaseSetup)
            {
                // Board Setup: the rules' first option for the Active Spot, every PL8 the question allows for the Backstage.
                var count = question.MinSelections >= 1 ? question.MinSelections : question.MaxSelections;
                return new DecisionAnswer(id, enabled.Take(Math.Max(question.MinSelections, Math.Min(count, enabled.Count)))
                    .Select(option => option.Id).ToArray());
            }

            if (question.MinSelections == question.MaxSelections && question.MinSelections <= enabled.Count)
            {
                var discard = enabled.OrderBy(option => KeepValue(cards, option.Card!.Value)).Take(question.MinSelections);
                return new DecisionAnswer(id, discard.Select(option => option.Id).ToArray());
            }
        }

        return ChoicePolicy.ChooseFirstObservedAnswer(view, id);
    }

    /// <summary>The known cards of a question whose every option is a card in the asked seat's own hand, or null.</summary>
    private static IReadOnlyDictionary<CardInstanceId, Known>? OwnHandChoice(PlayerView view, DecisionView question)
    {
        var hand = view.Zones.Where(zone => zone.Zone.Kind == ZoneKind.Hand && zone.Zone.Owner == view.Viewer)
            .SelectMany(zone => zone.Cards).Select(card => card.Id).ToHashSet();
        if (question.Options.Count == 0 || question.Options.Any(option => option.Card is not { } card || !hand.Contains(card)))
            return null;
        return Observe(view).Cards;
    }

    /// <summary>How much the bot wants to keep a hand card: VTubers most, then Mascots, Supports, Worlds.</summary>
    private static int KeepValue(IReadOnlyDictionary<CardInstanceId, Known> cards, CardInstanceId card) =>
        cards.TryGetValue(card, out var known)
            ? known.Kind switch
            {
                "Vt" => 50 + known.Level,
                "Mascot" => 30,
                "Support" => 20,
                "World" => 10,
                _ => 0,
            }
            : 0;

    /// <summary>
    /// For offer-only callers. Without a view the bot cannot see kinds or levels, so it plays the first card it
    /// is offered before passing - still only offered actions.
    /// </summary>
    public GameAction? Decide(MatchState state, PlayerId self, IReadOnlyList<LegalAction> legalActions)
    {
        var offers = legalActions.Where(offer => offer.Action.Player == self).ToArray();
        return Choose(offers, new Board(new Dictionary<CardInstanceId, Known>(), null, false, false));
    }

    private static Board Observe(PlayerView view)
    {
        // Only cards the view discloses as exactly one row: an ambiguous identity is not guessed.
        var cards = view.AllKnownCards.GroupBy(card => card.Id)
            .Where(group => group.Count() == 1)
            .Select(group => group.Single())
            .Where(card => card.Types.Count >= 1)
            .ToDictionary(
                card => card.Id,
                card => new Known(card.Types[0], card.Types.Count > 1 ? card.Types[1] : null, card.Power,
                    card.Keywords.Contains(VCardRules.SupportedTag),
                    card.Keywords.FirstOrDefault(tag => tag.StartsWith(VCardRules.EffectTypeTagPrefix, StringComparison.Ordinal))
                        ?[VCardRules.EffectTypeTagPrefix.Length..]));

        Known? CardIn(ZoneKind kind) =>
            view.Zones.Where(zone => zone.Zone.Kind == kind && zone.Zone.Owner == view.Viewer)
                .SelectMany(zone => zone.Cards)
                .Select(card => cards.TryGetValue(card.Id, out var known) ? known : (Known?)null)
                .FirstOrDefault(known => known is not null);

        bool Occupied(ZoneKind kind, PlayerId? owner) =>
            view.Zones.Any(zone => zone.Zone.Kind == kind && zone.Zone.Owner == owner && (zone.Count > 0 || zone.Cards.Count > 0));

        return new Board(
            cards,
            CardIn(ZoneKind.ActiveSpot),
            Occupied(ZoneKind.MascotSlot, view.Viewer),
            Occupied(ZoneKind.WorldZone, null),
            CardIn(ZoneKind.MascotSlot),
            view.Zones.Where(zone => zone.Zone.Kind == ZoneKind.Hand && zone.Zone.Owner == view.Viewer)
                .SelectMany(zone => zone.Cards).Select(card => card.Id).ToList(),
            view.Zones.Where(zone => zone.Zone.Kind == ZoneKind.ActiveSpot && zone.Zone.Owner == view.Viewer)
                .SelectMany(zone => zone.Cards).Select(card => card.Id).ToList());
    }

    private GameAction? Choose(IReadOnlyList<LegalAction> offers, Board board)
    {
        var actions = offers.Select(offer => offer.Action)
            .Where(action => action is not ConcedeAction and not ApplyDecisionAction)
            .ToArray();
        if (actions.Length == 0)
            return null;

        // 6.2.2.2a, discarding three to draw two: worth it when at least three hand cards cannot be played now (they are
        // not offered) - three dead cards become two live ones - and nothing better is offered (its score sits just
        // above a pass, and it ends the turn).
        var playable = actions.OfType<PlayCardAction>().Select(play => play.Card).ToHashSet();
        var dead = board.Hand?.Count(card => !playable.Contains(card)) ?? 0;
        int ScoreOf(GameAction action) => action is TakeSpecialAction { PermissionId: VCardRules.DiscardThreeDrawTwoId }
            ? dead >= 3 ? PassScore + 2 : 0
            : action is ActivateAbilityAction { AbilityId: VCardRules.WorldAbilityId } // [v1] VCardBot.WorldAbility.cs
                ? WorldAbilityScore(offers, action)
                : Score(action, board);

        var plays = actions.Where(action => action is PlayCardAction or ActivateAbilityAction or TakeSpecialAction && ScoreOf(action) > PassScore)
            .ToArray();
        if (plays.Length == 0)
            return actions.FirstOrDefault(action => action is PassPriorityAction);

        // The Casual bot sometimes plays any card it may play: a beginner's opponent that is not optimal.
        if (_difficulty == BotDifficulty.Casual && _random is { } wild && wild.NextDouble() < .35)
            return plays[wild.Next(plays.Length)];

        GameAction? best = null;
        var bestScore = int.MinValue;
        var ties = 0;
        foreach (var action in plays)
        {
            var score = ScoreOf(action);
            if (score > bestScore)
            {
                best = action;
                bestScore = score;
                ties = 1;
            }
            else if (score == bestScore && _random is { } random && random.Next(++ties) == 0)
            {
                best = action;
            }
        }

        return best;
    }

    private const int PassScore = 10;

    /// <summary>
    /// What a Mascot is worth to this seat: the +1 Power Level of 4.1.2.5 while it shares the Active VTuber's element
    /// (counted twice, it lasts every combat), an effect that keeps working (Passive, Lock, Echo) when it runs, and -
    /// for the one about to be played - a Snap or Echo that triggers on play.
    /// </summary>
    private static int MascotValue(Known mascot, Board board, bool played)
    {
        var value = board.Active is { Element: { } element } && string.Equals(element, mascot.Element, StringComparison.Ordinal) ? 2 : 0;
        if (mascot.EffectRuns && mascot.EffectType is "Passive" or "Lock" or "Echo")
            value++;
        if (played && mascot.EffectRuns && mascot.EffectType is "Snap" or "Echo")
            value++;
        return value;
    }

    /// <summary>How much a play is worth to this seat now; at or below <see cref="PassScore"/> it is not made.</summary>
    private static int Score(GameAction action, Board board)
    {
        // 6.2.2.2g: Locking a card triggers its Lock effect (4.4.2.4). Worth it when the effect runs; a refused
        // effect does nothing, so locking it would only rotate the card.
        if (action is ActivateAbilityAction { AbilityId: VCardRules.LockAbilityId } lockAction)
            return board.Cards.TryGetValue(lockAction.Card, out var locked) && locked.EffectRuns ? 60 : 0;

        if (action is not PlayCardAction play)
            return action is PassPriorityAction ? PassScore : 0;

        // An undisclosed card is still an offer the engine made: play it after everything the bot can rank.
        if (!board.Cards.TryGetValue(play.Card, out var card))
            return 15;

        // An offer that names a VTuber other than the Active one (an evolution on the Backstage, 6.2.2.2h): the same play
        // is worth a little less there, because only the Active VTuber fights (3.1.2.1).
        var elsewhere = play.Targets.Count > 0 && board.ActiveIds is { } active && !active.Contains(play.Targets[0]);

        return card.Kind switch
        {
            // A higher level is an evolution (4.1.1.3b) and the biggest step a side can take: +1 Power Level, and a
            // card (4.1.1.5b) or two (4.1.1.6b) - on the Active VTuber first.
            "Vt" when card.Level > 8 => (elsewhere ? 90 : 100) + card.Level,

            // A PL8 goes to the Active Spot when it is free (3.1.2.1) - without one a side cannot win combat -
            // and otherwise to the leftmost free Backstage Spot, where it breaks a tie.
            "Vt" => board.Active is null ? 95 : play.ChosenModes.Count > 0 ? 49 : 50,

            // A second Mascot replaces the Active one, which is discarded (4.1.2.3; one Mascot per turn, 4.1.2.4):
            // worth it only when the new one is worth more than the one it discards.
            "Mascot" when board.HasMascot => board.Mascot is { } current && MascotValue(card, board, played: true) > MascotValue(current, board, played: false)
                ? 30 + 10 * (MascotValue(card, board, played: true) - MascotValue(current, board, played: false))
                : 0,

            // +1 Power Level when the Mascot shares the Active VTuber's element (4.1.2.5).
            "Mascot" => board.Active is { Element: { } element } && string.Equals(element, card.Element, StringComparison.Ordinal)
                ? 80
                : 40,

            "Support" => elsewhere ? 18 : 20,

            // A World already on the table is not replaced: the rules here read neither, so it would only
            // spend a card.
            "World" => board.WorldTaken ? 0 : 25,

            _ => 15,
        };
    }
}
