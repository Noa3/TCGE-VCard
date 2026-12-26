// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Text.Json.Nodes;
using TCGEngine.Core;
using TCGEngine.Games.VCard;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// The stacked VCard match the native table check (<c>VCardTableCheck.PlayQuestionScenario</c>) and the managed
/// tests (<c>VCardEffectPresentationTests</c>) play, built in one place, Godot-free.
/// </summary>
/// <remarks>
/// <para>
/// <b>Where the refused card comes from.</b> The scenario must show a refused effect on the stage and a Lock offer for a
/// refused card (its caption "(its effect is not supported yet)"). It used to take a real card the reader refused, first
/// Tricky (rs-148) by name, then whichever was left - and every round that admitted cards broke a check. It now plays with
/// its own catalogue copy (<see cref="LoadCatalogue"/>) in which Tricky carries a sentence no card prints and the reader
/// refuses, so nothing here depends on how many printed effects the rules run.
/// </para>
/// </remarks>
public static class VCardTableScenario
{
    /// <summary>The seed every run of the scenario uses.</summary>
    public const ulong Seed = 70_707UL;

    /// <summary>Spike (rs-162): "-1 PL to a VT you control. Coin Pile twice." - the opponent's second-turn play.</summary>
    public const string SpikeId = "vcard:rs-162";

    /// <summary>Silvervale (rs-040, "+1 PL to a VT"), the first seat's one Power Level 8 VTuber of the opening hand.</summary>
    public const string SilvervaleId = "vcard:rs-040";

    /// <summary>Rawr xD (dc-060, "Burn any VT spot" with more than ten cards in hand), played on the sixth turn.</summary>
    public const string RawrId = "vcard:dc-060";

    /// <summary>Tricky (rs-148), a Fire Mascot with Effect Type Lock: the opponent's third-turn play, with <see cref="UnreadText"/>.</summary>
    public const string RefusedLockId = "vcard:rs-148";

    /// <summary>The scenario's own text of <see cref="RefusedLockId"/>: a sentence no VCard card prints.</summary>
    public const string UnreadText = "Tell your Opp. a joke.";

    /// <summary>The stacked decks, the catalogue they are played with and its refused Lock card, which the opponent's deck carries.</summary>
    public sealed record Decks(string[] Mine, string[] Theirs, VCardCard RefusedLock, VCardCatalog Catalogue);

    /// <summary>The embedded catalogue with the one text replaced (see the remarks on the class).</summary>
    public static VCardCatalog LoadCatalogue()
    {
        using var stream = typeof(VCardCatalog).Assembly.GetManifestResourceStream("TCGEngine.Games.VCard.Data.vcard-cards.json")
            ?? throw new InvalidOperationException("The VCard catalogue resource is missing.");
        var document = JsonNode.Parse(stream)!;
        document["cards"]!.AsArray().Single(row => (string?)row!["id"] == RefusedLockId)!["text"] = UnreadText;
        return VCardCatalog.Parse(document.ToJsonString());
    }

    /// <summary>
    /// The scenario's decks. The first seat (Water) opens with Silvervale and Rawr xD and five cards that are no Power
    /// Level 8 VTuber, so Silvervale is the one PL8 of its opening hand; the second seat (Fire) opens with Spike and the
    /// refused Lock card.
    /// </summary>
    public static Decks Build()
    {
        var catalogue = LoadCatalogue();
        var starters = VCardOffer.DeckLists();
        var water = starters[VCardStarterDecks.WaterId].Where(id => id != "vcard:aw-004").ToList();
        var head = water.Where(id => catalogue.Require(id) is not { Kind: VCardCardKind.Vt, PowerLevel: 8 }).Take(5).ToList();
        foreach (var id in head) water.Remove(id);
        var mine = new[] { SilvervaleId, RawrId }.Concat(head).Concat(water).Take(50).ToArray();
        var theirs = new[] { SpikeId, RefusedLockId }.Concat(starters[VCardStarterDecks.FireId]).Take(50).ToArray();
        return new Decks(mine, theirs, catalogue.Require(RefusedLockId), catalogue);
    }

    // ------------------------------------------------------------------ the table flow (VCardTableCheck.Flow)

    /// <summary>
    /// CottontailVA, Rainhoe, Fream: three Power Level 8 VTubers on top of the flow's own deck. Rainhoe goes face down on
    /// the Backstage, and its effect asks a question when the Reveal Phase turns it up ("swap this VT ...").
    /// </summary>
    public static readonly IReadOnlyList<string> FlowVtubers = ["vcard:aw-001", "vcard:aw-025", "vcard:aw-009"];

    /// <summary>Pyro Baddie (aw-229): a Reinforcement that answers the opponent's Boost (4.6.3).</summary>
    public const string PyroBaddieId = "vcard:aw-229";

    /// <summary>Brick by Brick (aw-231): an Ally, one offer per VTuber it may be attached to (rules version 11).</summary>
    public const string BrickByBrickId = "vcard:aw-231";

    /// <summary>Press Your Luck (aw-228): a Boost, the play Pyro Baddie answers.</summary>
    public const string PressYourLuckId = "vcard:aw-228";

    /// <summary>Campfire Buffpup (aw-129): the opponent's one Power Level 8 VTuber of its opening hand.</summary>
    public const string CampfireBuffpupId = "vcard:aw-129";

    /// <summary>
    /// The stacked decks of the table flow, the flow's seat first: its opening hand holds three Power Level 8 VTubers (a
    /// Board Setup with an Active and a Backstage question and a spot question), two Pyro Baddie (two response windows)
    /// and Brick by Brick (a choice of VTuber); the opponent's holds one Power Level 8 VTuber and three Boosts it plays
    /// into those windows. Every card comes from the starter decks, reordered.
    /// </summary>
    public static (string[] Mine, string[] Theirs) FlowDecks()
    {
        var starters = VCardOffer.DeckLists();
        string[] myTop = [.. FlowVtubers, PyroBaddieId, PyroBaddieId, BrickByBrickId];
        string[] theirTop = [CampfireBuffpupId, PressYourLuckId, PressYourLuckId, PressYourLuckId];
        var catalogue = VCardCatalog.Load();
        return (Reorder(catalogue, starters[VCardStarterDecks.WaterId], myTop), Reorder(catalogue, starters[VCardStarterDecks.FireId], theirTop));
    }

    // ------------------------------------------------------------------ a World's own ability, choosing two (rules version 12)

    /// <summary>Konbini (aw-227): "Players may use this ability once on their turn. Look at the top card of your deck ...".</summary>
    public const string KonbiniId = "vcard:aw-227";

    /// <summary>Service Corridor (aw-221): the Platinum World that replaces Konbini, so Noodle's condition holds.</summary>
    public const string ServiceCorridorId = "vcard:aw-221";

    /// <summary>Noodle (aw-212): "If the Active World is Platinum, choose two: Coin Pile, draw 1 card, or +1 PL to a Backstage VT."</summary>
    public const string NoodleId = "vcard:aw-212";

    /// <summary>
    /// The stacked decks of the World ability and the "choose two" question, the acting seat first: its opening hand holds
    /// one Power Level 8 VTuber, the two Worlds and Noodle.
    /// </summary>
    public static (string[] Mine, string[] Theirs) WorldAbilityDecks()
    {
        var starters = VCardOffer.DeckLists();
        var catalogue = VCardCatalog.Load();
        var mine = Reorder(catalogue, starters[VCardStarterDecks.WaterId], [FlowVtubers[0]]);
        return ([.. new[] { mine[0], KonbiniId, ServiceCorridorId, NoodleId }, .. mine.Skip(1).Take(46)],
            Reorder(catalogue, starters[VCardStarterDecks.FireId], [CampfireBuffpupId]));
    }

    /// <summary>
    /// The acting seat's next move in that match: a World when none of the wanted ones is in play, its ability, Noodle once
    /// the Platinum World is active, otherwise the pass.
    /// </summary>
    public static LegalAction NextWorldMove(IReadOnlyList<LegalAction> offers, bool abilityUsed)
    {
        ArgumentNullException.ThrowIfNull(offers);
        LegalAction? Play(string name) => offers.FirstOrDefault(offer => offer.Action is PlayCardAction && offer.CardName == name);
        return offers.FirstOrDefault(offer => !abilityUsed && offer.Action is ActivateAbilityAction { AbilityId: VCardRules.WorldAbilityId })
            ?? (abilityUsed ? Play("Service Corridor") ?? Play("Noodle") : Play("Konbini"))
            ?? offers.First(offer => offer.Action is PassPriorityAction);
    }

    /// <summary>
    /// The stacked decks of the Worlds' looks (<c>VCardTableCheck.WorldLooks</c>): the acting seat opens with one Power
    /// Level 8 VTuber and <paramref name="world"/>; the rest of both decks are the starter decks.
    /// </summary>
    public static (string[] Mine, string[] Theirs) WorldDecks(string world)
    {
        var starters = VCardOffer.DeckLists();
        var catalogue = VCardCatalog.Load();
        var mine = Reorder(catalogue, starters[VCardStarterDecks.WaterId], [FlowVtubers[0]]);
        return ([.. new[] { mine[0], world }, .. mine.Skip(1).Take(48)],
            Reorder(catalogue, starters[VCardStarterDecks.FireId], [CampfireBuffpupId]));
    }

    /// <summary>A World first whenever one can be played, then the first offer that is not a pass or a concession.</summary>
    public static LegalAction NextLookMove(IReadOnlyList<LegalAction> offers)
    {
        ArgumentNullException.ThrowIfNull(offers);
        return offers.FirstOrDefault(offer => offer.Action is PlayCardAction && offer.CardName is { } name && TCGEngine.Client.Presentation.VCardWorldLooks.Of(name) is not null)
            ?? offers.FirstOrDefault(offer => offer.Action is not PassPriorityAction and not ConcedeAction) ?? offers[0];
    }

    private static string[] Reorder(VCardCatalog catalogue, IReadOnlyList<string> deck, IReadOnlyList<string> top)
    {
        var rest = deck.ToList();
        foreach (var id in top)
            if (!rest.Remove(id)) throw new InvalidOperationException($"The starter deck holds no {id} for the flow's opening hand.");
        // Every other Power Level 8 VTuber goes to the back, so the opening hand holds exactly the ones the flow names.
        bool Vtuber(string id) => catalogue.Require(id) is { Kind: VCardCardKind.Vt, PowerLevel: 8 };
        return top.Concat(rest.Where(id => !Vtuber(id))).Concat(rest.Where(Vtuber)).ToArray();
    }
}

/// <summary>
/// The choices the table flow makes (<c>VCardTableCheck.Flow</c> on the screen, <c>VCardTableFlowTests</c> on the
/// engine), Godot-free, so the native check and the managed test of its scenario cannot drift apart: what the flow's seat
/// answers to its own questions, which offer it plays next, and which moments a view has reached.
/// </summary>
public static class VCardFlowScenario
{
    /// <summary>Every moment the flow has to reach, in the order a match reaches them.</summary>
    public static readonly IReadOnlyList<string> Moments =
    [
        "setup-active", "setup-backstage", "setup-spot", "setup-finish", "reveal-opponent", "reveal-own", "reveal-question",
        "spot-choice", "target-choice", "response-answered", "response-passed", "discard-three", "discard-three-cards",
    ];

    /// <summary>
    /// The flow seat's answer to one of its own questions as the screen gives it, with the moment it is, or null for a
    /// question the flow leaves to the first-option shortcut (an effect's target, a search).
    /// </summary>
    public static (string[] Picks, string Moment)? ScreenAnswer(PlayerView view, DecisionView decision, string phase)
    {
        var enabled = decision.Options.Where(option => option.Enabled).ToArray();
        if (phase == "Setup")
        {
            // The Active VTuber: the last offered card (the rules order them; a pick that differs from the first proves the click).
            if (decision is { Kind: DecisionKind.ChooseCard, MinSelections: 1, MaxSelections: 1 } && enabled.All(option => option.Card.HasValue))
                return ([enabled[^1].Id], "setup-active");
            // A Backstage VTuber: one, then none ("or none to finish").
            if (decision is { Kind: DecisionKind.ChooseCard, MinSelections: 0, MaxSelections: 1 })
                return OwnBackstageCount(view) == 0 && enabled.Length > 0 ? ([enabled[^1].Id], "setup-backstage") : ([], "setup-finish");
            // Its spot: the right-most one offered, answered on its frame.
            if (enabled.Length > 0 && enabled.All(option => option.Id.StartsWith(VCardStageChoices.BackstageOptionPrefix, StringComparison.Ordinal)))
                return ([enabled.OrderBy(option => option.Id, StringComparer.Ordinal).Last().Id], "setup-spot");
            return null;
        }
        // Discarding three: the last three cards of the hand.
        if (decision is { Kind: DecisionKind.ChooseCard, MinSelections: 3, MaxSelections: 3 } && decision.Prompt.StartsWith("Choose three cards to discard", StringComparison.Ordinal))
            return (enabled.TakeLast(3).Select(option => option.Id).ToArray(), "discard-three-cards");
        return null;
    }

    /// <summary>The flow seat's next move while it holds priority and no question is open, with the moment it makes.</summary>
    public static (LegalAction Offer, string? Moment, VCardStagePlace? Place) NextOwnMove(PlayerView view, IReadOnlySet<string> reached, int ownTurns)
    {
        if (VCardResponseWindow.Read(view, "vcard") is { } window)
            return reached.Contains("response-answered")
                ? (window.Pass, reached.Contains("response-passed") ? null : "response-passed", null)
                : (window.Responses[0], "response-answered", null);
        var pass = view.LegalActions.FirstOrDefault(offer => offer.Action is PassPriorityAction) ?? view.LegalActions[0];
        if (view.ActivePlayer != view.Viewer || view.Phase != "Main") return (pass, null, null);
        var discard = view.LegalActions.FirstOrDefault(offer => offer.Action is TakeSpecialAction { PermissionId: VCardRules.DiscardThreeDrawTwoId });
        var hand = view.Zones.FirstOrDefault(zone => zone.Zone.Kind == ZoneKind.Hand && zone.Zone.Owner == view.Viewer)?.Count ?? 0;
        if (ownTurns >= 2 && !reached.Contains("discard-three") && discard is not null && hand > 3) return (discard, "discard-three", null);
        var choices = VCardStageChoices.All(view, "vcard");
        if (!reached.Contains("spot-choice") && choices.SelectMany(choice => choice.Places).FirstOrDefault(place => !place.IsDefault && place.Spot.HasValue) is { } spot)
            return (spot.Offer, "spot-choice", spot);
        if (!reached.Contains("target-choice") && choices.SelectMany(choice => choice.Places).FirstOrDefault(place => !place.IsDefault && place.Vtuber.HasValue) is { } vtuber)
            return (vtuber.Offer, "target-choice", vtuber);
        return (pass, null, null);
    }

    /// <summary>The opponent's move: the first offer that is not a pass (it plays its Boosts into the flow's windows).</summary>
    public static LegalAction OpponentMove(IReadOnlyList<LegalAction> offers) =>
        offers.FirstOrDefault(offer => offer.Action is not PassPriorityAction and not ConcedeAction) ?? offers[0];

    /// <summary>The first-option shortcut; the Board Setup's Backstage question places nothing (the native check's rule).</summary>
    public static string[] ShortcutAnswer(DecisionRequest request)
    {
        var setupBackstage = request.Prompt.StartsWith("Board Setup: choose a Power Level 8 VTuber to place face down on your Backstage", StringComparison.Ordinal);
        var count = setupBackstage ? 0 : Math.Max(request.MinSelections, Math.Min(1, request.MaxSelections));
        return request.Options.Where(option => option.Enabled).Take(count).Select(option => option.Id).ToArray();
    }

    /// <summary>Which seat's face-down VTubers turned face up between two of the flow seat's views.</summary>
    public static IEnumerable<string> Reveals(PlayerView? before, PlayerView after)
    {
        if (before is null) yield break;
        var down = VCardStageCues.FaceDown(before);
        var now = VCardStageCues.FaceDown(after);
        if (down.Any(pair => !pair.Value && !now.ContainsKey(pair.Key) && Revealed(after, pair.Key))) yield return "reveal-opponent";
        if (down.Any(pair => pair.Value && !now.ContainsKey(pair.Key) && Revealed(after, pair.Key)))
        {
            yield return "reveal-own";
            // A revealed card's effect asks the flow seat at once (6.1.1.6: played "as if played").
            if (after.PendingDecisions.Count > 0) yield return "reveal-question";
        }
    }

    private static bool Revealed(PlayerView view, CardInstanceId card) =>
        view.Zones.Any(zone => zone.Zone.Kind is ZoneKind.ActiveSpot or ZoneKind.Backstage && zone.Cards.Any(reference => reference.Id == card && reference.Revealed));

    private static int OwnBackstageCount(PlayerView view) =>
        view.Zones.Where(zone => zone.Zone.Kind == ZoneKind.Backstage && zone.Zone.Owner == view.Viewer).Sum(zone => zone.Count);

    /// <summary>
    /// Plays the flow on the engine alone: the flow seat (the first) makes the flow's moves, its flow questions are
    /// answered by <paramref name="answerMine"/>, everything else by the shortcut. Returns the moments reached.
    /// </summary>
    public static HashSet<string> Play(MatchEngine engine, Action<MatchEngine, DecisionRequest, PlayerId> answerMine, int steps = 700)
    {
        var me = engine.State.Players[0].Id;
        var reached = new HashSet<string>(StringComparer.Ordinal);
        var ownTurns = 0; var lastTurn = -1;
        PlayerView? last = null;
        for (var step = 0; step < steps && engine.Outcome is null && !Moments.All(reached.Contains); step++)
        {
            if (engine.State.PendingDecisions.Count > 0)
            {
                var request = engine.State.PendingDecisions[0];
                var mine = request.Player == me && engine.ViewFor(me).PendingDecisions.FirstOrDefault() is { } asked
                    && ScreenAnswer(engine.ViewFor(me), asked, engine.State.Phase) is { } answer ? answer.Moment : null;
                if (mine is not null) { reached.Add(mine); answerMine(engine, request, me); }
                else if (!engine.SubmitAnswer(new DecisionAnswer(request.Id, ShortcutAnswer(request))).Accepted)
                    throw new InvalidOperationException($"The rules refused the shortcut answer to '{request.Prompt}'.");
            }
            else
            {
                var actor = engine.State.PriorityPlayer;
                if (actor == me && engine.State.ActivePlayer == me && engine.State.TurnNumber != lastTurn) { lastTurn = engine.State.TurnNumber; ownTurns++; }
                var (offer, moment, _) = actor == me ? NextOwnMove(engine.ViewFor(me), reached, ownTurns)
                    : (OpponentMove(engine.Rules.GetLegalActions(engine.State, actor)), null, null);
                var result = engine.Submit(offer.Action);
                if (!result.Accepted) throw new InvalidOperationException($"The rules refused '{offer.Label}': {result.Error}");
                if (moment is not null) reached.Add(moment);
            }
            var view = engine.ViewFor(me);
            foreach (var reveal in Reveals(last, view)) reached.Add(reveal);
            last = view;
        }
        return reached;
    }
}
