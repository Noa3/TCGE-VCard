// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>Authorized display values and translated labels, never scoring or phase rules.</summary>
public static partial class PlayerHudPresentation
{
    public static int? Score(PlayerView view, PlayerViewEntry player) =>
        player.ScoreIsPublic || player.Id == view.Viewer ? player.Score : null;

    public static long Delta(int? before, int? after) => before.HasValue && after.HasValue ? (long)after.Value - before.Value : 0;

    /// <summary>
    /// What a game adds to a seat's button from public counters (for example damage a seat took from one source,
    /// which the rules count against a limit): a badge line and a tooltip. Empty when the game adds nothing.
    /// </summary>
    public static (string Score, string Tooltip, string Badge) SeatNotes(PlayerView view, PlayerViewEntry player,
        string score, string? gameId, Func<string, object[], string> text)
    {
        var notes = (score, string.Empty, string.Empty);
        GameSeatNotes(view, player, score, gameId, text, ref notes);
        return notes;
    }

    static partial void GameSeatNotes(PlayerView view, PlayerViewEntry player, string score, string? gameId,
        Func<string, object[], string> text, ref (string Score, string Tooltip, string Badge) notes);

    /// <summary>A game's catalogue keys for the public counters and ranks its players hold.</summary>
    static partial void GameCounterKeys(ref IReadOnlyDictionary<string, string>? keys);

    private static readonly string[] PoolKeys = { "mana:White", "mana:Blue", "mana:Black", "mana:Red", "mana:Green", "mana:Colorless" };
    private static bool IsPoolKey(string key) => PoolKeys.Contains(key, StringComparer.Ordinal);

    /// <summary>Authorized canonical counters, or null when unavailable or contradictory.</summary>
    public static IReadOnlyList<(string Key, int Amount)>? ManaPools(PlayerViewEntry player, bool authorized)
    {
        if (!authorized || player.PrivatePools is null) return null;
        var counters = new List<(string Key, int Amount)>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var pool in player.PrivatePools)
        {
            if (string.IsNullOrEmpty(pool.Key)) return null;
            if (!IsPoolKey(pool.Key))
            {
                if (PoolKeys.Contains(pool.Key, StringComparer.OrdinalIgnoreCase)) return null;
                continue;
            }
            if (pool.Amount < 0 || !seen.Add(pool.Key)) return null;
            counters.Add(pool);
        }
        return counters.ToArray();
    }

    /// <summary>The counters and ranks the players of the table's game hold, with the catalogue key of their caption.</summary>
    /// <remarks>
    /// Read on first use: the game's table is a static of another file of this class, and in which order the files'
    /// statics start depends on the order they are compiled in. Read at start it could still be null.
    /// </remarks>
    public static IReadOnlyDictionary<string, string> PublicCounterKeys => _publicCounterKeys ??= CounterKeys();

    private static IReadOnlyDictionary<string, string>? _publicCounterKeys;

    private static IReadOnlyDictionary<string, string> CounterKeys()
    {
        IReadOnlyDictionary<string, string>? keys = null;
        GameCounterKeys(ref keys);
        return keys ?? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    }

    /// <param name="text">Words a known counter in the reader's language; without it the raw name is shown.</param>
    public static (bool Visible, string Text, string Tooltip) Resources(PlayerView view, PlayerViewEntry player, MatchPresentationProfile profile,
        Func<string, object[], string>? text = null)
    {
        var priority = profile.PriorityTable;
        // Every key under the table's own game id is a ledger of the rules (turn stamps, land plays, skipped turns,
        // emblems, designations that have their own badge). A list of the ones to hide leaked each new card's key to
        // the players, so this is the other way round: such a key is shown when PublicCounterKeys has words for it.
        // Authority and wire data stay as they are.
        var ledger = profile.Id + ".";
        var shared = player.Resources.Where(resource => !priority || (!resource.Key.Equals("mana", StringComparison.OrdinalIgnoreCase)
            && !resource.Key.StartsWith("mana:", StringComparison.OrdinalIgnoreCase)
            && (!resource.Key.StartsWith(ledger, StringComparison.OrdinalIgnoreCase) || PublicCounterKeys.ContainsKey(resource.Key)))).ToArray();
        string Caption(KeyValuePair<string, int> resource, string separator) => priority && text is not null && PublicCounterKeys.TryGetValue(resource.Key, out var key)
            ? text(key, [resource.Value]) : ResourceName(resource.Key, profile) + separator + resource.Value;
        var publicText = string.Join("   ", shared.Select(resource => Caption(resource, " ")));
        var publicTooltip = string.Join("\n", shared.Select(resource => priority && text is not null ? Caption(resource, ": ") : resource.Key + ": " + resource.Value));
        if (!priority)
            return (player.Id == view.Viewer || shared.Length > 0,
                profile.ResourceLabel + "  " + (publicText.Length == 0 ? "—" : publicText), publicTooltip);
        // A reused HUD must clear private summary text and tooltips when it becomes foreign.
        if (player.Id != view.Viewer) return (shared.Length > 0, publicText, publicTooltip);

        var mana = ManaPools(player, true);
        var total = mana?.Sum(pool => (long)pool.Amount);
        var ownText = profile.ResourceLabel + "  " + (total?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "—");
        var ownTooltip = mana is null ? string.Empty
            : string.Join("\n", mana.Select(pool => ResourceName(pool.Key, profile) + ": " + pool.Amount));
        return (true, ownText + (publicText.Length == 0 ? "" : "   " + publicText),
            string.Join("\n", new[] { ownTooltip, publicTooltip }.Where(text => text.Length > 0)));
    }

    /// <summary>
    /// Already-public VCard counters in words: the Supports the player whose turn it is has played this turn.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>A count, not a verdict.</b> The module keeps the number as the resource <c>vcard:supports-played</c>.
    /// A first version said "played" after one Support although rule 6.2.2.2b allows two, so the row now
    /// shows the number and nothing it would have to conclude; whether another Support may be played is in
    /// the offers the rules send.
    /// </para>
    /// <para>
    /// <b>Only for the seat whose turn it is.</b> The counter is reset at the start of its owner's turn
    /// (<c>VCardRules</c>), so the other seat's value is last turn's - shown, it reads as a claim about now.
    /// </para>
    /// <para>
    /// <b>Turns until combat, as a countdown and not as bookkeeping.</b> Rule 7.1.0.1 starts combat once every
    /// player has taken the format's turns, and the module counts them per seat as <c>vcard:turns-taken</c>.
    /// The raw count was hidden at first because "turns taken 3" says nothing to a player - and with it the only
    /// signal of when combat comes was gone (a review raised it, and the lesson needs it: its combat step tells
    /// the learner to keep ending turns). The row now reads "turns until combat: N" for every seat, N being the
    /// format's turns per round minus that seat's count, the current turn included. The turns per round come
    /// from the format record compiled into the client, as the points goal does; without a known format the
    /// row is left out rather than guessed.
    /// </para>
    /// </remarks>
    public static (bool Visible, string Text, string Tooltip) VCardResources(
        IReadOnlyDictionary<string, int> resources, bool activeSeat, Func<string, object[], string> text) =>
        VCardResources(resources, activeSeat, null, text);

    public static (bool Visible, string Text, string Tooltip) VCardResources(
        IReadOnlyDictionary<string, int> resources, bool activeSeat, int? turnsPerRound, Func<string, object[], string> text)
    {
        var rows = new List<(string Text, string Tooltip)>();
        foreach (var resource in resources)
        {
            switch (resource.Key)
            {
                case "vcard:supports-played":
                    if (activeSeat)
                        rows.Add((text("match.hud.vcard_supports", [Math.Max(0, resource.Value)]), text("match.hud.vcard_supports_help", [])));
                    break;
                case "vcard:turns-taken":
                    break; // Shown as the countdown below, or not at all.
                default:
                    // Mana and Coins in words (rules 8.3.14, Coin Pile). Spot statuses are drawn on their spots, and
                    // any other vcard: key is the module's bookkeeping: neither is printed here as a raw key.
                    if (VCardEffectPresentation.SeatRow(resource.Key, resource.Value, text) is { } row) rows.Add(row);
                    else if (!VCardEffectPresentation.IsVCardKey(resource.Key))
                        rows.Add((resource.Key + " " + resource.Value, resource.Key + ": " + resource.Value));
                    break;
            }
        }

        // The module writes the counter at a seat's first Turn End, so before that it is simply absent: no turn
        // taken yet. Measured in the lesson's first render, where the countdown was missing all first round.
        if (turnsPerRound is { } round && round > 0)
        {
            var taken = resources.TryGetValue("vcard:turns-taken", out var counted) ? counted : 0;
            rows.Add((text("match.hud.vcard_combat_turns", [Math.Max(0, round - taken)]), text("match.hud.vcard_combat_turns_help", [round])));
        }

        // One row per line: side by side, "Supports played: 0   Turns until combat: 6" did not fit the seat panel
        // and was cut off after the first words (seen in the lesson's first render).
        return (rows.Count > 0, string.Join("\n", rows.Select(row => row.Text)),
            string.Join("\n", rows.Select(row => row.Tooltip)));
    }

    /// <summary>A game's own name for a phase the shared labels do not know; null where no game names it.</summary>
    private static string? OwnPhaseName(string raw, MatchPresentationProfile profile, Func<string, object[], string> text) =>
        VCardPhase(raw, profile, text);

    private static bool RequiresCombatAction(PlayerView view, MatchPresentationProfile profile) =>
        profile.PriorityTable && view.Phase == "Combat"
        && view.PhaseStep is "ChooseDefendingPlayer" or "DeclareAttackers" or "DeclareBlockers" or "AssignDamage";

    private static bool HasOwnDecision(PlayerView view) => view.Outcome is null && view.PendingDecisions.Count > 0
        && view.Players.Any(player => player.Id == view.Viewer && !player.HasLost);

    public static PlayerId PublicInputPlayer(PlayerView view) =>
        view is { Phase: "Combat", PhaseStep: "ChooseDefendingPlayer" or "AssignDamage", Outcome: null,
            Stack.Count: 0, RequiredActionPlayer: { IsValid: true } chooser }
        && view.Players.Any(player => player.Id == chooser && !player.HasLost) ? chooser : view.PriorityPlayer;

    /// <summary>Emphasizes only the received local question or the ordinary public actor; never infers foreign choices.</summary>
    public static bool SeatHasInput(PlayerView view, PlayerViewEntry player) => !player.HasLost
        && (HasOwnDecision(view) ? player.Id == view.Viewer : player.Id == PublicInputPlayer(view));

    public static string? SeatRoleKey(PlayerView view, PlayerViewEntry player, MatchPresentationProfile profile)
    {
        var key = SharedSeatRoleKey(view, player, profile);
        return key;
    }

    private static string? SharedSeatRoleKey(PlayerView view, PlayerViewEntry player, MatchPresentationProfile profile)
    {
        if (player.HasLost) return "match.hud.lost";
        var active = view.ActivePlayer == player.Id;
        if (HasOwnDecision(view))
            return player.Id == view.Viewer
                ? active ? "match.seat.role.active_decision" : "match.seat.role.decision"
                : active ? "match.seat.role.active" : null;
        var actor = (profile.PriorityTable ? PublicInputPlayer(view) : view.PriorityPlayer) == player.Id;
        if (!actor) return active ? "match.seat.role.active" : null;
        return RequiresCombatAction(view, profile)
            ? active ? "match.seat.role.active_action" : "match.seat.role.action"
            : active ? "match.seat.role.active_priority" : "match.seat.role.priority";
    }

    public static string SeatCaptionKey(PlayerView view, PlayerViewEntry player, MatchPresentationProfile profile) =>
        SeatRoleKey(view, player, profile) switch
        {
            "match.hud.lost" => "match.seat.lost",
            "match.seat.role.active" => "match.seat.active",
            "match.seat.role.action" => "match.seat.action",
            "match.seat.role.active_action" => "match.seat.active_action",
            "match.seat.role.priority" => "match.seat.priority",
            "match.seat.role.active_priority" => "match.seat.active_priority",
            "match.seat.role.decision" => "match.seat.decision",
            "match.seat.role.active_decision" => "match.seat.active_decision",
            "match.seat.role.move" => "match.seat.move",
            "match.seat.role.respond" => "match.seat.respond",
            "match.seat.role.active_respond" => "match.seat.active_respond",
            _ => "match.seat.idle",
        };

    // A reading guide to the normal order, never a transition prediction or an action offer.
    private static (int Stage, string? Current, string? Next) PriorityGuide(PlayerView view) => view.Phase switch
    {
        "Untap" => (0, "untap", "upkeep"), "Upkeep" => (0, "upkeep", "draw"), "Draw" => (0, "draw", "main_before"),
        "PrecombatMain" => (1, "main_before", "combat"),
        "Combat" => view.PhaseStep switch
        {
            "ChooseDefendingPlayer" => (2, "choose_defender", "beginning_of_combat"),
            "BeginningOfCombatPriority" => (2, "beginning_of_combat", "declare_attackers"),
            "DeclareAttackers" => (2, "declare_attackers", "after_attackers"),
            "BeforeBlockersPriority" => (2, "after_attackers", "declare_blockers"),
            "DeclareBlockers" => (2, "declare_blockers", "after_blockers"),
            "BeforeDamagePriority" => (2, "after_blockers", "assign_damage"),
            // CR 510.3: priority in each combat damage step after its damage; CR 511.1: the end of combat step, then main phase 2.
            "AssignDamage" => (2, "assign_damage", "after_damage"),
            "AfterDamagePriority" => (2, "after_damage", "end_of_combat"),
            "EndOfCombatPriority" => (2, "end_of_combat", "main_after"),
            _ => (2, "combat", null),
        },
        "PostcombatMain" => (3, "main_after", "end"), "End" => (4, "end", "cleanup"),
        "Cleanup" => (4, "cleanup", "next_turn"), _ => (-1, null, null),
    };

    public static (string Turn, string Phase, string Active, string Priority, int Stage, string Next) TurnStatus(
        PlayerView view, MatchPresentationProfile profile, Func<string, object[], string> text)
    {
        var priority = profile.PriorityTable;
        // The first Untap token is published even during mulligans. Other seats cannot see
        // a private opening question; without a live pass offer this frame is ambiguous.
        var starting = priority && view.TurnNumber == 1 && view.Phase == "Untap"
            && (view.PendingDecisions.Count > 0 || !view.LegalActions.Any(o => o.Action is PassPriorityAction pass && pass.Player == view.Viewer));
        var finished = priority && view.Outcome is not null;
        var (stage, current, next) = priority && !starting && !finished ? PriorityGuide(view) : (-1, null, null);
        var inputPlayer = priority ? PublicInputPlayer(view) : view.PriorityPlayer;
        var ownInput = inputPlayer == view.Viewer;
        var required = RequiresCombatAction(view, profile);
        var role = view.Outcome is not null ? "finished"
            : view.Players.Any(player => player.Id == view.Viewer && player.HasLost) ? "lost"
            : view.PendingDecisions.Count > 0 ? "decision_you"
            : starting ? "waiting"
            : profile.PriorityTable && view.Phase == "Cleanup" && view.PriorityPlayer == PlayerId.None ? "cleanup_wait"
            : priority && (!inputPlayer.IsValid || !view.Players.Any(p => p.Id == inputPlayer)) ? "waiting"
            : required ? ownInput ? "required_you" : "required_other"
            : ownInput ? "priority_you" : "priority_other";
        // VCard has turns and no priority: its rail names who is on stage, in the show's words.
        if (profile == MatchPresentationProfile.VCard) role = VCardSeatBadgePresentation.TurnRole(role);
        // A game without priority in its words names the seat that is to move or that can respond.
        var actor = view.Players.FirstOrDefault(player => player.Id == inputPlayer)?.DisplayName ?? "—";
        var active = view.Players.FirstOrDefault(player => player.Id == view.ActivePlayer)?.DisplayName ?? "—";
        var turnKey = !priority || starting || finished || !view.ActivePlayer.IsValid || !view.Players.Any(p => p.Id == view.ActivePlayer)
            ? "number" : view.ActivePlayer == view.Viewer ? "own" : "other";
        return (text("match.turn." + turnKey, [view.TurnNumber]),
            finished ? "" : starting ? text("match.turn.start", []) : current is null ? OwnPhaseName(view.Phase, profile, text) ?? (!priority && PhaseLabels.IsOwnStepName(view.Phase) ? view.Phase : PhaseLabels.Text(view.Phase, text)) : text("match.turn.phase." + current, []),
            text("match.turn.active", [active]), text("match.turn." + role, role.EndsWith("_other", StringComparison.Ordinal) ? [actor] : []),
            stage, next is null ? "" : text("match.turn.normally_next", [text(next == "next_turn" ? "match.turn.next_turn" : "match.turn.phase." + next, [])]));
    }

    /// <summary>
    /// The four VCard phases of rule 6.2.0.1 in the reader's language; null for anything else, which is then
    /// shown as received. A name only - which phase follows is the rules module's business.
    /// </summary>
    public static string? VCardPhase(string raw, MatchPresentationProfile profile, Func<string, object[], string> text) =>
        profile != MatchPresentationProfile.VCard ? null : raw switch
        {
            // Rule 6.1.1.5: VCard's setup is the Board Setup, named as such (the shared "Setup" key reads "Vorbereitung").
            "Setup" => text("match.turn.phase.vcard_setup", []),
            "Reveal" => text("match.turn.phase.vcard_reveal", []),
            "Start of Turn" => text("match.turn.phase.vcard_start", []),
            "Draw" => text("match.turn.phase.vcard_draw", []),
            "Main" => text("match.turn.phase.vcard_main", []),
            "Turn End" => text("match.turn.phase.vcard_end", []),
            _ => null,
        };

    public static string Phase(string raw, MatchPresentationProfile profile) => profile.PriorityTable ? raw switch {
        "Untap" => "Enttappen", "Upkeep" => "Versorgung", "Draw" => "Ziehen", "PrecombatMain" => "Hauptphase I",
        "Combat" => "Kampf", "PostcombatMain" => "Hauptphase II", "End" => "Endsegment", _ => raw
    } : raw;

    public static string ResourceName(string raw, MatchPresentationProfile profile) => profile.PriorityTable ? raw switch {
        "mana" => "Gesamt", "mana:White" => "W", "mana:Blue" => "U", "mana:Black" => "B", "mana:Red" => "R",
        "mana:Green" => "G", "mana:Colorless" => "C", _ => raw
    } : raw;
}
