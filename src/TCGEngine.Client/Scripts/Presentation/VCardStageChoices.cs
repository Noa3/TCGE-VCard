// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Globalization;
using System.Text.RegularExpressions;
using TCGEngine.Core;
using TCGEngine.Games.VCard;

namespace TCGEngine.Client.Presentation;

/// <summary>One place on the VCard stage a received offer names: a VTuber it is played onto, or a free spot.</summary>
/// <param name="Offer">The received offer a click on this place sends, unchanged.</param>
/// <param name="Vtuber">The VTuber the offer is played onto (an Evolution's lower form, an Ally's host), or null.</param>
/// <param name="Spot">The free spot the offer puts the card on (a Power Level 8 VTuber's Backstage Spot), or null.</param>
/// <param name="IsDefault">True for the offer the rules send without a target or spot (the plain "Play {name}").</param>
public sealed record VCardStagePlace(LegalAction Offer, CardInstanceId? Vtuber, ZoneId? Spot, bool IsDefault);

/// <summary>
/// The offers of one hand card that differ only by where the card goes: one entry on the card, the places on the stage.
/// </summary>
/// <param name="Card">The hand card.</param>
/// <param name="Default">The offer without a target or spot; the main button sends it.</param>
/// <param name="Places">Every place a click can choose, the default's among them when the view says where it goes.</param>
public sealed record VCardStageChoice(CardInstanceId Card, LegalAction Default, IReadOnlyList<VCardStagePlace> Places)
{
    /// <summary>Every received offer of the group, the default first.</summary>
    public IEnumerable<LegalAction> Offers => Places.Where(place => !place.IsDefault).Select(place => place.Offer).Prepend(Default);

    /// <summary>The place of the default offer, or null when the view does not say where it goes.</summary>
    public VCardStagePlace? DefaultPlace => Places.FirstOrDefault(place => place.IsDefault);

    /// <summary>The offer a click on this VTuber sends, or null when no offer of the group names it.</summary>
    public LegalAction? ForVtuber(CardInstanceId vtuber) => Places.FirstOrDefault(place => place.Vtuber == vtuber)?.Offer;

    /// <summary>The offer a click on this spot (its frame or the VTuber in it) sends, or null.</summary>
    public LegalAction? ForSpot(ZoneId spot) => Places.FirstOrDefault(place => place.Spot == spot)?.Offer;
}

/// <summary>
/// Maps the VCard rules' spot and target choices onto the stage, Godot-free: which received offers of a hand card are
/// one choice of place (rules version 11), which spot a setup question's option names, and the state of a response
/// window in the opponent's turn.
/// </summary>
/// <remarks>
/// <para>
/// <b>Never an invented offer.</b> Every place carries the received offer it stands for, and a group is formed only of
/// the exact shapes the rules send (<c>VCardRules.Board.PlayOffers</c>): one plain offer, and beside it either offers
/// naming one VTuber each (<c>Targets=[vt]</c>, an Evolution or an Ally) or offers naming one free Backstage Spot each
/// (<c>ChosenModes=["vcard:backstage:&lt;slot&gt;"]</c>, a Power Level 8 VTuber). A place must be a VTuber of the viewer
/// on the stage or an empty Backstage Spot of the viewer in the view; any other shape leaves the offers as they were
/// (round buttons or the card's list).
/// </para>
/// <para>
/// <b>Where the plain offer goes</b> is read from the view, not decided: for spots it is the one free Backstage Spot no
/// other offer names (the rules give the plain offer the left-most free one); for VTubers it is the one the plain
/// offer's caption names - "Play {name}" for the Active VTuber, "Play {name} onto Backstage Spot {n}" for that spot's
/// VTuber - provided no other offer names it. When the view does not say, the plain offer has no place on the stage and
/// is sent by the main button only.
/// </para>
/// </remarks>
public static class VCardStageChoices
{
    /// <summary>The <c>ChosenModes</c> entry of a Power Level 8 VTuber's chosen Backstage Spot (<c>VCardRules.BackstageModeOf</c>).</summary>
    public const string BackstageModePrefix = "vcard:backstage:";

    /// <summary>The option prefix of the Board Setup's spot question (<c>backstage:&lt;slot&gt;</c>, the asked seat's own spot).</summary>
    public const string BackstageOptionPrefix = "backstage:";

    /// <summary>
    /// The option prefix of an effect's question about one of the asked seat's own spots (<c>own-spot:active</c>,
    /// <c>own-spot:backstage:&lt;slot&gt;</c>); <c>spot:</c> stays the opponent's. Such a spot may be taken.
    /// </summary>
    public const string OwnSpotOptionPrefix = "own-spot:";

    private static readonly Regex OntoBackstage = new(@"^Play (?<name>.+) onto Backstage Spot (?<spot>[1-9][0-9]*)$", RegexOptions.CultureInvariant);

    /// <summary>The choice of place of one hand card, or null when its offers are not one (or the table is not VCard's).</summary>
    public static VCardStageChoice? ForCard(PlayerView view, CardInstanceId card, string? gameId)
    {
        ArgumentNullException.ThrowIfNull(view);
        if (!string.Equals(gameId, "vcard", StringComparison.Ordinal) || view.Outcome is not null || view.PendingDecisions.Count != 0
            || !view.Viewer.IsValid) return null;
        var offers = view.LegalActions.Where(offer => offer.Action is PlayCardAction play && play.Card == card && play.Player == view.Viewer).ToArray();
        if (offers.Length < 2) return null;

        LegalAction? plain = null;
        var places = new List<VCardStagePlace>();
        var spots = false; var vtubers = false;
        foreach (var offer in offers)
        {
            var play = (PlayCardAction)offer.Action;
            if (play.ChosenPayment.Count != 0 || play.ChosenCostCards.Count != 0 || play.StackTargets.Count != 0 || play.PlayerTargets.Count != 0
                || play.Targets.Count > 1 || play.ChosenModes.Count > 1 || play.Targets.Count + play.ChosenModes.Count > 1) return null;
            if (play.Targets.Count == 0 && play.ChosenModes.Count == 0)
            {
                if (plain is not null) return null; // two plain offers: nothing tells them apart on the stage
                plain = offer; continue;
            }
            if (play.Targets.Count == 1)
            {
                if (!OwnStageVtuber(view, play.Targets[0])) return null;
                vtubers = true;
                places.Add(new VCardStagePlace(offer, play.Targets[0], null, false));
                continue;
            }
            if (BackstageSlotOfMode(play.ChosenModes[0]) is not { } slot) return null;
            var spot = VCardRules.BackstageSlot(view.Viewer, slot);
            if (!EmptyOwnSpot(view, spot)) return null;
            spots = true;
            places.Add(new VCardStagePlace(offer, null, spot, false));
        }
        if (plain is null || places.Count == 0 || (spots && vtubers)) return null;
        // Two offers naming one place could not be told apart by a click.
        if (places.Where(place => place.Vtuber.HasValue).GroupBy(place => place.Vtuber).Any(group => group.Count() > 1)
            || places.Where(place => place.Spot.HasValue).GroupBy(place => place.Spot).Any(group => group.Count() > 1)) return null;

        var defaultPlace = spots ? DefaultSpot(view, plain, places) : DefaultVtuber(view, plain, places);
        if (defaultPlace is not null) places.Insert(0, defaultPlace);
        return new VCardStageChoice(card, plain, places);
    }

    /// <summary>Every hand card's choice of place in this view.</summary>
    public static IReadOnlyList<VCardStageChoice> All(PlayerView view, string? gameId) =>
        view.LegalActions.Select(offer => offer.Action).OfType<PlayCardAction>().Select(play => play.Card).Distinct()
            .Select(card => ForCard(view, card, gameId)).OfType<VCardStageChoice>().ToArray();

    /// <summary>The Backstage slot a <c>ChosenModes</c> entry names, or null.</summary>
    public static int? BackstageSlotOfMode(string mode) =>
        mode.StartsWith(BackstageModePrefix, StringComparison.Ordinal)
        && int.TryParse(mode[BackstageModePrefix.Length..], NumberStyles.None, CultureInfo.InvariantCulture, out var slot)
        && slot is >= 0 and < VCardRules.BackstageSlots ? slot : null;

    private static VCardStagePlace? DefaultSpot(PlayerView view, LegalAction plain, IReadOnlyList<VCardStagePlace> places)
    {
        var free = Enumerable.Range(0, VCardRules.BackstageSlots).Select(slot => VCardRules.BackstageSlot(view.Viewer, slot))
            .Where(spot => EmptyOwnSpot(view, spot) && places.All(place => place.Spot != spot)).Take(2).ToArray();
        return free.Length == 1 ? new VCardStagePlace(plain, null, free[0], true) : null;
    }

    private static VCardStagePlace? DefaultVtuber(PlayerView view, LegalAction plain, IReadOnlyList<VCardStagePlace> places)
    {
        if (plain.CardName is not { Length: > 0 } name) return null;
        ZoneId? spot = null;
        if (plain.Label == "Play " + name) spot = VCardRules.ActiveSpot(view.Viewer);
        else if (OntoBackstage.Match(plain.Label) is { Success: true } match && match.Groups["name"].Value == name
                 && int.TryParse(match.Groups["spot"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var number)
                 && number is >= 1 and <= VCardRules.BackstageSlots)
            spot = VCardRules.BackstageSlot(view.Viewer, number - 1);
        if (spot is not { } zone) return null;
        var vtuber = view.Zones.FirstOrDefault(entry => entry.Zone == zone)?.Cards.LastOrDefault();
        if (vtuber is null || !vtuber.Revealed || places.Any(place => place.Vtuber == vtuber.Id)) return null;
        return new VCardStagePlace(plain, vtuber.Id, null, true);
    }

    private static bool OwnStageVtuber(PlayerView view, CardInstanceId card) =>
        view.Zones.Any(zone => zone.Zone.Owner == view.Viewer && zone.Zone.Kind is ZoneKind.ActiveSpot or ZoneKind.Backstage
            && zone.Cards.Any(reference => reference.Id == card));

    private static bool EmptyOwnSpot(PlayerView view, ZoneId spot) =>
        view.Zones.FirstOrDefault(zone => zone.Zone == spot) is { Count: 0, Cards.Count: 0 };

    // ------------------------------------------------------------------ questions answered on own spots

    /// <summary>
    /// The viewer's own spot a Board Setup option names (<c>backstage:&lt;slot&gt;</c>, rules version 11: "choose the
    /// Backstage Spot for this VTuber"), or null. Only an enabled option without a card, of a question in the view, for a
    /// spot the view carries empty.
    /// </summary>
    public static ZoneId? OwnSpotOf(PlayerView view, DecisionView decision, string optionId)
    {
        ArgumentNullException.ThrowIfNull(view);
        ArgumentNullException.ThrowIfNull(decision);
        if (optionId.StartsWith(OwnSpotOptionPrefix, StringComparison.Ordinal))
            return EffectOwnSpotOf(view, decision, optionId[OwnSpotOptionPrefix.Length..]);
        if (!optionId.StartsWith(BackstageOptionPrefix, StringComparison.Ordinal) || !view.Viewer.IsValid
            || !view.PendingDecisions.Any(open => ReferenceEquals(open, decision))
            || !int.TryParse(optionId[BackstageOptionPrefix.Length..], NumberStyles.None, CultureInfo.InvariantCulture, out var slot)
            || slot is < 0 or >= VCardRules.BackstageSlots) return null;
        var spot = VCardRules.BackstageSlot(view.Viewer, slot);
        return EmptyOwnSpot(view, spot) ? spot : null;
    }

    /// <summary>The viewer's own spot an effect's <c>own-spot:</c> option names (taken or empty), or null.</summary>
    private static ZoneId? EffectOwnSpotOf(PlayerView view, DecisionView decision, string rest)
    {
        if (!view.Viewer.IsValid || !view.PendingDecisions.Any(open => ReferenceEquals(open, decision))) return null;
        if (rest == "active") return VCardRules.ActiveSpot(view.Viewer);
        return rest.StartsWith(BackstageOptionPrefix, StringComparison.Ordinal)
            && int.TryParse(rest[BackstageOptionPrefix.Length..], NumberStyles.None, CultureInfo.InvariantCulture, out var slot)
            && slot is >= 0 and < VCardRules.BackstageSlots
            ? VCardRules.BackstageSlot(view.Viewer, slot) : null;
    }

    /// <summary>
    /// Every enabled option of a question that names a spot on this stage: the opponent's spots of a status question
    /// (<see cref="VCardEffectPresentation.SpotOptions"/>) and the viewer's own free Backstage Spots of the Board Setup.
    /// </summary>
    public static IReadOnlyDictionary<ZoneId, string> QuestionSpots(PlayerView view, DecisionView? decision)
    {
        var result = new Dictionary<ZoneId, string>(VCardEffectPresentation.SpotOptions(view, decision));
        if (decision is null) return result;
        foreach (var option in decision.Options)
            if (option.Enabled && option.Card is null && OwnSpotOf(view, decision, option.Id) is { } spot && !result.ContainsKey(spot))
                result.Add(spot, option.Id);
        return result;
    }
}

/// <summary>
/// A response window of the VCard Queue as one seat sees it (4.6.3-4.6.5): while it is not that seat's turn, the rules
/// give it priority with "Pass" and one "Play {name}" per Reinforcement that may answer.
/// </summary>
/// <param name="Pass">The received pass; the main button sends it.</param>
/// <param name="Responses">The received plays of answering Reinforcements, in the order the rules sent them.</param>
public sealed record VCardResponseWindow(LegalAction Pass, IReadOnlyList<LegalAction> Responses)
{
    /// <summary>The names of the cards that can answer, each once, in offer order.</summary>
    public IReadOnlyList<string> CardNames => Responses.Select(offer => offer.CardName).OfType<string>()
        .Where(name => name.Length > 0).Distinct(StringComparer.Ordinal).ToArray();

    /// <summary>The hand cards the responses are played from.</summary>
    public IReadOnlySet<CardInstanceId> Cards => Responses.Select(offer => ((PlayCardAction)offer.Action).Card).ToHashSet();

    /// <summary>
    /// The window the viewer holds now, or null: a VCard table, no result, no open question, the viewer holds priority
    /// while another seat's turn runs (not the Board Setup, where the seat that sets up holds it), and the offers are a
    /// pass and at least one play.
    /// </summary>
    public static VCardResponseWindow? Read(PlayerView view, string? gameId)
    {
        ArgumentNullException.ThrowIfNull(view);
        if (!Answering(view, view.Viewer, gameId) || view.PendingDecisions.Count != 0) return null;
        var own = view.LegalActions.Where(offer => offer.Action.Player == view.Viewer && offer.Action is not ConcedeAction).ToArray();
        var pass = own.FirstOrDefault(offer => offer.Action is PassPriorityAction);
        var plays = own.Where(offer => offer.Action is PlayCardAction).ToArray();
        // Only the exact shape: a pass, plays, and nothing else (another offer would be a move of its own).
        return pass is null || plays.Length == 0 || own.Length != plays.Length + 1 ? null : new VCardResponseWindow(pass, plays);
    }

    /// <summary>
    /// True while this seat answers in another seat's turn: it holds priority, the turn is another seat's, the match runs
    /// and it is not the Board Setup. What either seat's view says, so the badge of the answering seat can show it to both.
    /// </summary>
    public static bool Answering(PlayerView view, PlayerId seat, string? gameId) =>
        string.Equals(gameId, "vcard", StringComparison.Ordinal) && view.Outcome is null && seat.IsValid
        && view.PriorityPlayer == seat && view.ActivePlayer.IsValid && view.ActivePlayer != seat
        && !string.Equals(view.Phase, "Setup", StringComparison.Ordinal);
}
