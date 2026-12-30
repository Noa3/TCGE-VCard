// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;

namespace TCGEngine.Games.VCard;

/// <summary>
/// VCard TCG rules: a two-player match with the four phases of rule 6.2.0.1, the zone layout of
/// chapter 3, and the turn actions of 6.2.2.
/// </summary>
/// <remarks>
/// <para>
/// <b>What this implements.</b> The Setup Phase of 6.1.1 (rules version 10): the Starting Player by agreement or a coin
/// flip (6.1.1.2), seven-card opening hands redrawn until they hold a PL8 VTuber (6.1.1.4b; a room may switch on the
/// opening-hand assist instead), Board Setup with face-down VTubers (6.1.1.5) and the Reveal Phase of each player's
/// first turn (6.1.1.6, with the Erupt timing of 8.1) - <c>VCardRules.Setup.cs</c>. The four phases of a turn, one draw
/// in the Draw Phase (6.2.1.2), the Turn Actions of 6.2.2.2 (a PL8 VTuber to the Active Spot or a Backstage Spot, up to
/// two Supports, one Mascot replacing the Active one (4.1.2.3-4), one World, Lock, evolving the Active VTuber, and
/// discarding three to draw two), the shared World Spot (3.3.0.1), the empty-deck rule (8.2.10.1, <b>not</b> a loss),
/// an empty Active Spot refilled from the Backstage outside of combat (1.1.0.5), combat (7.1-7.3) and the After Combat
/// Phase (7.4). Timing (4.6): the Queue, Priority, Snap and Reinforcement speed with When before After
/// (<c>VCardRules.Timing.cs</c>): a Reinforcement is played in response, also in the opponent's turn. Printed card
/// effects run when the reader (<see cref="VCardEffectReader"/>) reads the whole text; a card it refuses still plays as a
/// blank body and the refusal is visible on the card (<see cref="GetCardKeywordsForView"/>); a refused Reinforcement is
/// never offered, because it can only be played in response to the event it names.
/// </para>
/// <para>
/// <b>What it does not implement, so nobody has to find out by playing</b> (each with its paragraph; the conformance
/// table of round 4 lists every row). Cancel (8.3.4), Immediate speed (4.6.1) and priority windows on effects
/// triggered while something resolves (4.6.3.1): the cards that need them are refused. Allies on a Backstage VTuber
/// count for that VTuber's effects and in a tie's Backstage total (7.3.1.3, <see cref="BackstagePowerLevelOf"/>; pinned by
/// <c>AnAllysPlOnABackstageVtCountsInTheTiesBackstageTotal</c>). Since rules version 11 a Backstage VTuber evolves (6.2.2.2h),
/// an Ally attaches to any VTuber its player controls and follows it (4.1.3.5a), the lower forms of an evolution lie
/// under it until it leaves the board (4.1.1.3, 8.2.11.2) and a PL8 VTuber goes onto the Backstage Spot its player
/// chooses (3.1.3, 4.1.1.4a, 6.1.1.5a) - <c>VCardRules.Board.cs</c>.
/// </para>
/// <para>
/// <b>Two properties this module deliberately does not inherit from the engine's defaults.</b>
/// <see cref="CertifiesClosedDomain"/> stays false and <see cref="AdmitMatch"/> accepts: VCard's
/// card text is not implemented, so certifying a closed domain would either refuse every deck or
/// claim a guarantee that does not exist. Admission behaviour that produces another game's refusals is
/// exactly what must not be copied here.
/// </para>
/// </remarks>
public sealed partial class VCardRules : IGameRules
{
    /// <summary>Bumped when a change here makes an old replay replay differently.</summary>
    /// <remarks>7: the room's generic <c>format</c> option is read (a hosted Quick or Marathon room played to
    /// three points before), and the format names carry the game prefix. 8: the After Combat Phase (7.4) and the
    /// complete-tie variant (7.3.1.8b) run, Elemental Advantage (4.3.1.2) counts, printed card effects run (Snap, Lock as
    /// a turn action, Echo, Passive heads, tokens, Mana, Coins; <see cref="VCardEffectReader"/>), Boosts whose effect
    /// runs are discarded after resolving (4.1.3.4c), and the Power Level terms for counters, statuses, Allies and
    /// Worlds are computed.</remarks>
    /// <para>9: a second Mascot replaces the Active one (4.1.2.3) and one Mascot may be played per turn (4.1.2.4);
    /// "Neutral" no longer counts as an Element (5.1.1.2); a Power Level has no lower limit (4.2.0.3, the floor at zero
    /// is gone); Passive static effects of VTubers and Mascots count (term <c>Passives</c>); Erupt, Bloom, discard,
    /// Undertow and evolution events, Fuel, Invoke, Crit(X), "for each" counts, revealing and looking at the top of a
    /// deck, Coins spending, an opponent's choice between two effects.</para>
    /// <para>10: the Setup Phase follows 6.1.1 - the Starting Player by a coin flip from the match's random source
    /// (6.1.1.2, or the seat named by <see cref="StartingPlayerKey"/>), opening hands redrawn until they hold a PL8
    /// VTuber (6.1.1.4b; the room option <see cref="OpeningHandAssistKey"/> deals one PL8 instead), Board Setup face down
    /// (6.1.1.5), the Reveal Phase of each first turn (6.1.1.6) with the setup's Erupts at its end (8.1); the Queue,
    /// Priority and Reinforcement speed (4.6.1-4.6.5, Reinforcements read and played in response); "When" evolution
    /// effects before the evolution's draw (4.6.6.2); PL9 to PL10 draws two (4.1.1.6b); one World per turn (4.1.4.2);
    /// discard three, draw two (6.2.2.2a); an empty Active Spot refilled outside of combat (1.1.0.5).</para>
    /// <para>11: any VTuber a player controls evolves, an offer per lower form (6.2.2.2h); an Ally attaches to any VTuber
    /// its player controls - AttachedSupport slot 1 + k for Backstage Spot k - and follows it when it moves, or goes to the
    /// discard pile when it leaves the board (4.1.3.5a, 4.1.1.3e, 7.4.1.1, 8.2.11.2); the lower forms of an evolution lie
    /// under it, out of play (OutsideTheGame slot of the spot), until it leaves the board (4.1.1.3, 8.2.11.2); a PL8 VTuber
    /// goes onto the Backstage Spot its player chooses - an offer per free spot (<c>ChosenModes</c>) and, in the Board
    /// Setup, one VTuber and then its spot at a time (3.1.3, 4.1.1.4a, 6.1.1.5a).</para>
    /// <para>12: a memory of the turn (what was played, evolved, attached, Locked, discarded), effects that react to more
    /// events, standing rules, an optional Crit, a World's own ability once per player and turn, a World replaced by a new one
    /// counts as discarded by the player of the new one; choosing two, counting what was done, both players doing the same,
    /// tokens and Status Effects removed from one VTuber.</para>
    /// <para>13: Chibidoki's "VT's adjacent to a VT of the same element", D.A.D.'s coin flips for a chosen Backstage VT, Sweet
    /// Doughmain's evolution draw replaced by Power Level, Chat's change of Pairing (8.1 Corrupt) and the Food of Doki's True Form
    /// that triggers when it is discarded (<c>VCardRules.Effects.Final8.cs</c>); Artist Alley's question before a discard, and a Crit
    /// inside an instruction seen like any other (<c>VCardRules.Effects.Final9.cs</c>).</para>
    public const string Version = "13";

    /// <summary>Stable id of this ruleset. Part of replay compatibility.</summary>
    public const string GameIdValue = "vcard";

    /// <summary>Key under which the format's name travels in <see cref="MatchConfig.Options"/>.</summary>
    public const string FormatKey = "vcard-format";

    /// <summary>The key the server uses for every game: <c>MatchRoom</c> puts the room's format here.</summary>
    private const string GenericFormatKey = "format";

    /// <summary>
    /// Option for a lesson: <c>"true"</c> deals every library in deck-list order instead of shuffling it.
    /// </summary>
    /// <remarks>
    /// <b>Not a rule, a lesson's prop.</b> The in-game tutorial asks the learner to play a VTuber, a Mascot, a
    /// second VTuber, a World and an evolution in their first turn; with a shuffled deck the card a step names
    /// may simply not be in hand, and the step would wait for something the player cannot do. A room never
    /// sets this key (the server passes only <c>format</c>), so no hosted match can be stacked.
    /// </remarks>
    public const string StackedLibraryKey = "vcard-stacked-library";

    /// <summary>
    /// Option for a lesson with stacked libraries: the turn of the first round both players begin with, <c>"6"</c> for the
    /// last one before combat (7.1.0.1).
    /// </summary>
    /// <remarks>
    /// <b>Not a rule, a lesson's prop</b>, like <see cref="StackedLibraryKey"/>, and read only together with it: the turns
    /// before count as taken without anything having happened in them. Everything after that is an ordinary match.
    /// </remarks>
    public const string OpeningTurnKey = "vcard-opening-turn";

    /// <summary>Rule 3.1.3.1: four Backstage Spots.</summary>
    public const int BackstageSlots = 4;

    /// <summary>Rule 6.2.2.2b: up to two Supports in a Main Phase.</summary>
    public const int SupportsPerTurn = 2;

    /// <summary>The Active Spot's slot number, used as the attachment slot for Supports.</summary>
    private const int ActiveSpotSlot = 0;

    /// <summary>Resource key counting the Supports played this turn.</summary>
    private const string SupportsPlayedKey = "vcard:supports-played";

    /// <summary>The stat name a per-card Power Level modifier writes (8.2.10.1).</summary>
    private const string PowerLevelStat = "powerLevel";

    /// <summary>Source tag of the empty-deck reduction, so it can be told apart from later effects.</summary>
    private const string EmptyDeckSource = "vcard:empty-deck";

    /// <summary>
    /// Resource key counting how many turns this seat has taken in the current round.
    /// </summary>
    /// <remarks>
    /// In <see cref="PlayerState.Resources"/> because that is snapshotted and restored; a field on this
    /// object would look identical in a live match and be silently gone after a rollback. Rule 7.1.0.1
    /// counts turns <em>per player</em>, which is why every seat carries its own counter.
    /// </remarks>
    private const string TurnsTakenKey = "vcard:turns-taken";

    private readonly VCardCatalog _catalogue;
    private readonly Dictionary<string, IReadOnlyList<string>> _decks = new(StringComparer.Ordinal);
    private readonly Dictionary<PlayerId, string> _deckBySeat = new();

    private VCardFormat _format = VCardFormat.Standard;
    private bool _stackedLibraries;

    /// <summary>
    /// The score system for the format this match resolved, replaced during <see cref="Setup"/>.
    /// </summary>
    /// <remarks>
    /// Bound to the format rather than to a constant, because rule 2.1.0.1 makes the winning number
    /// the format's decision. It starts as Standard so that a caller reading <see cref="ScoreSystem"/>
    /// before setup gets a coherent answer instead of null.
    /// </remarks>
    private VCardScoreSystem _scoreSystem = new(VCardFormat.Standard);

    /// <summary>Loads the shipped catalogue. The convenience path for tests and single-match use.</summary>
    public VCardRules() : this(VCardCatalog.Load())
    {
    }

    /// <summary>Builds rules over a given catalogue.</summary>
    public VCardRules(VCardCatalog catalogue)
    {
        ArgumentNullException.ThrowIfNull(catalogue);
        _catalogue = catalogue;
    }

    /// <summary>Builds rules over a catalogue and the decks a lobby may name.</summary>
    /// <param name="catalogue">The card catalogue.</param>
    /// <param name="decks">Deck id to card ids.</param>
    /// <param name="format">
    /// The format this ruleset plays, or null for Standard. Carried explicitly so a rules instance
    /// created for snapshot inspection plays the same format as the match it inspects - a Quick match
    /// restored from a snapshot must not quietly resume at three points.
    /// </param>
    public VCardRules(
        VCardCatalog catalogue,
        IReadOnlyDictionary<string, IReadOnlyList<string>> decks,
        VCardFormat? format = null)
        : this(catalogue)
    {
        ArgumentNullException.ThrowIfNull(decks);

        foreach (var (deckId, list) in decks)
            _decks[deckId] = list;

        if (format is not null)
        {
            _format = format;
            _scoreSystem = new VCardScoreSystem(format);
        }
    }

    /// <inheritdoc />
    public string GameId => GameIdValue;

    /// <inheritdoc />
    public string RulesVersion => Version;

    /// <summary>Rule 6.2.0.1: the four phases, named once so no literal drifts.</summary>
    public const string PhaseStartOfTurn = "Start of Turn";
    public const string PhaseDraw = "Draw";
    public const string PhaseMain = "Main";
    public const string PhaseTurnEnd = "Turn End";

    /// <summary>Rule 6.2.0.1: the four phases of a turn; the Setup Phase (6.1.1) and the Reveal Phase (6.1.1.6) come before them.</summary>
    public IReadOnlyList<string> Phases => PhaseNames;

    private static readonly string[] PhaseNames =
        [PhaseSetup, PhaseReveal, PhaseStartOfTurn, PhaseDraw, PhaseMain, PhaseTurnEnd];

    /// <summary>Rule 3.1.2.1: one Active Spot, held by the VTuber that fights.</summary>
    public static ZoneId ActiveSpot(PlayerId player) => ZoneId.OfSlot(ZoneKind.ActiveSpot, player, 0);

    /// <summary>Rule 3.1.3.1: four Backstage Spots, ordered left to right (7.4.2.2).</summary>
    public static ZoneId BackstageSlot(PlayerId player, int slot) => ZoneId.OfSlot(ZoneKind.Backstage, player, slot);

    /// <summary>Rule 3.1.1.2 and 3.1.1.3: one Mascot Spot.</summary>
    public static ZoneId MascotSpot(PlayerId player) => ZoneId.Of(ZoneKind.MascotSlot, player);

    /// <summary>Rule 3.3.0.1: one World Spot that all players share.</summary>
    public static ZoneId WorldSpot => new(ZoneKind.WorldZone, null);

    /// <summary>
    /// The score system: points (rule 2.1.0.1), never the inherited life total.
    /// </summary>
    /// <remarks>
    /// Without this override the engine would publish a life total starting at 20 and a loss at zero,
    /// which is the engine default's answer to a question VCard answers differently. The number that wins is the
    /// format's, so this is the format-bound instance rather than a static one.
    /// </remarks>
    public IScoreSystem ScoreSystem => _scoreSystem;

    /// <inheritdoc />
    public IGameRules CreateSnapshotRules() => new VCardRules(_catalogue, _decks, _format);

    /// <inheritdoc />
    public void RegisterDeck(string deckId, IReadOnlyList<string> cardIds)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(deckId);
        ArgumentNullException.ThrowIfNull(cardIds);

        _decks[deckId] = cardIds;
    }

    /// <inheritdoc />
    public void LoadCards(MatchState state)
    {
        ArgumentNullException.ThrowIfNull(state);

        foreach (var definition in VCardDefinitions.Build(_catalogue).Values)
            state.Cards.RegisterDefinition(definition);
    }

    /// <inheritdoc />
    public void Setup(MatchState state, MatchConfig config, IRandomSource rng, IEffectRuntime runtime)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(runtime);

        _format = ResolveFormat(config);
        _stackedLibraries = config.Options.TryGetValue(StackedLibraryKey, out var stackedOption)
            && string.Equals(stackedOption, "true", StringComparison.Ordinal);

        // The score system is bound to the format that setup just resolved, because the format is
        // what decides how many points win (2.1.0.1).
        _scoreSystem = new VCardScoreSystem(_format);
        var opaqueIds = OptionIsTrue(config, OpaqueCardIdsKey);

        // ---------------------------------------------------------------- zones
        foreach (var player in state.Players)
        {
            state.RegisterZone(ActiveSpot(player.Id));

            for (var slot = 0; slot < BackstageSlots; slot++)
                state.RegisterZone(BackstageSlot(player.Id, slot));

            state.RegisterZone(MascotSpot(player.Id));

            // Supports attach to a VTuber, one zone per spot number. Registered here rather than on
            // first use: an unregistered zone is a KeyNotFoundException at the table, which is how
            // the first run of the support test failed.
            state.RegisterZone(ZoneId.OfSlot(ZoneKind.AttachedSupport, player.Id, ActiveSpotSlot));

            // Rules version 11: the lower forms of an evolution lie under its spot (G15, StackOf). The attachment zones of
            // the Backstage Spots (4.1.3.5a, slot 1 + k) are registered when the first card goes there (EnsureZone): the
            // client's stage places AttachedSupport slot 0 only and keeps the generic table for any other registered one.
            foreach (var stack in StackZones(player.Id))
                state.RegisterZone(stack);
        }

        // The World Spot is shared, so it is registered once for the table.
        state.RegisterZone(WorldSpot);

        for (var seat = 0; seat < state.Players.Count && seat < config.Players.Count; seat++)
        {
            var deckListId = config.Players[seat].DeckListId;
            if (!string.IsNullOrWhiteSpace(deckListId))
                _deckBySeat[state.Players[seat].Id] = deckListId;
        }

        // Rule 6.1.1.2: the Starting Player, by the agreed seat or a coin flip from the match's random source. The turn
        // order begins with them; the combat winner starts each later round (7.4.3.1). A fixture's open start keeps
        // rules version 9's first seat.
        var openStart = OptionIsTrue(config, OpenStartKey);
        var first = ChooseStartingPlayer(state, config, rng, runtime, openStart);
        state.ActivePlayer = first;
        state.PriorityPlayer = first;
        state.TurnNumber = 1;

        // The module owns rotation (rule 6.2.0.1 walks four phases and then hands over), so it also
        // owns the order. Without this, AdvanceTurnOrder throws "Turn order is empty" - measured on
        // the first pass test rather than assumed.
        state.SetTurnOrder(state.Players.Select(player => player.Id).OrderBy(id => id == first ? 0 : 1));

        // The core reads these three together when it asks who may act; setting only the first left a
        // chain start that belonged to the previous phase, which is how a handover can look like a
        // priority the engine never granted. Other turn-based modules set all three for the same reason.
        state.PriorityChainStart = first;
        state.StartedWithPriority = first;

        foreach (var player in state.Players)
        {
            player.Resources.Set(SupportsPlayedKey, 0);
            if (_stackedLibraries && config.Options.TryGetValue(OpeningTurnKey, out var opening)
                && int.TryParse(opening, out var turn) && turn > 1 && turn <= _format.TurnsPerRound)
                player.Resources.Set(TurnsTakenKey, turn - 1);

            // The engine seeds Life from config.StartingLife, whose default is 20 - a life total, not a VCard score.
            // VCard's score starts at zero (2.1.0.1), so setup writes the starting score instead of
            // inheriting a life total. Measured without this: every seat began at 20, the clamp in
            // ChangeScore pinned both at the target, and GetOutcome reported a draw before the first
            // turn - ten tests red for one line.
            player.Life = _scoreSystem.StartingScore;
        }

        // ---------------------------------------------------------------- libraries
        foreach (var player in state.Players)
        {
            var deck = DeckOf(player.Id);
            var library = ZoneId.Of(ZoneKind.Library, player.Id);

            // A lesson's stacked deck is dealt in list order - the first entry is the first card drawn - so the
            // tutorial can promise the cards its steps ask for (see StackedLibraryKey). Every other match shuffles.
            var stacked = _stackedLibraries;

            // Instance ids used to follow the deck list, so a face-down card's id named its list position and a
            // published list named the card. With the option the same block of ids is handed out in a dealt order.
            // Recordings without the option keep the list order, because their actions name those ids.
            var ids = deck.Select(_ => state.NextCardInstanceId()).ToArray();
            if (opaqueIds && !stacked)
            {
                var dealt = rng.Fork("card-ids");
                for (var i = ids.Length - 1; i > 0; i--)
                {
                    var j = dealt.NextInt(i + 1);
                    (ids[i], ids[j]) = (ids[j], ids[i]);
                }
            }

            var next = 0;
            foreach (var definitionId in stacked ? Enumerable.Reverse(deck) : deck)
            {
                var card = new CardInstance(
                    new CardInstanceId(ids[next++]),
                    definitionId,
                    library,
                    player.Id,
                    player.Id);

                state.Cards.Add(card);
                state.Zone(library).InsertAtTop(card.Id);
            }

            if (!stacked)
                runtime.Shuffle(library);
        }

        // ---------------------------------------------------------------- opening hands (6.1.1.4)
        // Seven cards each (6.1.1.4a, the format's number), redrawn until they hold a PL8 VTuber (6.1.1.4b) - or, with
        // the room's opening-hand assist, one PL8 VTuber dealt from the library. A fixture's open start keeps rules
        // version 9's plain seven cards.
        var assist = OptionIsTrue(config, OpeningHandAssistKey);
        _dealing = true;
        try
        {
            foreach (var player in state.Players)
            {
                if (openStart)
                    DealFromLibrary(state, player.Id, runtime, _format.StartingHandSize);
                else
                    DealOpeningHand(state, player.Id, runtime, rng, assist, _stackedLibraries);
            }
        }
        finally
        {
            _dealing = false;
        }

        if (openStart)
        {
            // Rules version 9's start (a fixture's prop, OpenStartKey): the first turn begins in its Start of Turn Phase
            // with an empty board, and the opening hands' Erupts trigger now, in turn order.
            state.Phase = PhaseStartOfTurn;
            foreach (var player in state.TurnOrder)
            {
                foreach (var id in state.Zone(ZoneId.Of(ZoneKind.Hand, player)).Order.ToList())
                    Enqueue(state, state.Cards.Get(id), VCardTrigger.OnDraw, player, firstPlayed: false, programId: state.Cards.Get(id).DefinitionId);
            }

            if (EffectsPending(state))
                Pump(state, runtime);
            return;
        }

        // 8.1 Erupt: "If a card with Erupt is drawn during the Setup Phase, the Erupt does not trigger until the end of the
        // Reveal Phase" - each opening-hand card is marked, and each player's first turn begins with that Reveal Phase.
        foreach (var player in state.Players)
        {
            foreach (var id in state.Zone(ZoneId.Of(ZoneKind.Hand, player.Id)).Order)
                state.Cards.Get(id).Tags.Add(SetupDrawnTag);
            player.Delayed.Add(new DelayedEffect(PhaseReveal, null, RevealDueKind, 0, string.Empty));
        }

        // ---------------------------------------------------------------- Board Setup (6.1.1.5)
        // The Starting Player places first, then the other player (6.1.1.5a); then the Starting Player's first turn
        // begins with its Reveal Phase (6.1.1.5b). Each step is a question at the head of the effect queue.
        state.Phase = PhaseSetup;
        foreach (var player in state.TurnOrder)
            Queue(state).Add(new VCardPendingEffect { Kind = BoardSetupStep, Controller = player.Value });
        Queue(state).Add(new VCardPendingEffect { Kind = SetupEndStep, Controller = first.Value });
        Pump(state, runtime);
    }

    /// <summary>
    /// Reads the format from the match options. An unknown name is refused, never replaced.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>A previous version was a no-op.</b> It compared the option against Standard's name and
    /// returned <see cref="VCardFormat.Standard"/> in both branches, so a lobby asking for one point
    /// silently played to three - and the setting the owner asked for looked configurable while doing
    /// nothing. A format without effect is worse than no format.
    /// </para>
    /// <para>
    /// <b>And the next version read the wrong key.</b> It read only <see cref="FormatKey"/>, which the tests
    /// set, while the server hands every module the room's format as <c>Options["format"]</c>
    /// (<c>MatchRoom</c>): every hosted VCard room played to three points whatever its format said (found in
    /// review; <c>VCardRoomFormatTests</c> starts a room through the lobby and failed for Quick and Marathon).
    /// The module's own key still wins when it is given, as other modules' do; the generic one is what a room sends.
    /// </para>
    /// </remarks>
    private static VCardFormat ResolveFormat(MatchConfig config)
    {
        var name = config.Options.TryGetValue(FormatKey, out var own) && !string.IsNullOrWhiteSpace(own) ? own
            : config.Options.TryGetValue(GenericFormatKey, out var generic) ? generic : null;
        if (string.IsNullOrWhiteSpace(name))
            return VCardFormat.Standard;

        return VCardFormat.ByName(name)
            ?? throw new InvalidOperationException(
                $"Unknown VCard format '{name}'. Known formats: "
                + $"{string.Join(", ", VCardFormat.All.Select(format => format.Name))}.");
    }

    /// <summary>The cards of one seat's deck.</summary>
    /// <remarks>
    /// Throws for a seat nobody supplied a deck for. An empty library is not a loss in this game
    /// (8.2.10.1), so a seat with no deck would play forever with nothing to draw - an exception at
    /// setup names the seat instead.
    /// </remarks>
    private IReadOnlyList<string> DeckOf(PlayerId player)
    {
        if (_deckBySeat.TryGetValue(player, out var deckId) && _decks.TryGetValue(deckId, out var deck))
            return deck;

        if (_decks.Count == 1)
            return _decks.Values.First();

        throw new InvalidOperationException(
            $"No deck was assigned to seat {player}. VCard has no loss for an empty library "
            + "(8.2.10.1), so a seat without a deck would never reach a result.");
    }

    /// <inheritdoc />
    /// <remarks>
    /// Rule 4.6.5: the active player has priority during their turn until a Queue begins (4.6.5.2); then the opponent
    /// (4.6.4.2) and whoever the Queue hands it to (4.6.4.5), until the Queue is resolved and the active player has it
    /// again (4.6.5.3). <see cref="MatchState.PriorityPlayer"/> carries it, and the room's bot driver reads it.
    /// </remarks>
    public bool HasPriority(MatchState state, PlayerId player) =>
        state.PriorityPlayer == player;

    /// <inheritdoc />
    public bool AllowsPriorityActions(PlayerId player) => true;

    /// <inheritdoc />
    /// <remarks>
    /// A hand is hidden from the opponent (3.2.0.1) and a deck from everyone - its order too: a deck search or a reveal
    /// shows its cards in the question the effect asks (each option names its card) and in the log line, not through
    /// the view. A VTuber placed face down in Board Setup (6.1.1.5a) is known to its owner, who placed it, and to nobody
    /// else until its Reveal Phase turns it face up (6.1.1.6b): the opponent's view holds a reference without a name in
    /// its spot. Everything else on the board, the discard piles and the World are public.
    /// </remarks>
    public bool CanSeeCard(MatchState state, PlayerId viewer, CardInstance card) => card.Zone.Kind switch
    {
        ZoneKind.Library => false,
        ZoneKind.Hand => card.Zone.Owner == viewer,
        ZoneKind.ActiveSpot or ZoneKind.Backstage when card.IsFaceDown => card.Owner == viewer,
        ZoneKind.OutsideTheGame or ZoneKind.AttachedSupport => card.Zone.Owner == viewer || !LiesUnderFaceDown(state, card),
        _ => true,
    };

    /// <summary>
    /// Whether a card of an evolution stack or an attachment zone lies under a face-down VTuber: what lies under a card is known
    /// as that card is, so nothing under a face-down one is told to the other seat. Such a card cannot lie there by the rules
    /// today; the view must still not be the place that would show it if a later rule put it there.
    /// </summary>
    private static bool LiesUnderFaceDown(MatchState state, CardInstance card)
    {
        if (card.Zone.Owner is not { } owner) return false;
        var spot = card.Zone.Slot == ActiveSpotSlot ? ActiveSpot(owner) : BackstageSlot(owner, card.Zone.Slot - 1);
        return state.TryGetZone(spot, out var zone) && zone.Order.Any(id => state.Cards.Get(id).IsFaceDown);
    }

    /// <inheritdoc />
    /// <remarks>
    /// Empty, and deliberately so: VCard's state-based checks in this slice are deck-building rules
    /// (checked before the match) and spot counts (checked when a card is played). The rules that
    /// would belong here - a VTuber reduced to zero power level, an illegal board after an effect -
    /// arrive with combat and power-level modifiers, which are not implemented yet.
    /// </remarks>
    public IReadOnlyList<string> ApplyStateBasedActions(MatchState state, IEffectRuntime runtime) =>
        Array.Empty<string>();

    /// <inheritdoc />
    public void Execute(MatchState state, GameAction action, IEffectRuntime runtime)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(action);
        ArgumentNullException.ThrowIfNull(runtime);

        switch (action)
        {
            // 4.6.4.4: while the Queue waits, the player with priority plays a Reinforcement onto it.
            case PlayCardAction response when WindowOpen(state):
                PlayResponse(state, response, runtime);
                break;

            case PlayCardAction play:
                BumpTurn(state, play.Player, TurnActionKey);
                PlayFromHand(state, play, runtime);
                break;

            case ActivateAbilityAction ability:
                BumpTurn(state, ability.Player, TurnActionKey);
                if (ability.AbilityId == WorldAbilityId)
                    UseWorldAbility5(state, ability, runtime); // [v1]
                else
                    LockWithQueue(state, ability, runtime);
                break;

            case TakeSpecialAction special:
                BumpTurn(state, special.Player, TurnActionKey);
                TakeDiscardThree(state, special, runtime);
                break;

            case ApplyDecisionAction answer:
                ExecuteAnswer(state, answer, runtime);
                break;

            // Whatever still waits to resolve belongs to a match that is over.
            case ConcedeAction concede:
                runtime.PlayerLost(concede.Player, "Conceded");
                return;

            // 4.6.4.5-6: a pass while the Queue waits hands priority over or starts the resolution.
            case PassPriorityAction when WindowOpen(state):
                PassInQueue(state);
                break;

            case PassPriorityAction:
                AdvancePhase(state, runtime);
                break;
        }

        // Events seen while the action ran (a card drawn with Erupt, a discarded card with a discard effect) queue their
        // effects wherever they happen; they resolve here, after the action, in the order they were seen. Then the Queue
        // of 4.6.4 resolves its next items once nothing else waits (4.6.4.7), and an empty Active Spot is refilled (1.1.0.5).
        if (EffectsPending(state))
            Pump(state, runtime);
        ContinueQueue(state, runtime);
        SettleActiveSpots(state, runtime);
        if (Compared8(state)) // [final8] Chat: a Pairing moved by the action's last step; Doki's True Form: its Food gone
        {
            Pump(state, runtime);
            ContinueQueue(state, runtime);
        }

        PlCompared5(state); // [v1] "gained/lost PL this turn"
    }

    /// <summary>
    /// Moves a validated hand card onto its spot, or onto a VTuber for a Support (8.2.3.1: playing is the move), and puts
    /// the play on the Queue (4.6.4.1), where its effects wait for the opponent's response or resolve at once.
    /// </summary>
    private void PlayFromHand(MatchState state, PlayCardAction play, IEffectRuntime runtime)
    {
        var card = state.Cards.Get(play.Card);
        var definition = state.Cards.GetDefinition(play.Card);
        var vcard = _catalogue.Require(definition.Id);

        if (vcard.Kind == VCardCardKind.Vt)
        {
            if (vcard.PowerLevel == 8)
            {
                // Active if it is free, otherwise the leftmost free Backstage Spot (3.1.3.1, 7.4.2.2).
                // Validate refused the case where neither exists, so the spot is there.
                var active = ActiveSpot(state.ActivePlayer);

                // G16: the Backstage Spot the play names (ChosenModes), else the left-most free one.
                var destination = state.Zone(active).Count == 0
                    ? active
                    : ChosenBackstageSlot(play) is { } chosen
                        ? BackstageSlot(state.ActivePlayer, chosen)
                        : FreeBackstageSlot(state, state.ActivePlayer)
                          ?? throw new InvalidOperationException(
                              "No free Backstage Spot, but Validate admitted the play.");

                runtime.MoveCard(card.Id, destination);
                BeginQueue(state, PlayItem(state, card, vcard, evolved: false, fromLevel: 0), runtime);
                return;
            }

            // Evolution (4.1.1.3b): the lower form leaves play and the higher one takes its spot - the Active Spot or a
            // Backstage Spot (6.2.2.2h). Attachments stay in the AttachedSupport zone, which belongs to the spot rather
            // than to the card, so 4.1.1.3e ("attached cards remain") holds without extra bookkeeping.
            var current = EvolutionBase(state, state.ActivePlayer, vcard, play.Targets)
                          ?? throw new InvalidOperationException("No lower form to evolve, but Validate admitted the play.");
            var spot = current.Zone;
            var currentLevel = _catalogue.Require(state.Cards.GetDefinition(current.Id).Id).PowerLevel ?? 0;

            // 4.1.1.3e: buffs, debuffs, status effects and counters remain on the evolved VTuber, and so does its
            // Locked state - it is the same VTuber at a higher level.
            var carried = current.Counters.Select(counter => counter.Clone()).ToList();
            var modifiers = current.StatModifiers.ToList();
            var locked = current.IsTapped;

            // The lower form is not "discarded" by an evolution (4.1.1.3): no discard event for it. Rules version 11 (G15):
            // it lies under the Evolution, out of play, until the VTuber leaves the board (StackOf, FollowHost).
            _evolving = true;
            try
            {
                runtime.MoveCard(current.Id, StackOf(spot));
            }
            finally
            {
                _evolving = false;
            }

            runtime.MoveCard(card.Id, spot);
            HandOverAttachments(state, spot, current.Id, card.Id);
            card.Counters.AddRange(carried);
            card.StatModifiers.AddRange(modifiers);
            card.IsTapped = locked;

            // Rules 4.1.1.5b and 4.1.1.6b: the evolution draws one card (PL8 to PL9) or two (PL9 to PL10) when it
            // resolves - after the "When" effects it triggers (4.6.6.2), see QueueEvolutionDraw.
            BeginQueue(state, PlayItem(state, card, vcard, evolved: true, fromLevel: currentLevel), runtime);
            return;
        }

        if (vcard.Kind == VCardCardKind.World)
        {
            // Rule 3.3.0.1: the previous World is replaced, not stacked.
            RecordWorldReplaced5(state, vcard); // [v1] "If you replaced the Active World with one of a different element"
            foreach (var existing in state.Zone(WorldSpot).Order.ToList())
                runtime.MoveCard(existing, ZoneId.Of(ZoneKind.Graveyard, state.Cards.Get(existing).Owner));

            runtime.MoveCard(card.Id, WorldSpot);
            BeginQueue(state, PlayItem(state, card, vcard, evolved: false, fromLevel: 0), runtime);
            return;
        }

        if (vcard.Kind == VCardCardKind.Mascot)
        {
            // Rule 4.1.2.3: the Active Mascot is discarded and the new one becomes the Active Mascot.
            RecordMascotReplaced5(state, vcard); // [v1] "If you replaced your Mascot with one of a different element this turn"
            MascotPlayed5(state, state.ActivePlayer); // [choices5] the evolve bar that lasts until the other seat plays a Mascot
            foreach (var existing in state.Zone(MascotSpot(state.ActivePlayer)).Order.ToList())
                runtime.MoveCard(existing, ZoneId.Of(ZoneKind.Graveyard, state.Cards.Get(existing).Owner));

            runtime.MoveCard(card.Id, MascotSpot(state.ActivePlayer));
            BeginQueue(state, PlayItem(state, card, vcard, evolved: false, fromLevel: 0), runtime);
            return;
        }

        // A Support: attach to the chosen VTuber, or to the Active one when no target was given.
        var target = play.Targets.Count > 0
            ? state.Cards.Get(play.Targets[0])
            : state.Zone(ActiveSpot(state.ActivePlayer)).Order
                .Select(state.Cards.Get)
                .FirstOrDefault();

        if (target is null)
            throw new InvalidOperationException($"Support '{definition.Id}' was played with no VTuber to attach to.");

        // Rule 4.1.3.4c: a Boost or Reinforcement resolves and is discarded; only an Ally stays
        // attached. Attaching is the representation this module can honour today.
        //
        // The slot mirrors the spot the VTuber occupies - 0 is the Active Spot, 1 + k Backstage Spot k (rules version 11,
        // 4.1.3.5a) - rather than being derived from the card id. A card id is a long that has nothing to do with a board
        // position, and using it as a slot number would have made every attachment its own zone. The card also names its
        // VTuber, so it follows that VTuber when it moves (FollowHost).
        PayBoostCost6(state, runtime, play, vcard); // [final6] "discard 1 card before playing a Boost"
        runtime.MoveCard(card.Id, EnsureZone(state, AttachmentsOf(target.Zone)));
        card.AttachedTo = target.Id;

        state.Player(state.ActivePlayer).Resources.Set(
            SupportsPlayedKey,
            state.Player(state.ActivePlayer).Resources[SupportsPlayedKey] + 1);

        BeginQueue(state, PlayItem(state, card, vcard, evolved: false, fromLevel: 0), runtime);
    }

    /// <summary>
    /// Walks the four phases of rule 6.2.0.1, and wraps into the next player's turn. A player's first turn begins with
    /// the Reveal Phase instead of Start of Turn and goes on to the Draw Phase (6.1.1.6a, 6.1.1.6d).
    /// </summary>
    private void AdvancePhase(MatchState state, IEffectRuntime runtime)
    {
        switch (state.Phase)
        {
            case PhaseReveal:
                // 6.1.1.6d: no face-down VTuber left, the Reveal Phase ends and the player moves on to the Draw Phase.
                state.Phase = PhaseDraw;
                return;

            case PhaseStartOfTurn:
                state.Phase = PhaseDraw;
                return;

            case PhaseDraw:
                // Rule 6.2.1.2: exactly one card, at the start of the Draw Phase. [cards3] A Havoc draw cap binds it too.
                DrawCards(state, runtime, state.ActivePlayer, 1);
                state.Phase = PhaseMain;
                return;

            case PhaseMain:
                state.Phase = PhaseTurnEnd;
                OnTurnEndBegins(state, runtime);
                return;

            case PhaseTurnEnd:
            {
                OnTurnEnded(state);
                var finisher = state.ActivePlayer;
                state.Player(finisher).Resources.Set(
                    TurnsTakenKey,
                    state.Player(finisher).Resources[TurnsTakenKey] + 1);

                // Rule 7.1.0.1: once every player has taken the format's turns, the round moves into
                // combat. Combat is not a turn (7.1.0.2) and offers no Turn Actions, so it is resolved
                // here instead of becoming a phase a player could act in.
                PlayerId? combatWinner = null;
                if (state.Players.All(player => player.Resources[TurnsTakenKey] >= _format.TurnsPerRound))
                {
                    combatWinner = ResolveCombat(state);

                    foreach (var player in state.Players)
                        player.Resources.Set(TurnsTakenKey, 0);

                    // 7.4: the After Combat Phase's effect steps (unlock, Decay, After Combat Passives, Echo, then
                    // Food and Coins). Not after the deciding point: the match is over (7.4.3.2).
                    if (GetOutcome(state) is null)
                        OnAfterCombat(state, combatWinner, runtime);
                }

                // Rule 7.4.3.1: the player who won combat begins the next round. A complete tie has no
                // winner (7.3.1.8a), and then the turn simply passes on in order.
                var order = state.TurnOrder.ToList();
                var starter = combatWinner ?? state.AdvanceTurnOrder();

                state.NextTurnPlayerIndex = Math.Max(0, order.IndexOf(starter));
                state.ActivePlayer = starter;
                // [choices5] A window an After Combat effect opened (an Echo answered by Shift D) keeps its priority holder
                // (4.6.5.1): before this, the new turn's starter took priority and nobody could act.
                state.PriorityPlayer = Effects(state)?.Interrupt is { Resolving: false } open ? new PlayerId(open.Priority) : starter;
                // The chain start belongs to the player who holds priority now, not to the seat that
                // held it a phase ago. Leaving it behind is how a handover can look like a priority
                // the engine never granted.
                state.PriorityChainStart = starter;
                state.StartedWithPriority = starter;
                state.TurnNumber++;
                state.Player(starter).Resources.Set(SupportsPlayedKey, 0);

                // 6.1.1.6a: a player's first turn begins with their Reveal Phase (after the start-of-turn effects, which
                // happen "at the very beginning of a Player's turn").
                var reveal = TakeRevealDue(state, starter);
                state.Phase = reveal ? PhaseReveal : PhaseStartOfTurn;
                if (GetOutcome(state) is null)
                {
                    OnTurnStarted(state, runtime);
                    if (reveal)
                        BeginReveal(state, starter, runtime);
                }

                return;
            }

            // Setup has no pass: its questions are the only moves (Validate refuses a pass while they wait).
            // A missing default is a silent deadlock: MatchState.Phase starts as "Untap", so a restored
            // or future phase name would make passing do nothing at all rather than fail loudly.
            default:
                throw new InvalidOperationException(
                    $"VCard has no phase '{state.Phase}'. Known phases: {string.Join(", ", PhaseNames)}.");
        }
    }

    /// <summary>
    /// Resolves the round's combat and returns its winner, or null on a complete tie (7.3.1.8a).
    /// </summary>
    /// <remarks>
    /// <b>The Power Level total is the printed level of the Active VTuber, and nothing else yet.</b>
    /// Rule 7.2.0.2 also counts PL counters, statuses, Mascot pairing, the Mascot elemental bonus,
    /// Allies and Worlds - every one of those is printed card text this module does not read. What it
    /// does read is the evolution link, which is structured data, so a side that evolved genuinely has
    /// a higher number. Saying that plainly is what keeps this from looking like a full 7.2.
    /// </remarks>
    private PlayerId? ResolveCombat(MatchState state)
    {
        var seats = state.Players.Select(player => player.Id).ToList();

        var levels = seats.ToDictionary(id => id, id => PowerLevelOf(state, id).Total);
        var best = levels.Values.Max();
        var leaders = levels.Where(pair => pair.Value == best).Select(pair => pair.Key).ToList();

        if (leaders.Count == 1)
            return AwardPoint(state, leaders[0]);

        // 7.3.1.1 and 7.3.1.2: add the Backstage Power Levels, taking the number the poorer board holds.
        var take = seats.Min(id => BackstagePowerLevels(state, id).Count);
        var totals = seats.ToDictionary(
            id => id,
            id => levels[id] + BackstagePowerLevels(state, id).Take(take).Sum());

        var top = totals.Values.Max();
        var tied = totals.Where(pair => pair.Value == top).Select(pair => pair.Key).ToList();

        // 7.3.1.8a: a complete tie awards no point and declares no winner.
        return tied.Count == 1 ? AwardPoint(state, tied[0]) : null;
    }

    /// <summary>Rule 7.3.0.2: the player who won combat is rewarded one point.</summary>
    private PlayerId AwardPoint(MatchState state, PlayerId player)
    {
        // Through the score system, not through Life: the clamp and the format's target live there.
        _scoreSystem.ChangeScore(state, player, 1);
        return player;
    }

    /// <summary>
    /// The items of one side's Power Level, per rule 7.2.0.2.
    /// </summary>
    /// <remarks>
    /// <b>Every term of 7.2.0.2 appears, implemented or not.</b> A term that is silently absent is
    /// indistinguishable from a term that contributes zero, and the difference is the whole point: two
    /// of the seven are computed here, and the other five say so in the list rather than disappearing.
    /// </remarks>
    public VCardPowerLevel PowerLevelOf(MatchState state, PlayerId player)
    {
        ArgumentNullException.ThrowIfNull(state);

        return new VCardPowerLevel(
        [
            // The printed level of whatever stands in the Active Spot. Because evolution puts the higher
            // form into the spot, an evolved VTuber contributes its higher level here by construction.
            new VCardPowerTerm("Evolution", "7.2.0.2", PrintedPowerLevel(state, player), true),

            // PL counters from card effects ("+1 PL to ..."), plus Food: 8.1 Feed raises Power Level by one per token.
            new VCardPowerTerm("PowerLevelCounters", "7.2.0.2 / 8.1", CounterLevel(ActiveInstance(state, player)), true),

            // Status Effects on the VTuber or its spot: a Burned spot is -2 PL (8.1 Burn). Decay and Exalt write
            // PL counters when they apply (after combat, on a move), so they are counted above.
            new VCardPowerTerm("StatusEffects", "7.2.0.2 / 8.1", StatusLevel(state, ActiveInstance(state, player)), true),

            // 4.1.2.6 pairs a Mascot through the personality it shares with its VTuber, and 4.1.2.6b
            // requires the same set. Both fields exist, so the term is computed rather than skipped.
            new VCardPowerTerm("MascotPairing", "7.2.0.2 / 4.1.2.6", MascotPairingBonus(state, player), true),

            // 4.1.2.5 is a fixed rule value that needs only two structured fields, so it is computed.
            new VCardPowerTerm("MascotElementBonus", "4.1.2.5", MascotElementBonus(state, player), true),

            // Allies attached to the Active VTuber whose printed bonus the reader reads ("+1 PL.", 4.1.3.5).
            new VCardPowerTerm("Allies", "7.2.0.2 / 4.1.3.5", AllyBonus(state, player), true),

            // The Active World's conditional-ongoing bonus (4.1.4.4, 4.4.1.5), when the reader reads it.
            new VCardPowerTerm("Worlds", "7.2.0.2 / 4.1.4.4", WorldBonus(state, ActiveInstance(state, player)), true),

            // Passive VTubers' and Mascots' conditional-ongoing effects (4.4.1.5) on either side ("+1 PL to this VT
            // for each ...", "Coastline: -1 PL to VT's affected by a status effect"), when the reader reads them.
            new VCardPowerTerm("Passives", "4.4.1.5", PassiveBonus(state, ActiveInstance(state, player)), true),

            // 4.3.1.2: +1 PL while the Active VTuber has Elemental Advantage over the opponent's Active VTuber, on
            // the ring of 4.3.1.1 (decision VD15). Not one of the seven items 7.2.0.2 lists, but a Power Level the
            // rules grant during combat; without it two symmetric boards tie forever (measured: endless matches).
            new VCardPowerTerm("ElementalAdvantage", "4.3.1.2", ElementalAdvantage(state, player), true),
        ]);
    }

    /// <summary>
    /// Rule 4.1.2.6c: while the Active Mascot is Paired with the Active VTuber, that VTuber gains +1 PL.
    /// </summary>
    /// <remarks>
    /// <b>Stacked with 4.1.2.5, and that is a reading rather than a quotation.</b> The two bonuses sit in
    /// separate paragraphs with separate conditions - "same element" and "Paired" - and no paragraph says
    /// one replaces the other; 4.1.2.6d even shows pairing moving between VTubers, which only makes sense
    /// if it is its own bonus. Neither of the two Mascot <c>clarifications</c> in the corpus addresses the
    /// case. So a Mascot that is both element-matched and paired contributes +2, and the tests state that
    /// composition openly instead of letting the total hide it.
    /// </remarks>
    private int MascotPairingBonus(MatchState state, PlayerId player)
    {
        // [cards3] 8.1 Corrupt: while a VTuber of the player is Corrupted, the Active Mascot is Paired with that one (PairedWith).
        return ActiveInstance(state, player) is { } active && PairedWith(state, player, active) ? 1 : 0;
    }

    /// <summary>
    /// The element ring of 4.3.1.1 as the integration decided it (VD15, docs/research/vcard/rules/EXTRACTION.md):
    /// Fire over Grass, Grass over Platinum, Platinum over Electric, Electric over Water, Water over Fire, and Divine
    /// over Chaos. The cards' own strength column deviates on 81 identities and is deliberately not used.
    /// </summary>
    private static readonly Dictionary<string, string> AdvantageOver = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Fire"] = "Grass",
        ["Grass"] = "Platinum",
        ["Platinum"] = "Electric",
        ["Electric"] = "Water",
        ["Water"] = "Fire",
        ["Divine"] = "Chaos",
    };

    /// <summary>Rule 4.3.1.2: +1 when this side's Active VTuber has Elemental Advantage over the other Active VTuber.</summary>
    /// <remarks>
    /// A face-down Active VTuber (6.1.1.5a, before its Reveal Phase) shows no Element, so neither side has advantage
    /// over it or with it: the view of the other seat must not learn the hidden card's Element from a +1.
    /// </remarks>
    private int ElementalAdvantage(MatchState state, PlayerId player)
    {
        // [cards3] Seat 0 is default(PlayerId), so "other != default" lost it as the other side: seat 1 never had Elemental
        // Advantage (found by the Shield test). The other side is looked up by presence.
        var others = state.Players.Select(p => p.Id).Where(id => id != player).ToList();
        if (others.Count == 0)
            return 0;
        var other = others[0];
        if (ActiveInstance(state, player) is { IsFaceDown: true } || ActiveInstance(state, other) is { IsFaceDown: true })
            return 0;
        var mine = ActiveVt(state, player);
        var theirs = ActiveVt(state, other);
        if (mine?.Element is null || theirs?.Element is null)
            return 0;
        // [cards3] The Shields: "Your Opp's Active VT does not get elemental advantage from this VT" (an Ally on that VTuber).
        if (ShieldedFromAdvantage(state, ActiveInstance(state, other)))
            return 0;
        return AdvantageOver.TryGetValue(mine.Element, out var beaten)
               && string.Equals(beaten, theirs.Element, StringComparison.OrdinalIgnoreCase) ? 1 : 0;
    }

    /// <summary>The card in this side's Mascot Spot, or null.</summary>
    private VCardCard? ActiveMascot(MatchState state, PlayerId player) =>
        state.Zone(MascotSpot(player)).Order
            .Select(state.Cards.Get)
            .Select(card => _catalogue.Require(state.Cards.GetDefinition(card.Id).Id))
            .FirstOrDefault();

    /// <summary>The card in this side's Active Spot, or null.</summary>
    private VCardCard? ActiveVt(MatchState state, PlayerId player) =>
        state.Zone(ActiveSpot(player)).Order
            .Select(state.Cards.Get)
            .Select(card => _catalogue.Require(state.Cards.GetDefinition(card.Id).Id))
            .FirstOrDefault();

    /// <summary>The printed level of the card in this side's Active Spot, or 0 when it is empty.</summary>
    /// <remarks>
    /// "Printed" is the base the modifiers start from, not the answer: 8.2.10.1 reduces every VTuber's
    /// Power Level by one, and it does so as a modifier on the card so a snapshot restores it. The value
    /// this returns is the printed level <em>plus</em> those modifiers, which is what 7.2.0.2 totals.
    /// </remarks>
    private int PrintedPowerLevel(MatchState state, PlayerId player)
    {
        var active = state.Zone(ActiveSpot(player)).Order
            .Select(state.Cards.Get)
            .FirstOrDefault();

        if (active is null)
            return 0;

        var card = _catalogue.Require(state.Cards.GetDefinition(active.Id).Id);
        return EffectiveLevel(active, card);
    }

    /// <summary>
    /// A card's Power Level: its printed level plus every modifier that writes <see cref="PowerLevelStat"/>.
    /// </summary>
    /// <remarks>
    /// <b>Not floored: rule 4.2.0.3 says "There is no upper or lower limit to the Power Level of a VT."</b> An earlier
    /// version floored this at zero. Measured in the soak: every VTuber drained by 8.2.10.1 ended at the same zero, the
    /// remaining bonuses matched, and the round was a complete tie forever - a floor the rules do not have was one of
    /// the causes of matches that never end.
    /// </remarks>
    private static int EffectiveLevel(CardInstance instance, VCardCard card)
    {
        var level = card.PowerLevel ?? 0;

        foreach (var modifier in instance.StatModifiers)
        {
            if (string.Equals(modifier.Stat, PowerLevelStat, StringComparison.Ordinal))
                level += modifier.Delta;
        }

        return level;
    }

    /// <summary>
    /// Rule 4.1.2.5: an Active Mascot provides +1 PL to its Active VTuber if they share an element.
    /// </summary>
    /// <remarks>
    /// <b>A fixed rule value, not printed text - which is why it needs no card reader.</b> Measured
    /// before implementing: all 212 playable Mascots carry an element and all 636 playable VTubers do
    /// too, so this compares two values that are always present, and the Mascot reaches its spot
    /// because <c>Execute</c> has a branch for the kind.
    /// </remarks>
    private int MascotElementBonus(MatchState state, PlayerId player)
    {
        var mascot = state.Zone(MascotSpot(player)).Order
            .Select(state.Cards.Get)
            .Select(card => _catalogue.Require(state.Cards.GetDefinition(card.Id).Id))
            .FirstOrDefault();

        if (mascot?.Element is null)
            return 0;

        var active = state.Zone(ActiveSpot(player)).Order
            .Select(state.Cards.Get)
            .Select(card => _catalogue.Require(state.Cards.GetDefinition(card.Id).Id))
            .FirstOrDefault();

        if (active?.Element is null)
            return 0;

        return string.Equals(active.Element, mascot.Element, StringComparison.OrdinalIgnoreCase) ? 1 : 0;
    }

    /// <summary>The leftmost free Backstage Spot (7.4.2.2), or null when all four are taken.</summary>
    /// <remarks>
    /// The spots are ordered left to right, and adjacency (8.3.5) is read from that order by the effects (<c>AdjacentVts</c>:
    /// neighbouring Backstage spots, never the Active Spot). 4.1.1.4a and 6.1.1.5a let a player put a PL8 VTuber on any empty
    /// Backstage Spot: since rules version 11 the player chooses it (G16: an offer per free spot carried in
    /// <c>PlayCardAction.ChosenModes</c>, because <c>Targets</c> holds card instances and not zones; and a spot question in
    /// the Board Setup), and this left-most free one is the default when they do not choose.
    /// </remarks>
    private static ZoneId? FreeBackstageSlot(MatchState state, PlayerId player)
    {
        for (var slot = 0; slot < BackstageSlots; slot++)
        {
            var zone = BackstageSlot(player, slot);
            if (state.Zone(zone).IsEmpty)
                return zone;
        }

        return null;
    }

    /// <summary>Every Backstage VTuber's Power Level, highest first.</summary>
    /// <remarks>
    /// <b>Calculated per VTuber by <see cref="BackstagePowerLevelOf"/>, which states its own reading of
    /// 7.3.1.3:</b> the card's own level, pairing counted (4.1.2.6d allows a Mascot to pair with a Backstage
    /// VTuber), the element bonus not (4.1.2.5 names "its Active VTuber"). An earlier note here said the list
    /// was always empty because nothing could reach a Backstage spot; <see cref="FreeBackstageSlot"/> places
    /// VTubers there since, the native table check shows full rows, and
    /// <c>ABackstageVTuberShowsThePairingItWouldFightWith</c> exercises a paired Backstage VTuber.
    /// </remarks>
    private List<int> BackstagePowerLevels(MatchState state, PlayerId player)
    {
        var levels = new List<int>();
        var mascot = ActiveMascot(state, player);

        for (var slot = 0; slot < BackstageSlots; slot++)
        {
            foreach (var id in state.Zone(BackstageSlot(player, slot)).Order)
            {
                var instance = state.Cards.Get(id);
                levels.Add(BackstagePowerLevelOf(state, mascot, instance));
            }
        }

        levels.Sort((left, right) => right.CompareTo(left));
        return levels;
    }

    /// <summary>
    /// One Backstage VTuber's Power Level, calculated "in the same way" as the Active one (7.3.1.3).
    /// </summary>
    /// <remarks>
    /// <b>Same rules, fewer terms - and each omission is a quotation, not an oversight.</b> The element
    /// bonus of 4.1.2.5 is written for "its Active VTuber", so it stays on the Active Spot. Pairing is
    /// counted, because 4.1.2.6d explicitly allows a Mascot to be paired with a Backstage VTuber. The
    /// evolution term is the printed level of the card itself, which is what a Backstage VTuber
    /// contributes.
    /// </remarks>
    private int BackstagePowerLevelOf(MatchState state, VCardCard? mascot, CardInstance instance)
    {
        var card = _catalogue.Require(instance.DefinitionId);
        var printed = EffectiveLevel(instance, card)
                      + CounterLevel(instance) + StatusLevel(state, instance) + StaticBonus(state, instance).Total;

        return mascot is not null && PairedWith(state, instance.Controller, instance) // [cards3] a Corrupted VTuber is the Paired one
            ? printed + 1
            : printed;
    }

    /// <summary>
    /// A disclosed VTuber's Power Level for the view: the level it fights with as Power, its own level as
    /// Toughness. Null for every other kind, which keeps the generic projection.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Why the view needs this at all.</b> The printed level travels in <c>CardStats.Extra</c>, which no
    /// view carries, so a client could not show the one number a VCard player compares every turn: before
    /// this hook every VTuber reached the table as 0/0.
    /// </para>
    /// <para>
    /// <b>Two numbers, both computed here.</b> Power is what combat would compare right now: the itemised
    /// total of 7.2.0.2 on the Active Spot (<see cref="PowerLevelOf"/>), the Backstage reckoning of 7.3.1.3
    /// on a Backstage spot, and the card's own level anywhere else. Toughness is the card's own level -
    /// printed plus the modifiers of 8.2.10.1 (negative values are possible, 4.2.0.3). A client that shows "PL 9 (8)" is reading
    /// these two values; it never adds a bonus itself. Read-only: nothing here changes the state.
    /// </para>
    /// </remarks>
    public (int Power, int Toughness)? GetCardStatsForView(MatchState state, CardInstance card)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(card);

        if (_catalogue.Find(card.DefinitionId) is not { Kind: VCardCardKind.Vt, PowerLevel: not null } printed)
            return null;

        var own = EffectiveLevel(card, printed);
        var fighting = card.Zone switch
        {
            { Kind: ZoneKind.ActiveSpot, Owner: { } owner } => PowerLevelOf(state, owner).Total,
            { Kind: ZoneKind.Backstage, Owner: { } owner } => BackstagePowerLevelOf(state, ActiveMascot(state, owner), card),
            _ => own,
        };

        return (fighting, own);
    }

    /// <summary>
    /// The printed Power Level, on a card offered from a deck. The three stages of an evolution line share one name, so
    /// without it a search shows the same VTuber three times and nobody can tell which one evolves into which.
    /// </summary>
    public (int Power, int Toughness)? GetPrintedStatsForView(CardDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        return _catalogue.Find(definition.Id) is { Kind: VCardCardKind.Vt, PowerLevel: { } level } ? (level, level) : null;
    }

    /// <inheritdoc />
    public bool AllowsActionDuringDecision(MatchState state, GameAction action) => action is ConcedeAction;

    /// <inheritdoc />
    public ActionResult Validate(MatchState state, GameAction action)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(action);

        // A player may leave at any time: on the other seat's turn, in the Setup Phase and while a question is open.
        if (action is ConcedeAction)
            return ActionResult.AcceptedResult;

        // An answer to a question an effect asked (Core's decision mechanism, Decisions.cs).
        if (action is ApplyDecisionAction answer)
            return ValidateAnswer(state, answer);

        // [cards3] A window opened while an effect resolves: the effect waits, the player with priority responds or passes.
        if (InterruptOpen(state))
            return ValidateInWindow(state, action);

        // 4.6.4.7: the Queue resolves before anything else happens; MatchEngine already blocks everything but the
        // answer while a question is open, and this names the reason for any other caller.
        if (EffectsPending(state))
            return ActionResult.Rejected("A card effect is still resolving; its question must be answered first.");

        // 4.6.4.3: while the Queue waits, the player with priority may play Reinforcements or pass - nothing else.
        if (WindowOpen(state))
            return ValidateInWindow(state, action);

        // 6.1.1.1: the Setup Phase is not a turn; its questions are its only moves.
        if (state.Phase == PhaseSetup)
            return ActionResult.Rejected("Rule 6.1.1.1: the Setup Phase is not a turn, and no Turn Action can be taken in it.");

        if (action is ActivateAbilityAction ability) // [v1] a World's ability (VCardRules.Effects.Triggers5.cs) or a Lock
            return ability.AbilityId == WorldAbilityId ? ValidateWorldAbility5(state, ability) : ValidateLock(state, ability);

        if (action is TakeSpecialAction special)
            return ValidateDiscardThree(state, special);

        // Outside a Queue the active player has priority (4.6.5.2), and that includes passing. Accepting a pass from the
        // other seat let an opponent end a Main Phase that was not theirs, which is what this branch refuses.
        if (action is PassPriorityAction)
        {
            return action.Player == state.ActivePlayer
                ? ActionResult.AcceptedResult
                : ActionResult.Rejected(
                    "Only the active player may pass; the other seat has no turn to end.");
        }

        if (action is not PlayCardAction play)
            return ActionResult.Rejected("VCard supports playing a card from hand, Locking a card, discarding three to draw two and passing.");

        if (play.Player != state.ActivePlayer)
            return ActionResult.Rejected("Only the active player may act.");

        if (state.Phase != PhaseMain)
            return ActionResult.Rejected($"Cards may only be played in the Main Phase, not in '{state.Phase}'.");

        var card = state.Cards.Get(play.Card);
        if (card.Zone.Kind != ZoneKind.Hand)
            return ActionResult.Rejected("Only a card in hand can be played.");

        var vcard = _catalogue.Require(state.Cards.GetDefinition(play.Card).Id);

        // 4.6.3.1 / 4.1.3.6a: a Reinforcement is played in response to the opponent's card or action, when its condition
        // is met (it is offered then), never as a plain Main Phase play.
        if (vcard.Kind == VCardCardKind.Support && EffectTypes.SubtypeOf(vcard) == VCardSupportSubtype.Reinforcement)
            return ActionResult.Rejected("Rule 4.6.3.1: a Reinforcement is played in response to the opponent, when its condition is met.");

        // [v1] Standing effects on plays: "can only play one Support", "may not play a Mascot next turn" (Triggers5).
        if (PlayRefusal5(state, vcard, play) is { } standing)
            return ActionResult.Rejected(standing);
        if (BoostCostRefusal6(state, vcard, play) is { } boostCost) // [final6] "discard 1 card before playing a Boost"
            return ActionResult.Rejected(boostCost);

        // Rule 4.1.4.2 (6.2.2.2f): one World per turn.
        if (vcard.Kind == VCardCardKind.World && TurnCount(state, state.ActivePlayer, PlayedKindPrefix + VCardCardKind.World) >= 1)
            return ActionResult.Rejected("Rule 4.1.4.2: a player may play one World per turn.");

        // G16 (3.1.3, 4.1.1.4a): a chosen Backstage Spot must be a free one, and is only chosen when the Active Spot is taken.
        if (ChosenBackstageSlot(play) is { } chosenSlot)
        {
            if (vcard is not { Kind: VCardCardKind.Vt, PowerLevel: 8 } || state.Zone(ActiveSpot(state.ActivePlayer)).Count == 0
                || chosenSlot is < 0 or >= BackstageSlots || !state.Zone(BackstageSlot(state.ActivePlayer, chosenSlot)).IsEmpty)
                return ActionResult.Rejected("Rule 4.1.1.4a: a Power Level 8 VTuber is played onto an empty Backstage Spot when the Active Spot is taken.");
        }

        if (vcard.Kind == VCardCardKind.Vt && vcard.PowerLevel == 8
            && state.Zone(ActiveSpot(state.ActivePlayer)).Count > 0)
        {
            // Rule 3.1.3.1: four Backstage Spots. A third through fifth VTuber goes to the leftmost free
            // one (7.4.2.2 orders them left to right).
            if (FreeBackstageSlot(state, state.ActivePlayer) is null)
            {
                return ActionResult.Rejected(
                    $"Rule 3.1.3.1: all {BackstageSlots} Backstage Spots are taken, and rule 3.1.2.1 "
                    + "allows one Active Spot.");
            }
        }

        // Rule 4.1.1.3b: evolving means playing the same VTuber at a higher Power Level onto one you
        // control. 4.1.1.3c forbids skipping a step and 4.1.1.3h forbids crossing sets - both are
        // already encoded in the catalogue's evolution link, so the link is what is checked rather
        // than re-deriving the rules from the printed fields. 6.2.2.2h: any VTuber the player controls, the Active
        // one or one on the Backstage (rules version 11; earlier versions evolved the Active VTuber only).
        if (vcard.Kind == VCardCardKind.Vt && vcard.PowerLevel != 8)
        {
            var bases = EvolutionBases(state, state.ActivePlayer, vcard);
            if (bases.Count == 0)
            {
                return ActionResult.Rejected(
                    $"{vcard.Name} (Power Level {vcard.PowerLevel}) is an Evolution: it must be played onto its own lower form, and you control no such VTuber (4.1.1.3b, 4.1.1.3h).");
            }

            if (play.Targets.Count > 0 && bases.All(candidate => candidate.Id != play.Targets[0]))
            {
                return ActionResult.Rejected(
                    $"{vcard.Name} (Power Level {vcard.PowerLevel}) can only be played onto a VTuber you control that is its own lower form (4.1.1.3b, 6.2.2.2h).");
            }
        }

        // Rule 4.1.2.4: one Mascot per turn. A second one is not refused for the occupied spot: 4.1.2.3 replaces the
        // Active Mascot (an earlier version refused it with 3.1.1.2, which only says there is one Mascot Spot).
        if (vcard.Kind == VCardCardKind.Mascot && TurnCount(state, state.ActivePlayer, PlayedKindPrefix + VCardCardKind.Mascot) >= 1)
            return ActionResult.Rejected("Rule 4.1.2.4: a player may play one Mascot per turn.");

        if (vcard.Kind == VCardCardKind.Support)
        {
            var played = SupportsCounted5(state, state.ActivePlayer); // [v1] a World may leave Reinforcements uncounted
            if (played >= SupportsPerTurn)
            {
                return ActionResult.Rejected(
                    $"Rule 6.2.2.2b: at most {SupportsPerTurn} Supports may be played in a Main Phase.");
            }

            // Rule 4.1.3: a Support attaches to a VTuber. Without one there is no legal play, and
            // offering it anyway handed Execute an action it had to throw on - measured by the
            // playability test, which takes the first offer it is given.
            var hasTarget = play.Targets.Count > 0
                            || state.Zone(ActiveSpot(state.ActivePlayer)).Count > 0;

            if (!hasTarget)
            {
                return ActionResult.Rejected(
                    "A Support needs a VTuber to attach to, and the Active Spot is empty.");
            }

            if (play.Targets.Count > 0)
            {
                var target = state.Cards.Get(play.Targets[0]);
                var vcardTarget = _catalogue.Require(state.Cards.GetDefinition(play.Targets[0]).Id);

                // 4.1.3.5a/c (rules version 11): any VTuber the player controls, the Active one or one on the Backstage.
                if (vcardTarget.Kind != VCardCardKind.Vt || !IsVtSpot(target.Zone) || target.Zone.Owner != state.ActivePlayer
                    || target.IsFaceDown)
                {
                    return ActionResult.Rejected(
                        "A Support can only attach to a VTuber in play.");
                }
            }

            // 8.1 Submerge: "that VTuber may not have Allies attached to them".
            var host = play.Targets.Count > 0 ? state.Cards.Get(play.Targets[0]) : ActiveInstance(state, state.ActivePlayer);
            if (EffectTypes.SubtypeOf(vcard) == VCardSupportSubtype.Ally && host is not null && host.CounterTotal(VCardTokens.Submerge) > 0)
            {
                return ActionResult.Rejected("Rule 8.1 (Submerge): a Submerged VTuber may not have Allies attached to it.");
            }

            // [cards3] A Shield's "Must be attached to a Fire VT"; Havoc: "cannot attach Allies to ... this turn".
            if (EffectTypes.SubtypeOf(vcard) == VCardSupportSubtype.Ally && host is not null
                && AllyAttachRefusal(state, vcard, host, play.Player) is { } refusal)
            {
                return ActionResult.Rejected(refusal);
            }
        }

        return ActionResult.AcceptedResult;
    }

    /// <inheritdoc />
    /// <remarks>
    /// Only the player with priority is offered anything (4.6.5.1): outside a Queue the active player, while the Queue
    /// waits the player it handed priority to - their pass ("Pass") and the Reinforcements that answer it. The other seat
    /// gets no offer at all rather than a pass the rules would refuse.
    /// </remarks>
    public IReadOnlyList<LegalAction> GetLegalActions(MatchState state, PlayerId player)
    {
        ArgumentNullException.ThrowIfNull(state);

        // [cards3] A window opened while an effect resolves: the player it gave priority to responds or passes.
        if (InterruptOpen(state))
            return WindowOffers(state, player);

        // While an effect waits for an answer, the answer is the only move (PlayerView.PendingDecisions carries it).
        if (EffectsPending(state))
            return [];

        if (WindowOpen(state))
            return WindowOffers(state, player);

        if (player != state.ActivePlayer || state.Phase == PhaseSetup)
            return [];

        // Every offer carries the player it is offered to. Without this the action defaults to seat 0,
        // and the module's own validation refuses its own recommendation as soon as the active seat is
        // not seat 0 - measured by the playability test, which submits exactly what it is offered.
        var actions = new List<LegalAction>
        {
            new(
                new PassPriorityAction { Player = player },
                state.Phase == PhaseMain ? "End the Main Phase" : "Continue"),
        };

        if (state.Phase != PhaseMain)
            return actions;

        foreach (var id in state.Zone(ZoneId.Of(ZoneKind.Hand, player)).Order)
            actions.AddRange(PlayOffers(state, player, id));

        // 6.2.2.2g: Lock an Unlocked card with Lock.
        actions.AddRange(LockOffers(state, player));
        actions.AddRange(WorldAbilityOffers5(state, player)); // [v1] "Players may use this ability once on their turn"

        // 6.2.2.2a: discard three cards and draw two, while no other Turn Action was taken this turn.
        var discardThree = new TakeSpecialAction { PermissionId = DiscardThreeDrawTwoId, Player = player };
        if (Validate(state, discardThree).Accepted)
            actions.Add(new LegalAction(discardThree, "Discard three cards and draw two"));
        return actions;
    }

    /// <inheritdoc />
    /// <remarks>
    /// <b>Asks the score system rather than counting again.</b> Two independent tallies of the same
    /// rule drift, and then the engine's verdict and the module's disagree. Rule 7.4.3.2 declares a
    /// winner once the format's target is reached; the target itself is the format's, which is why
    /// this reads <see cref="_scoreSystem"/> and not a literal 3. A player who conceded, or whom the server took out of
    /// the match (time ran out, the connection did not come back), has lost it whatever the points say.
    /// </remarks>
    public MatchOutcome? GetOutcome(MatchState state)
    {
        ArgumentNullException.ThrowIfNull(state);

        var remaining = state.Players.Where(player => !player.HasLost).ToList();
        if (remaining.Count == 0)
            return MatchOutcome.Draw;
        if (remaining.Count < state.Players.Count)
            return remaining[0].Id == state.Players[0].Id ? MatchOutcome.PlayerAWin : MatchOutcome.PlayerBWin;

        var winners = state.Players.Where(player => _scoreSystem.HasWon(state, player.Id)).ToList();

        if (winners.Count == 0)
            return null;

        // 7.4.3.2 describes a winner, not a tie. Two seats at the target is a state combat cannot
        // produce, so it is reported as a draw rather than resolved by seat order.
        if (winners.Count > 1)
            return MatchOutcome.Draw;

        return winners[0].Id == state.Players[0].Id ? MatchOutcome.PlayerAWin : MatchOutcome.PlayerBWin;
    }

    /// <inheritdoc />
    public string? ValidateDeckForConfiguration(string format, IReadOnlyList<string> deck)
    {
        ArgumentNullException.ThrowIfNull(deck);

        // The named format, not Standard. A previous version validated every deck against Standard
        // whatever the room asked for, so a shorter format's different limits were never applied.
        var resolved = string.IsNullOrWhiteSpace(format) ? VCardFormat.Standard : VCardFormat.ByName(format);
        if (resolved is null)
            return $"Unknown VCard format '{format}'.";

        var cards = new List<VCardCard>(deck.Count);
        foreach (var id in deck)
        {
            var card = _catalogue.Find(id);
            if (card is null)
                return $"The deck names '{id}', which the catalogue does not contain.";

            cards.Add(card);
        }

        return VCardDeckValidator.Validate(resolved, cards);
    }

    /// <summary>
    /// Rule 8.2.10.1: running out of cards is not a loss. Every VTuber this player controls loses one
    /// Power Level, the discard pile is shuffled back in, and play continues.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>The contract decides what <c>true</c> means, and it is not "handled".</b> The caller reads it as
    /// "the module shuffled its own deck; try again with a fresh card" and immediately takes the top card
    /// - measured in <c>MatchEngine</c>. So returning <c>true</c> without refilling the library is not a
    /// harmless no-op, it is a <c>RemoveTop()</c> on an empty zone.
    /// </para>
    /// <para>
    /// <b>Both-empty is the case the contract cannot express.</b> With an empty library and an empty
    /// discard there is nothing to shuffle, so <c>true</c> crashes and <c>false</c> lets the engine apply
    /// its own default, which is a deck-out loss this game does not have. It returns <c>false</c> anyway:
    /// a resolved match with a wrong verdict is recoverable, a thrown exception in the middle of a draw
    /// is not. The case needs every card in hand or on the board with no evolution ever played, which is
    /// why it is named here rather than engineered around.
    /// </para>
    /// </remarks>
    public bool HandleEmptyLibrary(MatchState state, IEffectRuntime runtime, PlayerId player)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(runtime);

        // "all VTubers they control have their Power Level reduced by 1" - the Active one and every
        // Backstage one, as a modifier on the card so a snapshot restores it with the card.
        foreach (var zone in VtuberZones(player))
        {
            foreach (var id in state.Zone(zone).Order)
            {
                state.Cards.Get(id).StatModifiers.Add(
                    new StatModifier(PowerLevelStat, -1, EmptyDeckSource));
            }
        }

        var library = ZoneId.Of(ZoneKind.Library, player);
        var discard = ZoneId.Of(ZoneKind.Graveyard, player);

        var recycled = 0;
        foreach (var id in state.Zone(discard).Order.ToList())
        {
            runtime.MoveCard(id, library);
            recycled++;
        }

        if (recycled == 0)
            return false;

        runtime.Shuffle(library);
        Reshuffled5(state, player); // [v1] "If your Opp. has to reshuffle their discard pile into their deck"
        return true;
    }

    /// <summary>The zones that hold VTubers this player controls: the Active Spot and every Backstage one.</summary>
    private static IEnumerable<ZoneId> VtuberZones(PlayerId player)
    {
        yield return ActiveSpot(player);

        for (var slot = 0; slot < BackstageSlots; slot++)
            yield return BackstageSlot(player, slot);
    }
}
