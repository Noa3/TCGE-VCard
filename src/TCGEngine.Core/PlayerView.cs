// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Text.Json;

namespace TCGEngine.Core;

/// <summary>
/// A per-player projection of the match state. The server builds one of these per player and
/// sends only that: hidden information is never sent and merely hidden client-side, it is never
/// produced. Opponent hand cards and library contents are replaced by counts.
/// </summary>
public sealed class PlayerView
{
    public required PlayerId Viewer { get; init; }

    public required int TurnNumber { get; init; }

    public required string Phase { get; init; }

    /// <summary>Optional public module-owned step token; absent in legacy views and unsupported modules.</summary>
    public string? PhaseStep { get; init; }

    public required PlayerId ActivePlayer { get; init; }

    /// <summary>
    /// Every active player when teams share their turns (a shared-turns team option), in seat order; absent when
    /// the turn belongs to <see cref="ActivePlayer"/> alone.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<PlayerId>? ActivePlayers { get; init; }

    public required PlayerId PriorityPlayer { get; init; }

    /// <summary>Public mandatory-action seat, distinct from priority; no private decision owner.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PlayerId? RequiredActionPlayer { get; init; }

    public required IReadOnlyList<PlayerViewEntry> Players { get; init; }

    /// <summary>Module-authorized living opponents of Viewer. Null means unknown, not free-for-all.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<PlayerId>? Opponents { get; init; }

    public required IReadOnlyList<ZoneView> Zones { get; init; }

    public required IReadOnlyList<StackView> Stack { get; init; }

    public required IReadOnlyList<CardView> AllKnownCards { get => _known; init => _known = value; }
    private IReadOnlyList<CardView> _known = [];

    /// <summary>The same view with another card list: a connection leaves the list out while it is unchanged and puts it back at the other end.</summary>
    public PlayerView WithKnownCards(IReadOnlyList<CardView> cards)
    {
        var copy = (PlayerView)MemberwiseClone(); copy._known = cards;
        return copy;
    }

    /// <summary>Authorized printed identities for inspection only, never current table characteristics.</summary>
    public IReadOnlyList<CardInspectionView> InspectableCards { get; init; } = Array.Empty<CardInspectionView>();

    public required IReadOnlyList<DecisionView> PendingDecisions { get; init; }

    public required IReadOnlyList<LegalAction> LegalActions { get; init; }

    public MatchOutcome? Outcome { get; init; }

    /// <summary>
    /// Every damage event of this match so far, or null when none has happened.
    /// </summary>
    /// <remarks>
    /// <b>Null rather than an empty feed.</b> "nothing has been damaged yet" and "no feed has
    /// arrived" are different: the first is a fact about the match, the second is a fact about the
    /// connection, and a client that cannot tell them will either draw nothing forever or animate a
    /// hit that never happened.
    /// </remarks>
    public CardDamageFeedView? CardDamage { get; init; }
    /// <summary>Optional sanitized life-gain totals; absent unless the score system explicitly opts in.</summary>
    public LifeGainFeedView? LifeGains { get; init; }
    /// <summary>Optional source-free processed player damage; never inferred from score differences.</summary>
    public PlayerDamageFeedView? PlayerDamage { get; init; }
    /// <summary>
    /// Recent coin flips and die rolls the rules made; null in a match that never threw one (so a match without
    /// chance serializes as before).
    /// </summary>
    public RandomOutcomeFeedView? RandomOutcomes { get; init; }

    public IReadOnlyList<string> Log { get; init; } = Array.Empty<string>();
    /// <summary>Viewer-authorized log lines preceding this bounded window. Legacy full logs start at zero.</summary>
    public long LogOffset { get; init; }

    /// <summary>
    /// How this game scores a player, and what the client should call it.
    /// </summary>
    /// <remarks>
    /// Sent as data so the client renders "Life total" or "Life Points" or "Prizes remaining"
    /// without knowing which game it is connected to. A client that hard-codes the label is a client
    /// that has to be patched for every new TCG; one that reads it is not.
    /// </remarks>
    public ScoreView Score { get; init; } = ScoreView.Default;
}

/// <summary>The scoring system of the game being played, as the client needs to see it.</summary>
public sealed record ScoreView(string Id, string DisplayName, int StartingValue)
{
    /// <summary>
    /// The life-total default, for a view built without rules. Named as a default rather than left
    /// empty so a missing value reads as "life totals" and not as a blank field.
    /// </summary>
    public static ScoreView Default { get; } = new("core.life", "Life total", 20);
}

/// <param name="Score">
/// The game's score for this player - a life total, a prize count, whatever the format uses.
/// </param>
/// <param name="ScoreIsPublic">
/// False when the score is hidden from other players. A private score is shown to its owner and to
/// nobody else, which is why this is per entry and not a property of the view.
/// </param>
public sealed record PlayerViewEntry(
    PlayerId Id,
    string DisplayName,
    int Life,
    int HandSize,
    IReadOnlyDictionary<string, int> Resources,
    bool HasLost,
    string? LossReason,
    int Score,
    bool ScoreIsPublic = true,

    /// <summary>
    /// The private pools, for this player only. Empty for every other player.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Private pools, and this is the field that makes the rule enforceable.</b> A pool is a
    /// game-specific concept - one game's mana, another game's counters - and the core cannot know
    /// which resource keys are secret, so the game says so through
    /// <see cref="IGameRules.PrivateResourcePrefixes"/>. A pool the other player may not see
    /// cannot be a pool the client is trusted to hide: a client-side convention is not a rule.
    /// </para>
    /// <para>
    /// <b>Only the private keys travel, and only for their owner.</b> Sending every pool and
    /// asking the client to ignore the rest would put both players' mana on the wire in
    /// cleartext, which is what CR 103.1 forbids.
    /// </para>
    /// <para>
    /// <b>Empty rather than absent for the other player.</b> "This player has no pool" and "you
    /// may not see this player's pool" are different facts, and a client that cannot tell them
    /// apart draws a zero panel for one and a hidden one for the other.
    /// </para>
    /// </remarks>
    IReadOnlyList<(string Key, int Amount)> PrivatePools = null!)
{
    /// <summary>Module-authorized public history; independent of current source visibility or control.</summary>
    public IReadOnlyList<SourceCounterView> PublicCounters { get; init; } = Array.Empty<SourceCounterView>();
}

/// <summary>A module-defined public count associated with an already public physical source, without printed identity.</summary>
public sealed record SourceCounterView(string Kind, CardInstanceId Source, int Amount, int Limit);

public sealed record ZoneView(ZoneId Zone, IReadOnlyList<CardRefView> Cards, int Count);

/// <summary>Underlying printed identity, not the face-down object's current characteristics.</summary>
public sealed record CardInspectionView(CardInstanceId Id, ZoneId Zone, string Name, string OracleText,
    IReadOnlyList<string> Types, int PrintedPower, int PrintedToughness, string SetCode, string CollectorNumber)
{
    /// <summary>
    /// The real printed mana cost of the underlying card, for an authorized inspection.
    /// </summary>
    /// <remarks>
    /// This DTO carries an authorized underlying printed identity, including hidden faces and
    /// explicitly inspectable visible library cards, not current gameplay characteristics.
    /// </remarks>
    public string? PrintedManaCost { get; init; }

    /// <summary>
    /// The finish of this copy (<see cref="CardView.Finish"/>), on the same authorized channel as its printing:
    /// a seat inspecting its own face-down card sees the copy it put in its deck.
    /// </summary>
    public string? Finish { get; init; }
}

public sealed record StackView(StackItemId Id, string Description, PlayerId Controller, IReadOnlyList<CardRefView> Targets)
{
    /// <summary>Optional module-authorized instruction, not a guarantee that this entry will resolve.</summary>
    public AnnouncedPlayerDraw? AnnouncedDraw { get; init; }
}

/// <summary>Publicly announced draw recipient and quantity, without any drawn card identities.</summary>
public sealed record AnnouncedPlayerDraw(PlayerId Player, int Count);

/// <summary>A reference to a card as one player is allowed to see it. Reveal = false means the view carries no identity.</summary>
public sealed record CardRefView(CardInstanceId Id, string? Name, bool Revealed, bool IsTapped, bool IsAttacking, bool HasBeenBlocked);

/// <summary>Full card details. Only emitted for cards the viewer is actually allowed to know.</summary>
public sealed record CardView(
    CardInstanceId Id,
    string Name,
    string OracleText,
    IReadOnlyList<string> Types,
    IReadOnlyList<string> Keywords,
    IReadOnlyList<(string Type, int Amount)> Counters,
    int Power,
    int Toughness,
    int Damage,
    bool IsTapped,
    PlayerId? AttackingPlayer,
    IReadOnlyList<CardInstanceId> BlockedBy,
    PlayerId? Controller = null,
    bool IsToken = false,
    IReadOnlyList<string>? ManaColors = null)
{
    /// <summary>The colours, never null: a card with no colour has an empty list.</summary>
    /// <remarks>
    /// Null and empty would mean the same thing to every reader, and a client that has to check
    /// both is a client that will check one. The nullable field exists only because a positional
    /// record cannot add a required parameter without breaking every construction site; the
    /// property is what callers use.
    /// </remarks>
    public IReadOnlyList<string> Farben => ManaColors ?? Array.Empty<string>();

    /// <summary>Catalogue printing identity, only on cards the viewer is authorized to know.</summary>
    public string SetCode { get; init; } = string.Empty;

    /// <summary>The literal collector number; leading zeros and suffixes are significant.</summary>
    public string CollectorNumber { get; init; } = string.Empty;

    /// <summary>
    /// The finish of this copy (<see cref="CardFinish"/>): foil, etched, or empty for an ordinary copy; null when
    /// the sender says nothing about finishes (an older server, a module's own projection).
    /// </summary>
    /// <remarks>
    /// Set with the card's printing identity and only on a card the viewer may know, so a foil copy in a hand or a
    /// library tells the other seats nothing.
    /// </remarks>
    public string? Finish { get; init; }

    /// <summary>
    /// The module-published current combat defender, not the attacking player. Optional for
    /// legacy views and modules without this projection; never emitted for hidden card details.
    /// </summary>
    public PlayerId? DefendingPlayer { get; init; }

    /// <summary>
    /// Exact current card attack target. This server names it only when both endpoints are disclosed; a server may also name
    /// a face-down card on the field, by the id its zone already shows. Null for legacy views and direct attacks.
    /// </summary>
    public CardInstanceId? AttackedCard { get; init; }

    /// <summary>
    /// Supplied attachment host, only when both endpoints are disclosed battlefield cards.
    /// Null for legacy senders, detached cards and withheld or stale relationships.
    /// </summary>
    public CardInstanceId? AttachedTo { get; init; }

    /// <summary>
    /// The printed mana cost as the client renders it, e.g. "{2}{G}".
    /// </summary>
    /// <remarks>
    /// Null means this view carried no cost - an older sender, or a card this projection does not
    /// fill in. Empty means the card prints no cost (a land). It is only ever set on a
    /// <see cref="CardView"/>, which the projection emits solely for cards the viewer may already
    /// see, so it cannot leak a hidden identity.
    /// </remarks>
    public string? PrintedManaCost { get; init; }

    /// <summary>Optional own-card funding estimate, never permission or a payment commitment.</summary>
    public ResourceFundingCost? ResourceCost { get; init; }

    /// <summary>Module-authorized tap-symbol availability; null means unknown, not false.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public bool? CanPayTapCost { get; init; }
    /// <summary>
    /// Optional funding estimates for the activated abilities of this own battlefield permanent,
    /// never permission or a payment commitment. Null means nothing was published; an empty list
    /// would mean the permanent has no priceable activation, which no module states today.
    /// </summary>
    public IReadOnlyList<ActivationFundingCost>? ActivationCosts { get; init; }
}

public sealed record DecisionView(DecisionId Id, DecisionKind Kind, string Prompt, IReadOnlyList<DecisionOption> Options, int MinSelections, int MaxSelections)
{
    /// <summary>All offered options must be returned in the chosen order.</summary>
    public bool RequiresOrdering { get; init; }

    /// <summary>Catalogue key of the question when the sender has one; the received English prompt stays the fallback.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? PromptKey { get; init; }

    /// <summary>The values <see cref="PromptKey"/> is filled with, as received.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<string>? PromptArgs { get; init; }
}

/// <summary>
/// Builds per-player views. This is the ONLY place allowed to turn a <see cref="MatchState"/>
/// into something that leaves the server, which is what makes hidden information enforceable.
/// </summary>
public interface IPlayerViewBuilder
{
    PlayerView Build(MatchState state, PlayerId viewer, IGameRules rules);

    /// <summary>An independent policy for snapshot views, or null to refuse previewing.</summary>
    /// <remarks>Preserve visibility restrictions without sharing mutable per-match state.</remarks>
    IPlayerViewBuilder? CreateSnapshotBuilder() => null;
}

/// <summary>
/// Default implementation. Visibility rules are delegated to the game module through
/// <see cref="IGameRules.CanSeeCard"/>, because what counts as hidden differs per TCG.
/// </summary>
public sealed class DefaultPlayerViewBuilder : IPlayerViewBuilder
{
    public IPlayerViewBuilder CreateSnapshotBuilder() => new DefaultPlayerViewBuilder();

    public PlayerView Build(MatchState state, PlayerId viewer, IGameRules rules) => Build(state, viewer, rules, null);

    /// <summary>The same view, from offers the caller already asked the rules for.</summary>
    /// <param name="offered">
    /// What <c>rules.GetLegalActions(state, viewer)</c> returned for this exact state, so a caller that had to ask
    /// first (a sandbox that skips the view where only a pass is offered) does not pay for the offers twice. Null
    /// asks the rules, as the overload without it does.
    /// </param>
    public PlayerView Build(MatchState state, PlayerId viewer, IGameRules rules, IReadOnlyList<LegalAction>? offered)
    {
        var viewerPlayer = state.Player(viewer);
        var zones = new List<ZoneView>();
        var known = new List<CardView>();
        var inspections = new List<CardInspectionView>();

        // <b>Ueber eine Kopie der Zonenliste.</b>
        //
        // state.Zones ist die lebende Sammlung, und GetLegalActions laeuft weiter unten in
        // diesem Aufbau - eine Regel, die dort etwas aufloest, kann eine Zone registrieren
        // (ExtraDeckFuellen tut das beim Setup, ExtraMonsterZoneVon beim Angebot). Die Folge war
        // ein Abbruch mitten im Durchlauf, ohne Zeile und ohne Aufrufer: "Collection was
        // modified; enumeration operation may not execute".
        //
        // Das war nicht die Kartenliste, die ich zuerst vermutet habe, sondern die Zonen. Beides
        // ist jetzt eine Kopie, und beides kostet eine Zuweisung pro Zone.
        foreach (var zone in state.Zones.ToList().OrderBy(z => (int)z.Kind))
        {
            foreach (var id in zone.Order.ToList())
            {
                var hidden = state.Cards.TryGet(id);
                if (hidden is not null && rules.CanInspectHiddenCard(state, viewer, hidden)
                    && (!rules.CanSeeCard(state, viewer, hidden) || zone.Kind == ZoneKind.Library))
                {
                    var printed = state.Cards.GetDefinition(id);
                    var numbers = rules.GetPrintedStatsForView(printed) ?? (printed.Stats.Power, printed.Stats.Toughness);
                    inspections.Add(new CardInspectionView(id, hidden.Zone, printed.Name, printed.OracleText,
                        printed.Types.ToArray(), numbers.Power, numbers.Toughness,
                        printed.SetCode, printed.CollectorNumber)
                    {
                        // The real printed cost, on the one channel the viewer is authorized for.
                        PrintedManaCost = CardManaCost.FromDefinition(printed),
                        Finish = hidden.Finish,
                    });
                }
            }

            // The stack is projected separately, below.
            if (zone.Kind == ZoneKind.Stack)
                continue;

            var refs = new List<CardRefView>();

            // <b>Ueber eine Kopie, nicht ueber die Zone selbst.</b>
            //
            // Zone.Order ist die interne Liste. Waehrend dieses Durchlaufs kann eine Regel eine
            // Karte bewegen - GetLegalActions wird weiter unten aufgerufen, und eine Regel, die
            // dort etwas aufloest, tut das auf der Zone, aus der hier gelesen wird. Die Folge war
            // "Collection was modified; enumeration operation may not execute" mitten im
            // View-Aufbau, ohne Zeile und ohne Test, der es provoziert haette: es brauchte ein
            // Deck, dessen Karten genau dann bewegt werden.
            //
            // Der Aufrufer sieht eine Zone, keine Liste. Die Kopie kostet eine Zuweisung pro Zone
            // und macht den Durchlauf stabil - und ein Absturz mitten im Aufbau eines Views ist
            // der schlechteste den es geben kann, weil der Client dann eine kaputte Sicht bekommt
            // statt einer Antwort.
            foreach (var cardId in zone.Order.ToList())
            {
                var card = state.Cards.Get(cardId);
                if (!rules.CanSeeCard(state, viewer, card))
                {
                    // Private-zone membership and order are secret too: counts travel below,
                    // but real IDs would let a viewer track cards through draws and shuffles.
                    // Public face-down field objects still need opaque references for targeting.
                    // Face-down supplementary decks of a variant are such
                    // piles: their ids were allocated in a public selection's order, so an id list
                    // would reconstruct the shuffled deck.
                    if (zone.Kind is not ZoneKind.Hand and not ZoneKind.Library and not ZoneKind.ExtraDeck
                        and not ZoneKind.PlanarDeck and not ZoneKind.SchemeDeck)
                        refs.Add(new CardRefView(cardId, null, false, card.IsTapped, card.IsAttacking, card.HasBeenBlocked));
                    continue;
                }

                var def = state.Cards.GetDefinition(cardId);
                refs.Add(new CardRefView(cardId, def.Name, true, card.IsTapped, card.IsAttacking, card.HasBeenBlocked));

                if (zone.Kind != ZoneKind.Library)
                {
                    var projected = ProjectCard(state, cardId, rules);
                    var funding = rules.GetResourceCostForView(state, card, viewer);
                    var tapCost = rules.GetTapCostAvailabilityForView(state, card, viewer);
                    // A permanent in play also prices its own activations, which are a separate
                    // number from casting the card and are only meaningful to its controller.
                    var activations = card.Zone.Kind == ZoneKind.Battlefield
                        ? rules.GetActivationCostsForView(state, card, viewer)
                        : null;
                    if (activations is { Count: > 0 })
                        projected = projected with { ActivationCosts = activations };
                    known.Add(projected with { ResourceCost = funding, CanPayTapCost = tapCost });
                }
            }

            zones.Add(new ZoneView(zone.Id, refs, zone.Count));
        }

        if (known.Any(card => card.BlockedBy.Count > 0))
        {
            // Combat edges may carry only references this view already exposes. Keep opaque
            // public field objects, but never bypass private-zone visibility through a stale edge.
            var projectedIds = zones.SelectMany(zone => zone.Cards).Select(card => card.Id).ToHashSet();
            for (var index = 0; index < known.Count; index++)
            {
                var card = known[index];
                if (card.BlockedBy.Count > 0)
                    known[index] = card with { BlockedBy = card.BlockedBy.Where(projectedIds.Contains).ToList() };
            }
        }

        if (known.Any(card => card.AttachedTo.HasValue))
        {
            var disclosed = zones.Where(zone => zone.Zone.Kind == ZoneKind.Battlefield)
                .SelectMany(zone => zone.Cards).Where(card => card.Revealed).Select(card => card.Id).ToHashSet();
            disclosed.ExceptWith(zones.SelectMany(zone => zone.Cards).Where(card => !card.Revealed).Select(card => card.Id));
            disclosed.IntersectWith(known.Select(card => card.Id));
            for (var index = 0; index < known.Count; index++)
            {
                var card = known[index];
                if (card.AttachedTo is { } host && (host == card.Id || !host.IsValid
                    || !disclosed.Contains(card.Id) || !disclosed.Contains(host)))
                    known[index] = card with { AttachedTo = null };
            }
        }

        var stack = state.Stack
            .Select(e => new StackView(
                e.Id,
                rules.GetStackDescription(state, viewer, e),
                e.Controller,
                e.Resolution.Targets
                    .Where(id => state.Cards.TryGet(id) is { } target
                        && rules.CanSeeCard(state, viewer, target))
                    .Select(id => new CardRefView(
                        id,
                        state.Cards.GetDefinition(id).Name,
                        true,
                        state.Cards.Get(id).IsTapped,
                        false,
                        false))
                    .ToList()) { AnnouncedDraw = rules.GetAnnouncedPlayerDraw(state, viewer, e) })
            .ToList();

        // The score comes from the game, and the rule about who may see it is the game's too. A
        // private score is reported as such rather than as a number the client is trusted to hide -
        // hidden client-side is not hidden.
        var score = rules.ScoreSystem;
        var scoreIsPublic = score.IsPublic;

        // Which pools are secret is the game's rule, not the core's: only a module knows that
        // "mana:Blue" is a mana pool rather than a counter. The core asks.
        var privatePrefixes = rules.PrivateResourcePrefixes;

        var players = state.Players.Select(p => new PlayerViewEntry(
            p.Id,
            p.DisplayName,
            p.Life,
            state.Zone(ZoneId.Of(ZoneKind.Hand, p.Id)).Count,
            // The public dictionary carries everything the rules DO let the other player see.
            // A private pool is removed here rather than in the client, which is the whole
            // point: the number never leaves the server.
            p.Resources.Amounts
                .Where(kv => !IsPrivate(kv.Key, privatePrefixes))
                .ToDictionary(kv => kv.Key, kv => kv.Value, StringComparer.OrdinalIgnoreCase),
            p.HasLost,
            p.LossReason,
            scoreIsPublic || p.Id == viewer ? score.ScoreOf(state, p.Id) : 0,
            scoreIsPublic,

            // The owner's own pools travel because CR 202.3b is a choice rule and a choice
            // needs the numbers it is made from. For every other player this is empty, and the
            // public Resources dictionary above is filtered of the same keys, so the pool is not
            // in there twice.
            p.Id == viewer
                ? p.Resources.Amounts
                    .Where(kv => kv.Value != 0 && IsPrivate(kv.Key, privatePrefixes))
                    .Select(kv => (kv.Key, kv.Value))
                    .ToList()
                : Array.Empty<(string, int)>())
            {
                PublicCounters = rules.GetPlayerPublicCountersForView(state, p.Id) is { Count: > 0 } publicCounters
                    ? Array.AsReadOnly(publicCounters.ToArray()) : Array.Empty<SourceCounterView>()
            }).ToList();

        IReadOnlyList<DecisionView> decisions = state.PendingDecisions.Count == 0 || !rules.ShouldShowPendingDecisionsInView(state)
            ? []
            : state.PendingDecisions
                .Where(d => d.Player == viewer)
                // Immutable option records still need an owned, sealed list: views must not edit pending authority.
                .Select(d => new DecisionView(d.Id, d.Kind, d.Prompt, Array.AsReadOnly(d.Options.ToArray()), d.MinSelections, d.MaxSelections)
                    { RequiresOrdering = d.RequiresOrdering })
                .ToList();

        /// <summary>Whether a resource key names a pool the other player may not see.</summary>
        static bool IsPrivate(string key, IReadOnlyList<string> prefixes)
        {
            foreach (var prefix in prefixes)
                if (key.StartsWith(prefix, StringComparison.Ordinal))
                    return true;

            return false;
        }

        var legalActions = offered ?? rules.GetLegalActions(state, viewer);
        if (legalActions.Any(offer => offer.Action is ApplyDecisionAction))
        {
            var projectedRequests = new Dictionary<DecisionRequest, DecisionRequest>();
            legalActions = legalActions.Select(offer =>
            {
                if (offer.Action is not ApplyDecisionAction answer) return offer;
                if (!projectedRequests.TryGetValue(answer.Request, out var request))
                {
                    var source = answer.Request;
                    // Answer shortcuts must not expose an authoritative request or its continuation key.
                    // Reuse one sealed snapshot per request rather than copying all options per shortcut.
                    request = new DecisionRequest(source.Id, source.Player, source.Kind, source.Prompt,
                        Array.AsReadOnly(source.Options.ToArray()), source.MinSelections, source.MaxSelections)
                    {
                        RequiresOrdering = source.RequiresOrdering,
                        MoveToZone = source.MoveToZone,
                        TapOnArrival = source.TapOnArrival
                    };
                    projectedRequests.Add(source, request);
                }
                return offer with { Action = answer with { Request = request,
                    Answer = new DecisionAnswer(answer.Answer.Id, Array.AsReadOnly(answer.Answer.SelectedOptionIds.ToArray())) } };
            }).ToArray();
        }
        // A module relationship cannot reveal a card absent from this viewer's normal projection.
        HashSet<CardInstanceId>? revealed = null, knownIds = null;
        for (var index = 0; index < known.Count; index++)
        {
            var card = known[index];
            if (card.AttackingPlayer is null || rules.GetAttackTarget(state, state.Cards.Get(card.Id)) is not { } target || target == card.Id) continue;
            revealed ??= zones.SelectMany(zone => zone.Cards).Where(reference => reference.Revealed).Select(reference => reference.Id)
                .Except(zones.SelectMany(zone => zone.Cards).Where(reference => !reference.Revealed).Select(reference => reference.Id)).ToHashSet();
            knownIds ??= known.Select(entry => entry.Id).ToHashSet();
            if (revealed.Contains(card.Id) && revealed.Contains(target) && knownIds.Contains(target))
                known[index] = card with { AttackedCard = target };
        }
        var outcome = rules.GetOutcome(state);
        var log = BuildLog(state, viewer, out var logOffset);
        return new PlayerView
        {
            Score = new ScoreView(score.Id, score.DisplayName, score.StartingScore),
            Viewer = viewer,
            TurnNumber = state.TurnNumber,
            Phase = state.Phase,
            PhaseStep = rules.GetPhaseStepForView(state),
            ActivePlayer = state.ActivePlayer,
            ActivePlayers = state.TurnTeams is null ? null : Array.AsReadOnly(state.ActivePlayers.ToArray()),
            PriorityPlayer = state.PriorityPlayer,
            RequiredActionPlayer = outcome is null ? rules.GetRequiredActionPlayerForView(state) : null,
            Players = players,
            Opponents = rules.GetOpponentsForView(state, viewer) is { } opponents
                ? Array.AsReadOnly(opponents.ToArray()) : null,
            Zones = zones,
            Stack = stack,
            AllKnownCards = known,
            InspectableCards = inspections,
            PendingDecisions = decisions,
            LegalActions = legalActions,
            Outcome = outcome,
            Log = log,
            LogOffset = logOffset,
            CardDamage = state.CardDamage.Build(state, viewer, rules, known),
            LifeGains = state.LifeGains.Build(viewer, score, players),
            PlayerDamage = state.PlayerDamage.Build(viewer, rules, players),
            // Public and viewer-independent: every seat gets the same throws; null until the first one.
            RandomOutcomes = state.RandomOutcomes.BuildFeed(),
        };
    }

    private static CardView ProjectCard(MatchState state, CardInstanceId id, IGameRules rules)
    {
        var card = state.Cards.Get(id);
        var def = state.Cards.GetDefinition(id);

        // ProjectCard is reached only after normal-detail disclosure, never by private inspection.
        var currentStats = rules.GetCardStatsForView(state, card);
        var power = currentStats?.Power ??
            (def.Stats.Power + card.StatModifiers.Where(m => m.Stat == "power").Sum(m => m.Delta));
        var toughness = currentStats?.Toughness ??
            (def.Stats.Toughness + card.StatModifiers.Where(m => m.Stat == "toughness").Sum(m => m.Delta));

        return new CardView(
            id,
            def.Name,
            def.OracleText,
            rules.GetCardTypesForView(state, card) ?? def.Types,
            rules.GetCardKeywordsForView(state, card) ?? def.Keywords,
            card.Counters.Select(c => (c.Type, c.Amount)).ToList(),
            power,
            toughness,
            card.Damage,
            card.IsTapped,
            card.IsAttacking ? card.AttackingPlayer : null,
            card.BlockedBy.ToList(),
            card.Controller,
            card.IsToken,
            def.ManaColors)
        {
            SetCode = def.SetCode,
            CollectorNumber = def.CollectorNumber,
            Finish = card.Finish,
            DefendingPlayer = card.IsAttacking ? rules.GetAttackDefender(state, card) : null,
            PrintedManaCost = CardManaCost.FromDefinition(def),
            AttachedTo = card.Zone.Kind == ZoneKind.Battlefield ? card.AttachedTo : null,
        };
    }

    private static IReadOnlyList<string> BuildLog(MatchState state, PlayerId viewer, out long offset)
    {
        const int maxEntries = 128, maxCharacters = 8192, maxLineCharacters = 1024;
        const string marker = " … [truncated]";
        var log = new Queue<string>();
        long total = 0;
        foreach (var line in state.ViewLogLines)
        {
            if (line.Audience is null || line.Audience == viewer.Value)
            {
                total++; log.Enqueue(line.Message ?? string.Empty);
                if (log.Count > maxEntries) log.Dequeue();
            }
        }

        // Only truncate retained tail lines; never allocate shortened copies of the entire match.
        // Authoritative events/replays remain intact, and the window is a contiguous authorized tail.
        var bounded = new List<string>(); var characters = 0;
        foreach (var original in log.Reverse())
        {
            var text = original;
            if (text.Length > maxLineCharacters)
            {
                var length = maxLineCharacters - marker.Length;
                if (char.IsHighSurrogate(text[length - 1])) length--;
                text = text[..length] + marker;
            }
            if (characters + text.Length > maxCharacters) break;
            bounded.Add(text); characters += text.Length;
        }
        bounded.Reverse(); offset = total - bounded.Count;
        return bounded;
    }
}
