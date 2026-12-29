// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Globalization;
using TCGEngine.Core;
using TCGEngine.Games.VCard;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// What a VCard card, seat and question carry about card effects, read for display: the module's <c>vcard:</c>
/// vocabulary (<see cref="VCardRules.GetCardKeywordsForView"/>) turned into badges, chips and spot statuses.
/// </summary>
/// <remarks>
/// <para>
/// <b>Read, never decided.</b> Everything here comes from the view the server sent: the keywords and counters on
/// a card, the resources of a seat, the options of a question. Nothing says what a card may do; a badge that reads
/// "LOCK" is the label the rules report, and the Lock action itself is still only a received offer.
/// </para>
/// <para>
/// <b>The publisher's words stay, the explanations are the reader's.</b> Effect types (SNAP, LOCK, PASSIVE, ECHO),
/// Support subtypes (BOOST, ALLY, REINFORCEMENT) and the token and status names (Food, Bless, Burn, ...) are printed
/// on the cards and in their text, which stays in the original words; the tooltips and markers that explain them
/// come from the UI catalogue in the player's language.
/// </para>
/// <para>
/// <b>No raw key reaches the screen.</b> A <c>vcard:</c> keyword, counter or resource this class does not know is
/// left out of the surface instead of being printed as a key; the inspector still lists the module's state it knows.
/// Godot-free: linked into the managed tests.
/// </para>
/// </remarks>
public static class VCardEffectPresentation
{
    /// <summary>The prefix of every VCard tag, counter and resource key.</summary>
    public const string Prefix = "vcard:";

    /// <summary>The refusal codes the module sends (<see cref="VCardRefusal"/>) that have their own wording.</summary>
    public static IReadOnlyList<string> KnownRefusals { get; } =
    [
        VCardRefusal.NotARule, VCardRefusal.MaybeRule, VCardRefusal.NoEffectType, VCardRefusal.Reinforcement,
        VCardRefusal.UnsupportedKeyword, VCardRefusal.UnreadSentence, VCardRefusal.UnsupportedPassive, VCardRefusal.UnsupportedStatic,
    ];

    /// <summary>The effect types of 4.4 the module reports, in the publisher's spelling.</summary>
    public static IReadOnlyList<string> EffectTypes { get; } = ["Snap", "Lock", "Passive", "Echo"];

    /// <summary>The Support subtypes of 4.1.3 the module reports.</summary>
    public static IReadOnlyList<string> Subtypes { get; } = ["Boost", "Ally", "Reinforcement"];

    /// <summary>The tokens a VTuber can carry (<see cref="VCardTokens"/>), in the order chips are drawn.</summary>
    public static IReadOnlyList<string> CardTokens { get; } =
        [VCardTokens.PowerLevel, VCardTokens.Food, VCardTokens.Bless, VCardTokens.Bolster, VCardTokens.Decay, VCardTokens.Exalt, VCardTokens.Submerge,
            VCardTokens.Corrupt];

    /// <summary>The statuses that sit on a board spot (8.2.7).</summary>
    public static IReadOnlyList<string> SpotTokens { get; } = [VCardTokens.Burn, VCardTokens.Fracture];

    /// <summary>The effect state of one card as the rules report it.</summary>
    /// <param name="EffectType">Snap, Lock, Passive or Echo, as sent; null for none.</param>
    /// <param name="Subtype">Boost, Ally or Reinforcement for a Support; null otherwise.</param>
    /// <param name="Supported">The printed effect runs in this version.</param>
    /// <param name="RefusalCode">The reason it does not run, when it does not.</param>
    /// <param name="Locked">The card is Locked (4.4.2.3).</param>
    public sealed record CardEffectState(string? EffectType, string? Subtype, bool Supported, string? RefusalCode, bool Locked)
    {
        /// <summary>The card's printed effect does not run in this version.</summary>
        public bool Refused => RefusalCode is not null;
    }

    /// <summary>One token on a VTuber: its printed name, its count and how it reads.</summary>
    public enum ChipTone { Gain, Loss, Neutral }

    /// <summary>A small count on a VTuber: "PL +1", "Food 2".</summary>
    public sealed record Chip(string Token, string Text, int Amount, ChipTone Tone);

    /// <summary>A status on a board spot: the spot, the status token and its count.</summary>
    public sealed record SpotStatus(ZoneId Spot, string Token, int Amount);

    /// <summary>
    /// The question for the VTuber that goes face down into the Active Spot before the first turn (6.1.1.5a). Both players place theirs
    /// then, and each turns the own cards up at the start of the own first turn (6.1.1.6a), which the question itself does not say.
    /// </summary>
    public static bool PlacesTheFirstFaceDown(string prompt) =>
        prompt.StartsWith("Board Setup: choose the Power Level 8 VTuber", StringComparison.Ordinal);

    public static bool IsVCardKey(string? key) => key is not null && key.StartsWith(Prefix, StringComparison.Ordinal);

    /// <summary>True when the card carries any VCard tag or token.</summary>
    public static bool IsVCardCard(CardView? card) =>
        card is not null && (card.Keywords.Any(IsVCardKey) || card.Counters.Any(counter => IsVCardKey(counter.Type)));

    /// <summary>Reads the effect tags of a card; null when it carries none.</summary>
    public static CardEffectState? Read(CardView? card) => card is null ? null : Read(card.Keywords);

    public static CardEffectState? Read(IReadOnlyList<string> keywords)
    {
        string? type = null, subtype = null, refusal = null;
        bool supported = false, locked = false, any = false;
        foreach (var keyword in keywords)
        {
            if (!IsVCardKey(keyword)) continue;
            any = true;
            if (keyword.StartsWith(VCardRules.EffectTypeTagPrefix, StringComparison.Ordinal))
                type ??= Known(keyword[VCardRules.EffectTypeTagPrefix.Length..], EffectTypes);
            else if (keyword.StartsWith(VCardRules.SubtypeTagPrefix, StringComparison.Ordinal))
                subtype ??= Known(keyword[VCardRules.SubtypeTagPrefix.Length..], Subtypes);
            else if (keyword == VCardRules.SupportedTag) supported = true;
            else if (keyword.StartsWith(VCardRules.RefusedTagPrefix, StringComparison.Ordinal))
                refusal ??= keyword[VCardRules.RefusedTagPrefix.Length..];
            else if (keyword == VCardRules.LockedTag) locked = true;
        }
        return any ? new CardEffectState(type, subtype, supported && refusal is null, refusal, locked) : null;
    }

    private static string? Known(string value, IReadOnlyList<string> names) =>
        names.FirstOrDefault(name => string.Equals(name, value, StringComparison.OrdinalIgnoreCase));

    /// <summary>What a card is, in the reader's language: "VTuber · Water", "Support · Ally"; null for a card of another game.</summary>
    public static string? TypeLine(CardView card, Func<string, object[], string> text)
    {
        var kind = card.Types.FirstOrDefault(type => type is "Vt" or "Mascot" or "Support" or "World");
        if (kind is null) return null;
        var element = VCardElements.ElementOf(card)?.ToLowerInvariant();
        var detail = kind == "Support" ? Read(card)?.Subtype : element is null ? null : text("deck_vcard.element." + element, []);
        var name = text("deck_vcard.kind." + kind.ToLowerInvariant(), []);
        return string.IsNullOrEmpty(detail) ? name : name + " \u00b7 " + detail;
    }

    /// <summary>
    /// A question without the paragraph it comes from. "(7.4.1.2)" helps whoever checks the rules, and the log keeps it; the
    /// player who has to answer reads a sentence.
    /// </summary>
    public static string Question(string prompt) =>
        System.Text.RegularExpressions.Regex.Replace(prompt, @"\s*[\(\uff08]\d+(?:\.\d+)+[a-z]?[\)\uff09]", "");

    /// <summary>True when the rules ask for cards that leave the player's own hand for the discard pile; read from the received English question.</summary>
    public static bool AsksForDiscard(string prompt) => prompt.Contains(" to discard from your hand", StringComparison.Ordinal)
        || prompt.Contains(" to discard down to ", StringComparison.Ordinal);

    /// <summary>The name of the card whose effect asks for a discard without quoting itself ("Juniper: choose a card to discard from your hand."); null for every other question.</summary>
    public static string? DiscardAskedBy(string prompt) =>
        System.Text.RegularExpressions.Regex.Match(prompt, @"^(.+): choose (?:a card|\d+ cards) to discard from your hand\.$") is { Success: true } asked ? asked.Groups[1].Value : null;

    /// <summary>The badge as printed on the card's gold plate: "SNAP", "ALLY"; null for none.</summary>
    public static string? Badge(CardEffectState state) =>
        (state.Subtype ?? state.EffectType)?.ToUpperInvariant();

    /// <summary>The badge's explanation in the reader's language.</summary>
    public static string BadgeHelp(CardEffectState state, Func<string, object[], string> text) =>
        (state.Subtype ?? state.EffectType) is { } name ? text("match.vcard.effect_help." + name.ToLowerInvariant(), []) : "";

    /// <summary>The short marker of a refused effect: "Effect not supported yet".</summary>
    public static string RefusedMarker(Func<string, object[], string> text) => text("match.vcard.unsupported", []);

    /// <summary>Why the effect does not run, in the reader's language; an unknown code gets a general sentence.</summary>
    public static string RefusalReason(string code, Func<string, object[], string> text) =>
        text(KnownRefusals.Contains(code, StringComparer.Ordinal) ? "match.vcard.refused." + code.Replace('-', '_') : "match.vcard.refused.other", []);

    /// <summary>
    /// The short labels a card surface shows for its VCard tags, in order: the badge, the refused marker, the locked
    /// state. "Supported" is the normal case and has no label; unknown tags are left out.
    /// </summary>
    public static IReadOnlyList<string> SurfaceLabels(CardEffectState state, Func<string, object[], string> text)
    {
        var labels = new List<string>();
        if (Badge(state) is { } badge) labels.Add(badge);
        if (state.Refused) labels.Add(RefusedMarker(text));
        if (state.Locked) labels.Add(text("match.vcard.locked", []));
        return labels;
    }

    /// <summary>The lines the large card display shows about the effect: type and its meaning, support, lock.</summary>
    public static IReadOnlyList<string> Describe(CardEffectState state, Func<string, object[], string> text)
    {
        var lines = new List<string>();
        // The explanation begins with the printed badge itself ("LOCK: ..."), so it stands alone.
        if (Badge(state) is not null) lines.Add(BadgeHelp(state, text));
        if (state.Refused) lines.Add(text("match.vcard.refused_line", [RefusalReason(state.RefusalCode!, text)]));
        if (state.Locked) lines.Add(text("match.vcard.locked_help", []));
        return lines;
    }

    /// <summary>The printed name of a token or status (the card text's word), or null for a key this client does not know.</summary>
    public static string? TokenName(string key) => key switch
    {
        VCardTokens.PowerLevel => "PL",
        VCardTokens.Food => "Food",
        VCardTokens.Bless => "Bless",
        VCardTokens.Bolster => "Bolster",
        VCardTokens.Decay => "Decay",
        VCardTokens.Exalt => "Exalt",
        VCardTokens.Submerge => "Submerge",
        VCardTokens.Corrupt => "Corrupt",
        VCardTokens.Burn => "Burn",
        VCardTokens.Fracture => "Fracture",
        VCardTokens.Mana => "Mana",
        VCardTokens.Coins => "Coins",
        _ => null,
    };

    /// <summary>A token's explanation in the reader's language.</summary>
    public static string TokenHelp(string key, Func<string, object[], string> text) =>
        TokenName(key) is { } name ? text("match.vcard.token_help." + name.ToLowerInvariant(), []) : "";

    /// <summary>The chips of a VTuber's tokens: known tokens only, in a fixed order, zero counts left out.</summary>
    public static IReadOnlyList<Chip> Chips(IReadOnlyList<(string Type, int Amount)> counters)
    {
        var chips = new List<Chip>();
        foreach (var token in CardTokens)
        {
            var amount = counters.Where(counter => counter.Type == token).Sum(counter => counter.Amount);
            if (amount == 0) continue;
            var name = TokenName(token)!;
            var text = token == VCardTokens.PowerLevel
                ? name + " " + (amount > 0 ? "+" : "−") + Math.Abs(amount).ToString(CultureInfo.InvariantCulture)
                : amount == 1 ? name : name + " " + amount.ToString(CultureInfo.InvariantCulture);
            // Decay, Exalt and Submerge are Debuffs (8.2.7); a negative PL counter lowers the level.
            var tone = token == VCardTokens.PowerLevel ? (amount > 0 ? ChipTone.Gain : ChipTone.Loss)
                : token is VCardTokens.Decay or VCardTokens.Exalt or VCardTokens.Submerge ? ChipTone.Loss : ChipTone.Gain;
            chips.Add(new Chip(token, text, amount, tone));
        }
        return chips;
    }

    /// <summary>The counters a generic surface may still print: every counter that is not a VCard key.</summary>
    public static IReadOnlyList<(string Type, int Amount)> OtherCounters(IReadOnlyList<(string Type, int Amount)> counters) =>
        counters.Where(counter => !IsVCardKey(counter.Type)).ToArray();

    /// <summary>A one-line summary of all counters, VCard tokens by their printed names: "PL +1 · Food 2".</summary>
    public static string CounterSummary(IReadOnlyList<(string Type, int Amount)> counters) =>
        string.Join(" · ", Chips(counters).Select(chip => chip.Text)
            .Concat(OtherCounters(counters).Select(counter => $"{counter.Type} ×{counter.Amount.ToString(CultureInfo.InvariantCulture)}")));

    /// <summary>The inspector's line for one counter: "PL: +1 — explanation"; null for an unknown VCard key.</summary>
    public static string? CounterLine((string Type, int Amount) counter, Func<string, object[], string> text)
    {
        if (!IsVCardKey(counter.Type)) return $"{counter.Type}: {counter.Amount}";
        if (TokenName(counter.Type) is not { } name) return null;
        var amount = counter.Type == VCardTokens.PowerLevel && counter.Amount > 0 ? "+" + counter.Amount : counter.Amount.ToString(CultureInfo.InvariantCulture);
        return $"{name}: {amount} — {TokenHelp(counter.Type, text)}";
    }

    // ------------------------------------------------------------------ seat resources

    /// <summary>
    /// The spot statuses of one seat from its public resources: <c>vcard:burn:active</c>, <c>vcard:burn:backstage:2</c>,
    /// and the same for Fracture. Zero counts and keys of another shape are left out.
    /// </summary>
    public static IReadOnlyList<SpotStatus> SpotStatuses(PlayerId owner, IReadOnlyDictionary<string, int> resources)
    {
        var result = new List<SpotStatus>();
        foreach (var (key, amount) in resources)
            if (amount > 0 && SpotOfStatusKey(owner, key) is { } status)
                result.Add(status with { Amount = amount });
        return result.OrderBy(status => status.Spot.Kind == ZoneKind.ActiveSpot ? -1 : status.Spot.Slot)
            .ThenBy(status => status.Token, StringComparer.Ordinal).ToArray();
    }

    /// <summary>True for a resource key that names a spot status (shown on the spot, not in the seat panel).</summary>
    public static bool IsSpotStatusKey(string key) => SpotOfStatusKey(new PlayerId(0), key) is not null;

    private static SpotStatus? SpotOfStatusKey(PlayerId owner, string key)
    {
        foreach (var token in SpotTokens)
        {
            if (!key.StartsWith(token + ":", StringComparison.Ordinal)) continue;
            var rest = key[(token.Length + 1)..];
            if (rest == "active") return new SpotStatus(VCardRules.ActiveSpot(owner), token, 0);
            const string backstage = "backstage:";
            if (rest.StartsWith(backstage, StringComparison.Ordinal)
                && int.TryParse(rest[backstage.Length..], NumberStyles.None, CultureInfo.InvariantCulture, out var slot)
                && slot is >= 0 and < VCardRules.BackstageSlots)
                return new SpotStatus(VCardRules.BackstageSlot(owner, slot), token, 0);
        }
        return null;
    }

    /// <summary>The seat panel's row for a Mana or Coins resource ("Mana: 2"), or null for every other key.</summary>
    public static (string Text, string Tooltip)? SeatRow(string key, int amount, Func<string, object[], string> text) => key switch
    {
        VCardTokens.Mana when amount > 0 => (text("match.hud.vcard_mana", [amount]), text("match.vcard.token_help.mana", [])),
        VCardTokens.Coins when amount > 0 => (text("match.hud.vcard_coins", [amount]), text("match.vcard.token_help.coins", [])),
        _ => null,
    };

    /// <summary>The name of a board spot in the reader's language: "Active Spot", "Backstage Spot 2".</summary>
    public static MatchHistoryText SpotName(ZoneId spot) => spot.Kind == ZoneKind.ActiveSpot
        ? MatchHistoryText.Of("match.vcard.spot.active") : MatchHistoryText.Of("match.vcard.spot.backstage", spot.Slot + 1);

    /// <summary>
    /// The history caption of a change in a VCard resource ("Mana: 0 → 2", "Burn on Backstage Spot 2: 0 → 1"), or
    /// null for a key that has no words - module bookkeeping, which the history then leaves out like the HUD does.
    /// </summary>
    public static MatchHistoryText? ResourceCaption(string key, int previous, int amount)
    {
        var change = MatchHistoryText.Of("match.history.entry.change", previous, amount);
        if (key == VCardTokens.Mana) return MatchHistoryText.Of("match.hud.vcard_mana", change);
        if (key == VCardTokens.Coins) return MatchHistoryText.Of("match.hud.vcard_coins", change);
        return SpotOfStatusKey(new PlayerId(0), key) is { } status
            ? MatchHistoryText.Of("match.vcard.history_status", TokenName(status.Token)!, SpotName(status.Spot), change) : null;
    }

    // ------------------------------------------------------------------ questions

    /// <summary>The option prefix of a board-spot answer (<c>spot:active</c>, <c>spot:backstage:&lt;n&gt;</c>).</summary>
    public const string SpotOptionPrefix = "spot:";

    /// <summary>
    /// The board spot a question's option names, or null when it names none or the table cannot say whose it is.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Whose spot.</b> The option id names the spot but not its owner. The only spot question the rules ask is a
    /// status (Burn, Fracture) for an Opponent's spot - rule 8.2.7.1 puts statuses on the opponent's side only, and
    /// the option's label says "Opponent's" - so the spot is the asked player's opponent's. That is read only on a
    /// table of exactly two seats for a question in the viewer's own view; anywhere else the answer stays a row and is
    /// not placed on the stage. A spot question for the viewer's own side would need the owner in the id (reported
    /// to the rules owner).
    /// </para>
    /// </remarks>
    public static ZoneId? SpotOf(PlayerView view, DecisionView decision, string optionId)
    {
        // A view carries the viewer's own questions only (Core sends a question to the asked player alone).
        if (!optionId.StartsWith(SpotOptionPrefix, StringComparison.Ordinal) || !view.PendingDecisions.Any(open => ReferenceEquals(open, decision))
            || view.Players.Count != 2 || view.Players.Count(player => player.Id == view.Viewer) != 1) return null;
        var opponent = view.Players.First(player => player.Id != view.Viewer).Id;
        var rest = optionId[SpotOptionPrefix.Length..];
        if (rest == "active") return VCardRules.ActiveSpot(opponent);
        const string backstage = "backstage:";
        return rest.StartsWith(backstage, StringComparison.Ordinal)
               && int.TryParse(rest[backstage.Length..], NumberStyles.None, CultureInfo.InvariantCulture, out var slot)
               && slot is >= 0 and < VCardRules.BackstageSlots
            ? VCardRules.BackstageSlot(opponent, slot) : null;
    }

    /// <summary>Every enabled spot option of a question with the spot it names on this table.</summary>
    public static IReadOnlyDictionary<ZoneId, string> SpotOptions(PlayerView view, DecisionView? decision)
    {
        var result = new Dictionary<ZoneId, string>();
        if (decision is null) return result;
        foreach (var option in decision.Options)
            if (option.Enabled && option.Card is null && SpotOf(view, decision, option.Id) is { } spot && !result.ContainsKey(spot))
                result.Add(spot, option.Id);
        return result;
    }

    /// <summary>
    /// The option a click on a card answers when the card itself is no option but stands on a spot that is one:
    /// a VTuber on the spot a status question names. Null otherwise.
    /// </summary>
    public static string? SpotOptionForCard(PlayerView view, DecisionView? decision, CardInstanceId card)
    {
        if (decision is null || decision.Options.Any(option => option.Card == card)) return null;
        var zone = view.Zones.Where(entry => entry.Cards.Any(reference => reference.Id == card)).Select(entry => entry.Zone).Take(2).ToArray();
        return zone.Length == 1 && SpotOptions(view, decision).TryGetValue(zone[0], out var id) ? id : null;
    }
}
