// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Text.RegularExpressions;

namespace TCGEngine.Games.VCard;

/// <summary>What <see cref="VCardDeckCompleter.Complete"/> did.</summary>
public enum VCardCompletionOutcome
{
    /// <summary>Cards were added; the deck is now a legal deck of the format.</summary>
    Completed,

    /// <summary>The deck already holds a full legal deck; nothing was added.</summary>
    AlreadyComplete,

    /// <summary>The deck was left as it is; <see cref="VCardCompletion.Refusal"/> says why.</summary>
    Refused,
}

/// <summary>Why a deck was left unchanged.</summary>
public enum VCardCompletionRefusal
{
    /// <summary>Nothing was refused.</summary>
    None,

    /// <summary>The deck names a card the catalogue does not contain.</summary>
    UnknownCard,

    /// <summary>A card of the deck has no playable printing.</summary>
    NotPlayable,

    /// <summary>A card is in the deck more often than its kind allows.</summary>
    TooManyCopies,

    /// <summary>The cards use more Elements than the format allows.</summary>
    TooManyElements,

    /// <summary>The deck holds more cards than the format's deck size.</summary>
    TooManyCards,

    /// <summary>The deck is full but not legal, so the only fix would be to remove or replace a card.</summary>
    FullButIllegal,
}

/// <summary>How a <see cref="VCardDeckCompleter"/> weighs a card; the defaults are what the workshop uses.</summary>
/// <param name="Noise">How far chance moves a pick: 0 takes the best card every time.</param>
/// <param name="Heuristic">Scale of the weight a card's printed words earn.</param>
/// <param name="Learned">Scale of the weight bot matches gave the card (<see cref="VCardDeckWeights"/>).</param>
/// <param name="RandomCopies">Copies of a Support are drawn at random instead of following its weight (used to sample decks).</param>
public sealed record VCardDeckCompletionTuning(double Noise = 6.0, double Heuristic = 1.0, double Learned = 5.0, bool RandomCopies = false);

/// <summary>The result of completing a deck.</summary>
/// <param name="Outcome">What happened.</param>
/// <param name="Deck">The whole deck after the call: the player's cards and the added ones (the input when nothing was added).</param>
/// <param name="Added">The cards that were added, with their copies; empty unless <see cref="Outcome"/> is Completed.</param>
/// <param name="Refusal">The reason a deck was left unchanged.</param>
/// <param name="CardName">The card a refusal is about (unknown id or printed name), when there is one.</param>
/// <param name="Number">The number a refusal talks about (copies or cards held), when there is one.</param>
/// <param name="Limit">The limit that number broke.</param>
/// <param name="FromNothing">True when the deck had no card, so the deck is a new one rather than a completion.</param>
/// <param name="Elements">The Elements the finished deck spends (Neutral excluded).</param>
public sealed record VCardCompletion(
    VCardCompletionOutcome Outcome,
    IReadOnlyList<(string Id, int Count)> Deck,
    IReadOnlyList<(string Id, int Count)> Added,
    VCardCompletionRefusal Refusal = VCardCompletionRefusal.None,
    string CardName = "",
    int Number = 0,
    int Limit = 0,
    bool FromNothing = false,
    IReadOnlyList<string>? Elements = null)
{
    /// <summary>Copies added in all.</summary>
    public int AddedCopies => Added.Sum(entry => entry.Count);
}

/// <summary>
/// Fills an unfinished VCard deck to a legal one around the cards the player already put in, and builds a
/// legal, randomly varied deck from nothing.
/// </summary>
/// <remarks>
/// <para>
/// <b>The player's cards are fixed.</b> Cards are only ever added. A deck that already breaks a rule that adding cannot
/// repair (too many cards, too many copies, more Elements than allowed, a full deck without a Power Level 8 VTuber) is
/// left as it is and the refusal says which rule it is.
/// </para>
/// <para>
/// <b>What is added is built from the catalogue's own facts</b>: the Element of the cards (the deck stays inside the
/// Elements it already uses, and a new deck takes one), the evolution links (a Power Level 9 or 10 form comes with the
/// forms below it, a Power Level 8 card is taken up to its evolutions), the personality that pairs a Mascot with its
/// VTuber, and the printed text of a Support, World or Mascot, which is used only when its words fit the deck (an
/// Element Shield of an Element the deck does not use, or a card that talks about one particular other card, is not
/// taken). The shape of the deck follows the starter decks, whose balance was measured with the bot
/// (<c>tools/VCardBotStrength</c>): three evolution lines, two more Power Level 8 VTubers, a World, two Mascots and
/// Supports. No match is played here.
/// </para>
/// <para>
/// <b>Deterministic.</b> The same catalogue, format, cards and seed give the same deck; another seed gives another
/// deck. A deck built from nothing shares at most about a third of its cards with any starter deck.
/// </para>
/// </remarks>
public sealed class VCardDeckCompleter
{
    /// <summary>The most cards a new deck may share with one starter deck, as a share of the deck size.</summary>
    public const double MaxStarterShare = 0.32;

    /// <summary>How many candidate decks a new deck is picked from.</summary>
    private const int Candidates = 10;

    private readonly VCardDeckCompletionTuning _tuning;
    private readonly IReadOnlyDictionary<string, double> _weights;
    private readonly VCardCatalog _catalogue;
    private readonly VCardFormat _format;
    private readonly List<Line> _lines = [];
    private readonly Dictionary<string, Line> _lineOf = new(StringComparer.Ordinal);
    private readonly List<VCardCard> _supports = [];
    private readonly List<VCardCard> _worlds = [];
    private readonly List<VCardCard> _mascots = [];
    private readonly Dictionary<string, string[]> _mentions = new(StringComparer.Ordinal);
    private readonly List<Dictionary<string, int>> _starters;
    private readonly HashSet<string> _namesOwner = new(StringComparer.Ordinal);
    private readonly Dictionary<string, double> _textScore = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string[]> _elementsNamed = new(StringComparer.Ordinal);

    /// <summary>True when the text holds the name as a whole word.</summary>
    private static bool Names(string text, string name)
    {
        for (var at = text.IndexOf(name, StringComparison.Ordinal); at >= 0; at = text.IndexOf(name, at + 1, StringComparison.Ordinal))
        {
            var before = at == 0 || !char.IsLetterOrDigit(text[at - 1]);
            var end = at + name.Length;
            var after = end >= text.Length || !char.IsLetterOrDigit(text[end]);
            if (before && after) return true;
        }
        return false;
    }

    /// <summary>A completer for one format over one catalogue.</summary>
    public VCardDeckCompleter(VCardCatalog catalogue, VCardFormat format, VCardDeckCompletionTuning? tuning = null,
        IReadOnlyDictionary<string, double>? weights = null)
    {
        _tuning = tuning ?? new VCardDeckCompletionTuning();
        _weights = weights ?? VCardDeckWeights.Default;
        ArgumentNullException.ThrowIfNull(catalogue);
        ArgumentNullException.ThrowIfNull(format);
        _catalogue = catalogue;
        _format = format;

        foreach (var ten in catalogue.Cards.Where(c => c is { Playable: true, Kind: VCardCardKind.Vt, PowerLevel: 10 }))
        {
            if (ten.EvolvesFrom is null || catalogue.Find(ten.EvolvesFrom) is not { } nine
                || nine.EvolvesFrom is null || catalogue.Find(nine.EvolvesFrom) is not { } eight) continue;
            if (!eight.Playable || !nine.Playable) continue;
            var line = new Line(eight, nine, ten);
            _lines.Add(line);
            _lineOf[eight.Id] = _lineOf[nine.Id] = _lineOf[ten.Id] = line;
        }

        foreach (var card in catalogue.Cards.Where(c => c.Playable))
        {
            if (card.Kind == VCardCardKind.Support) _supports.Add(card);
            else if (card.Kind == VCardCardKind.World) _worlds.Add(card);
            else if (card.Kind == VCardCardKind.Mascot) _mascots.Add(card);
        }

        // Which other cards a printed text names: such a card works only next to the card it talks about.
        var names = catalogue.Cards.Select(c => c.Name).Where(n => n.Length >= 5).Distinct(StringComparer.Ordinal).ToArray();
        foreach (var card in _supports.Concat(_worlds).Concat(_mascots).Concat(_lines.SelectMany(l => l.Cards)))
        {
            if (string.IsNullOrEmpty(card.Text)) continue;
            var found = names.Where(n => !string.Equals(n, card.Name, StringComparison.Ordinal) && Names(card.Text, n)).ToArray();
            if (found.Length > 0) _mentions[card.Id] = found;
        }

        foreach (var card in _supports.Concat(_worlds).Concat(_mascots).Concat(_lines.SelectMany(l => l.Cards)))
        {
            _textScore[card.Id] = TextScore(card.Text) + (card.Kind == VCardCardKind.World ? WorldAdjustment(card.Text ?? "") : 0);
            if (Regex.IsMatch(card.Text ?? "", @"'s VT") && !Regex.IsMatch(card.Text ?? "", @"[Oo]pp's")) _namesOwner.Add(card.Id);
            _elementsNamed[card.Id] = ElementNames.Where(name => Names(card.Text ?? "", name)).ToArray();
        }

        _starters = VCardStarterDecks.Starters
            .Select(id => VCardStarterDecks.Decks()[id].ToDictionary(e => e.Id, e => e.Count, StringComparer.Ordinal)).ToList();
    }

    /// <summary>The Elements a new deck can be built in.</summary>
    public IReadOnlyList<string> Elements => ElementNames;

    private static readonly string[] ElementNames = ["Water", "Fire", "Grass", "Electric", "Platinum", "Chaos", "Divine"];

    /// <summary>How many cards of the deck are shared with the starter deck that shares most.</summary>
    public int MostSharedWithAStarter(IEnumerable<(string Id, int Count)> deck)
    {
        var mine = deck.GroupBy(e => e.Id, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.Sum(e => e.Count), StringComparer.Ordinal);
        return _starters.Max(starter => starter.Sum(e => Math.Min(e.Value, mine.GetValueOrDefault(e.Key))));
    }

    /// <summary>
    /// Completes a deck. With no card in it, builds a new one.
    /// </summary>
    /// <param name="existing">The player's cards: card id and copies.</param>
    /// <param name="seed">Another seed gives another deck; the same seed the same deck.</param>
    /// <param name="element">For a deck built from nothing: the Element it is built in; null lets the seed choose.</param>
    public VCardCompletion Complete(IEnumerable<(string Id, int Count)> existing, int seed, string? element = null)
    {
        ArgumentNullException.ThrowIfNull(existing);
        var have = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var (id, count) in existing)
            if (count > 0) have[id] = have.GetValueOrDefault(id) + count;
        var before = have.Select(e => (e.Key, e.Value)).ToList();

        if (Refuse(have, before) is { } refusal) return refusal;
        var total = have.Values.Sum();
        var size = _format.DeckSize;
        var cards = have.SelectMany(e => Enumerable.Repeat(_catalogue.Require(e.Key), e.Value)).ToList();
        if (total == size)
        {
            return VCardDeckValidator.Validate(_format, cards) is null
                ? Result(VCardCompletionOutcome.AlreadyComplete, have, have, before, fromNothing: false)
                : new VCardCompletion(VCardCompletionOutcome.Refused, before, [], VCardCompletionRefusal.FullButIllegal,
                    Number: total, Limit: size, Elements: VCardDeckValidator.CountedElements(cards));
        }

        var fromNothing = total == 0;
        // Only used when the cards in the deck name no Element (a new deck, or one of Supports and Neutral Worlds alone).
        var chosen = ElementNames.FirstOrDefault(e => string.Equals(e, element, StringComparison.OrdinalIgnoreCase))
                     ?? ChooseElement(have, new Rng(unchecked((ulong)seed * 0xA24BAED4963EE407UL + 7)));
        Dictionary<string, int>? best = null;
        var bestScore = double.NegativeInfinity;
        var bestShare = int.MaxValue;
        var limit = (int)Math.Floor(MaxStarterShare * size);
        for (var attempt = 0; attempt < Candidates; attempt++)
        {
            var rng = new Rng(unchecked((ulong)seed * 0x9E3779B97F4A7C15UL + (ulong)attempt * 0xD1B54A32D192ED03UL + 1));
            var built = Build(have, rng, chosen, out var score);
            if (built is null) continue;
            var share = fromNothing ? MostSharedWithAStarter(built.Select(e => (e.Key, e.Value))) : 0;
            // From nothing the deck must not copy a starter; the best-looking deck inside the limit wins.
            var inside = share <= limit;
            if (best is null || (inside && (bestShare > limit || score > bestScore)) || (!inside && bestShare > limit && share < bestShare))
            {
                best = built; bestScore = score; bestShare = share;
            }
        }

        if (best is null) return Result(VCardCompletionOutcome.AlreadyComplete, have, have, before, fromNothing: false);
        return Result(VCardCompletionOutcome.Completed, best, have, before, fromNothing);
    }

    // ------------------------------------------------------------------------------------------ refusals

    private VCardCompletion? Refuse(Dictionary<string, int> have, List<(string Key, int Value)> before)
    {
        VCardCompletion Refused(VCardCompletionRefusal why, string name = "", int number = 0, int limit = 0, IReadOnlyList<string>? elements = null) =>
            new(VCardCompletionOutcome.Refused, before.Select(e => (e.Key, e.Value)).ToList(), [], why, name, number, limit, Elements: elements);

        foreach (var (id, count) in have)
        {
            if (_catalogue.Find(id) is not { } card) return Refused(VCardCompletionRefusal.UnknownCard, id, count);
            if (!card.Playable) return Refused(VCardCompletionRefusal.NotPlayable, card.Name, count);
            var cap = _format.MaxCopiesFor(card.Kind);
            if (count > cap) return Refused(VCardCompletionRefusal.TooManyCopies, card.Name, count, cap);
        }

        var cards = have.SelectMany(e => Enumerable.Repeat(_catalogue.Require(e.Key), e.Value)).ToList();
        var elements = VCardDeckValidator.CountedElements(cards);
        if (elements.Count > _format.MaxElementsPerDeck)
            return Refused(VCardCompletionRefusal.TooManyElements, number: elements.Count, limit: _format.MaxElementsPerDeck, elements: elements);
        if (cards.Count > _format.DeckSize)
            return Refused(VCardCompletionRefusal.TooManyCards, number: cards.Count, limit: _format.DeckSize);
        return null;
    }

    private VCardCompletion Result(VCardCompletionOutcome outcome, Dictionary<string, int> deck, Dictionary<string, int> original,
        List<(string Key, int Value)> before, bool fromNothing)
    {
        var all = Ordered(deck);
        var added = Ordered(deck.Select(e => (e.Key, Count: e.Value - original.GetValueOrDefault(e.Key))).Where(e => e.Count > 0)
            .ToDictionary(e => e.Key, e => e.Count, StringComparer.Ordinal));
        var cards = deck.SelectMany(e => Enumerable.Repeat(_catalogue.Require(e.Key), e.Value)).ToList();
        return new VCardCompletion(outcome, all, added, FromNothing: fromNothing, Elements: VCardDeckValidator.CountedElements(cards));
    }

    private List<(string Id, int Count)> Ordered(Dictionary<string, int> deck) =>
        deck.OrderBy(e => OrderKey(_catalogue.Require(e.Key)), StringComparer.Ordinal).Select(e => (e.Key, e.Value)).ToList();

    private static string OrderKey(VCardCard card) =>
        ((int)card.Kind) + (card.PowerLevel ?? 0).ToString("D2", System.Globalization.CultureInfo.InvariantCulture) + card.Id;

    // ------------------------------------------------------------------------------------------ building

    private sealed record Line(VCardCard Eight, VCardCard Nine, VCardCard Ten)
    {
        public IEnumerable<VCardCard> Cards => [Eight, Nine, Ten];
        public string? Element => Eight.Element;
    }

    private sealed class Rng(ulong state)
    {
        private ulong _state = state;

        public ulong Next()
        {
            // SplitMix64: small, fixed forever, the same on every platform.
            _state += 0x9E3779B97F4A7C15UL;
            var z = _state;
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            return z ^ (z >> 31);
        }

        public double Double() => (Next() >> 11) * (1.0 / (1UL << 53));
    }

    private sealed class Plan
    {
        public required Dictionary<string, int> Deck;
        public required Rng Rng;
        public required HashSet<string> Elements;
        public int Free;
        public double Score;
    }

    private Dictionary<string, int>? Build(Dictionary<string, int> have, Rng rng, string? element, out double score)
    {
        var plan = new Plan
        {
            Deck = new Dictionary<string, int>(have, StringComparer.Ordinal),
            Rng = rng,
            Elements = new HashSet<string>(
                VCardDeckValidator.CountedElements(have.Select(e => _catalogue.Require(e.Key))), StringComparer.OrdinalIgnoreCase),
            Free = _format.DeckSize - have.Values.Sum(),
        };
        score = 0;

        // 1. The Elements the new cards come from: the deck's own, or one for a deck that has none yet.
        if (plan.Elements.Count == 0) plan.Elements.Add(element ?? ChooseElement(plan.Deck, plan.Rng));

        // 2. What the cards already in the deck need: the forms below an evolution, a Power Level 8 VTuber.
        CompleteEvolutions(plan);
        PairMascots(plan);
        if (!HasPowerLevel8(plan) && !AddLine(plan, 1, 8, fullLine: false, null)) return null;

        // 3. Targets for the rest, scaled to what is free.
        var targets = Targets(plan);

        // 4. Lines first (they carry the Mascots and the search Supports), then the Mascots paired with them, the
        // World and the Supports.
        FillLines(plan, targets.Vt);
        FillMascots(plan, targets.Mascot);
        FillWorlds(plan, targets.World);
        FillSupports(plan, targets.Support);
        // Whatever is still free (a cap that stopped a pick) goes to the best card that still fits.
        FillRest(plan);

        if (plan.Free != 0) return null;
        var deck = plan.Deck.Select(e => _catalogue.Require(e.Key)).ToList();
        var cards = plan.Deck.SelectMany(e => Enumerable.Repeat(_catalogue.Require(e.Key), e.Value)).ToList();
        if (VCardDeckValidator.Validate(_format, cards) is not null) return null;
        score = plan.Score;
        return plan.Deck;
    }

    private bool HasPowerLevel8(Plan plan) =>
        plan.Deck.Any(e => _catalogue.Require(e.Key) is { Kind: VCardCardKind.Vt, PowerLevel: 8 });

    private int Cap(VCardCard card) => _format.MaxCopiesFor(card.Kind);

    private bool Put(Plan plan, VCardCard card, int copies)
    {
        var room = Math.Min(Math.Min(copies, plan.Free), Cap(card) - plan.Deck.GetValueOrDefault(card.Id));
        if (room <= 0) return false;
        plan.Deck[card.Id] = plan.Deck.GetValueOrDefault(card.Id) + room;
        plan.Free -= room;
        return true;
    }

    private string ChooseElement(Dictionary<string, int> deck, Rng rng)
    {
        // A deck that has only Supports leans on what their words name.
        var weights = ElementNames.ToDictionary(e => e, _ => 1.0);
        foreach (var e in deck)
            if (_catalogue.Require(e.Key).Text is { } text)
                foreach (var name in ElementNames)
                    if (Names(text, name)) weights[name] += 4 * e.Value;
        var pick = rng.Double() * weights.Values.Sum();
        foreach (var name in ElementNames)
        {
            pick -= weights[name];
            if (pick <= 0) return name;
        }
        return ElementNames[0];
    }

    /// <summary>A card of an evolved form comes with the forms below it, as many as it has.</summary>
    private void CompleteEvolutions(Plan plan)
    {
        foreach (var id in plan.Deck.Keys.ToList())
        {
            if (!_lineOf.TryGetValue(id, out var line)) continue;
            var copies = plan.Deck[id];
            var card = _catalogue.Require(id);
            if (card.PowerLevel == 10) { Lift(plan, line.Nine, copies); Lift(plan, line.Eight, copies); }
            else if (card.PowerLevel == 9) Lift(plan, line.Eight, copies);
        }
    }

    /// <summary>A Mascot the player put in is next to a VTuber it is paired with: its line comes into the deck.</summary>
    private void PairMascots(Plan plan)
    {
        foreach (var id in plan.Deck.Keys.ToList())
        {
            var mascot = _catalogue.Require(id);
            if (mascot.Kind != VCardCardKind.Mascot) continue;
            if (plan.Deck.Keys.Any(other => VCardPairing.IsPaired(mascot, _catalogue.Require(other)))) continue;
            var line = _lines.Where(l => VCardPairing.IsPaired(mascot, l.Eight) && ElementFits(plan, l.Eight)).OrderBy(l => l.Eight.Id, StringComparer.Ordinal).FirstOrDefault();
            if (line is null) continue;
            // The whole line when it fits in the room that is left for VTubers, the Power Level 8 form otherwise.
            var copies = Math.Min(3, plan.Deck[id] + 1);
            Put(plan, line.Eight, copies);
            if (plan.Free >= 2 * copies + 20) { Put(plan, line.Nine, copies); Put(plan, line.Ten, copies); }
        }
    }

    private void Lift(Plan plan, VCardCard card, int copies)
    {
        var missing = copies - plan.Deck.GetValueOrDefault(card.Id);
        if (missing > 0) Put(plan, card, missing);
    }

    private (int Vt, int Mascot, int World, int Support) Targets(Plan plan)
    {
        // The shape of the measured starter decks: 33 VTuber cards, 2 World, 4 Mascot, 11 Support.
        int Count(VCardCardKind kind) => plan.Deck.Where(e => _catalogue.Require(e.Key).Kind == kind).Sum(e => e.Value);
        var aim = new[] { 33, 4, 2, 11 };
        var held = new[] { Count(VCardCardKind.Vt), Count(VCardCardKind.Mascot), Count(VCardCardKind.World), Count(VCardCardKind.Support) };
        var need = aim.Select((a, i) => Math.Max(0, a - held[i])).ToArray();
        var want = need.Sum();
        if (want > plan.Free)
        {
            // Not enough room for everything: every kind keeps its share, the VTubers the remainder.
            var scaled = need.Select(n => (int)Math.Floor((double)n * plan.Free / want)).ToArray();
            var left = plan.Free - scaled.Sum();
            for (var i = 0; left > 0; i = (i + 1) % 4)
                if (scaled[i] < need[i]) { scaled[i]++; left--; }
            need = scaled;
        }
        else if (want < plan.Free)
        {
            // The player's cards already exceed some kind: the rest of the room goes to VTubers.
            need[0] += plan.Free - want;
        }
        return (need[0], need[1], need[2], need[3]);
    }

    private bool ElementFits(Plan plan, VCardCard card)
    {
        if (string.IsNullOrWhiteSpace(card.Element) || string.Equals(card.Element, VCardDeckValidator.NeutralElement, StringComparison.OrdinalIgnoreCase)) return true;
        return plan.Elements.Contains(card.Element);
    }

    // ------------------------------------------------------------------------------------------ lines

    private void FillLines(Plan plan, int vtSlots)
    {
        var budget = Math.Min(vtSlots, plan.Free);
        var before = plan.Free;
        // Evolutions of Power Level 8 cards the deck holds: the forms the deck can never play are the cheapest gain.
        foreach (var id in plan.Deck.Keys.ToList())
        {
            if (budget <= before - plan.Free) break;
            if (!_lineOf.TryGetValue(id, out var line) || _catalogue.Require(id).PowerLevel != 8) continue;
            var copies = plan.Deck[id];
            foreach (var form in new[] { line.Nine, line.Ten })
            {
                var take = Math.Min(copies - plan.Deck.GetValueOrDefault(form.Id), budget - (before - plan.Free));
                if (take > 0) Put(plan, form, take);
            }
        }

        // New lines: three copies of each form while a whole line fits, then Power Level 8 VTubers alone.
        var guard = 0;
        while (budget - (before - plan.Free) >= 9 && guard++ < 10)
            if (!AddLine(plan, 3, 10, fullLine: true, null)) break;
        guard = 0;
        while (budget - (before - plan.Free) >= 1 && guard++ < 12)
        {
            var left = budget - (before - plan.Free);
            if (left >= 6 && AddLine(plan, 3, 8, fullLine: false, null)) continue;
            // 1 to 5 cards left: copies of Power Level 8 cards the deck holds, or one more partly filled line.
            if (!TopUp(plan, left)) break;
        }
    }

    /// <summary>Adds copies to Power Level 8 cards (then 9, 10) already in the deck, as far as <paramref name="cards"/> goes.</summary>
    private bool TopUp(Plan plan, int cards)
    {
        var moved = false;
        foreach (var level in new[] { 8, 9, 10 })
            foreach (var id in plan.Deck.Keys.ToList())
            {
                var card = _catalogue.Require(id);
                if (card.Kind != VCardCardKind.Vt || card.PowerLevel != level || cards <= 0) continue;
                if (!_lineOf.TryGetValue(id, out var line)) continue;
                // A form is only topped up as far as the form below it, so no copy is stranded.
                var ceiling = level == 8 ? Cap(card) : plan.Deck.GetValueOrDefault((level == 9 ? line.Eight : line.Nine).Id);
                var room = Math.Min(cards, ceiling - plan.Deck[id]);
                if (room > 0 && Put(plan, card, room)) { cards -= room; moved = true; }
            }
        if (cards > 0)
        {
            // A fresh Power Level 8 VTuber for the cards no existing form takes.
            if (AddLine(plan, Math.Min(cards, 3), 8, fullLine: false, null)) moved = true;
        }
        return moved;
    }

    /// <summary>Adds the best line the deck's Elements allow: all three forms, or the Power Level 8 form alone.</summary>
    private bool AddLine(Plan plan, int copies, int _, bool fullLine, VCardCard? mustPair)
    {
        Line? pick = null;
        var pickScore = double.NegativeInfinity;
        foreach (var line in _lines)
        {
            if (!ElementFits(plan, line.Eight) || plan.Deck.ContainsKey(line.Eight.Id)) continue;
            if (fullLine && plan.Deck.ContainsKey(line.Ten.Id)) continue;
            var s = LineScore(plan, line) + plan.Rng.Double() * _tuning.Noise;
            if (s > pickScore) { pick = line; pickScore = s; }
        }
        if (pick is null) return false;
        plan.Score += pickScore;
        var added = Put(plan, pick.Eight, copies);
        if (fullLine)
        {
            Put(plan, pick.Nine, copies);
            Put(plan, pick.Ten, copies);
        }
        return added;
    }

    
    // ------------------------------------------------------------------------------------------ scoring

    /// <summary>Plain-word weights of a printed text: what helps a deck, what costs it.</summary>
    private static double TextScore(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return 0;
        double s = 0;
        if (Regex.IsMatch(text, @"[Dd]raw (\d|a|1|2)")) s += 1.2;
        if (Regex.IsMatch(text, @"[Ss]earch your deck")) s += 1.2;
        if (Regex.IsMatch(text, @"\+\d PL")) s += 1.0;
        if (Regex.IsMatch(text, @"-\d PL to (an |a |target |up to \d |all |2 )?(Opp|your Opp)", RegexOptions.IgnoreCase)) s += 1.0;
        if (Regex.IsMatch(text, @"-\d PL to (a |2 )?(VT|VT's) you control|-\d PL to this VT", RegexOptions.IgnoreCase)) s -= 1.2;
        if (Regex.IsMatch(text, @"[Dd]iscard (a|1|one|any number of) [^.]*from your hand")) s -= 0.8;
        if (Regex.IsMatch(text, @"Crit")) s -= 0.3;
        if (Regex.IsMatch(text, @"[Yy]ou cannot|[Cc]annot be")) s -= 0.8;
        if (Regex.IsMatch(text, @"[Ww]hen your Opp|[Aa]fter your Opp")) s -= 0.5;
        return s;
    }

    private double Score(VCardCard card) =>
        _tuning.Heuristic * _textScore.GetValueOrDefault(card.Id) + _tuning.Learned * _weights.GetValueOrDefault(card.Id);

    private double LineScore(Plan plan, Line line)
    {
        var s = line.Cards.Sum(c => Score(c) + MentionPenalty(plan, c));
        // A line next to a Mascot of the same personality is a pair the deck can use.
        return s;
    }

    private bool InDeck(Plan plan, string name)
    {
        foreach (var id in plan.Deck.Keys)
            if (string.Equals(_catalogue.Require(id).Name, name, StringComparison.Ordinal)) return true;
        return false;
    }

    private double MentionPenalty(Plan plan, VCardCard card)
    {
        if (!_mentions.TryGetValue(card.Id, out var names)) return 0;
        return names.Any(n => !InDeck(plan, n)) ? -4 : 0;
    }

    // ------------------------------------------------------------------------------------------ mascots, worlds, supports

    private void FillMascots(Plan plan, int slots)
    {
        var goal = plan.Free - Math.Max(0, plan.Free - slots);
        var spent = 0;
        var tries = 0;
        while (spent < slots && tries++ < 8)
        {
            var vts = plan.Deck.Keys.Select(_catalogue.Require).Where(c => c.Kind == VCardCardKind.Vt).ToList();
            VCardCard? pick = null;
            var pickScore = double.NegativeInfinity;
            foreach (var mascot in _mascots)
            {
                if (!ElementFits(plan, mascot) || plan.Deck.GetValueOrDefault(mascot.Id) >= Cap(mascot)) continue;
                var paired = vts.Any(vt => VCardPairing.IsPaired(mascot, vt));
                var s = Score(mascot) + MentionPenalty(plan, mascot) + (paired ? 3.5 : 0) + plan.Rng.Double() * _tuning.Noise;
                if (s > pickScore) { pick = mascot; pickScore = s; }
            }
            if (pick is null) break;
            var before = plan.Free;
            Put(plan, pick, Math.Min(Cap(pick), slots - spent));
            spent += before - plan.Free;
            plan.Score += pickScore;
        }
        _ = goal;
    }

    private void FillWorlds(Plan plan, int slots)
    {
        var spent = 0;
        var tries = 0;
        while (spent < slots && tries++ < 3)
        {
            VCardCard? pick = null;
            var pickScore = double.NegativeInfinity;
            foreach (var world in _worlds)
            {
                if (!ElementFits(plan, world) || plan.Deck.ContainsKey(world.Id)) continue;
                var own = !string.Equals(world.Element, VCardDeckValidator.NeutralElement, StringComparison.OrdinalIgnoreCase);
                var s = WorldScore(world) + MentionPenalty(plan, world) + (own ? 0.8 : 0) + plan.Rng.Double() * _tuning.Noise;
                if (s > pickScore) { pick = world; pickScore = s; }
            }
            if (pick is null) break;
            var before = plan.Free;
            Put(plan, pick, Math.Min(Cap(pick), slots - spent));
            spent += before - plan.Free;
            plan.Score += pickScore;
        }
    }

    // A World works for both players, so only the ones that mostly help the player whose deck it is in are wanted.
    private double WorldScore(VCardCard world) => Score(world);

    private static double WorldAdjustment(string text)
    {
        double s = 0;
        if (Regex.IsMatch(text, @"[Pp]layers (must|may only)")) s -= 1.5;
        if (Regex.IsMatch(text, @"[Oo]pp\.? (discards|may)")) s -= 0.5;
        if (Regex.IsMatch(text, @"\+1 PL to all PL10")) s += 2.0;
        return s;
    }

    private void FillSupports(Plan plan, int slots)
    {
        var spent = 0;
        var picked = new HashSet<string>(StringComparer.Ordinal);
        var tries = 0;
        while (spent < slots && tries++ < 16)
        {
            VCardCard? pick = null;
            var pickScore = double.NegativeInfinity;
            foreach (var support in _supports)
            {
                if (picked.Contains(support.Id) || plan.Deck.GetValueOrDefault(support.Id) >= Cap(support)) continue;
                var s = SupportScore(plan, support);
                if (s is null) continue;
                s += plan.Rng.Double() * _tuning.Noise;
                if (s > pickScore) { pick = support; pickScore = s.Value; }
            }
            if (pick is null) break;
            picked.Add(pick.Id);
            // The best-looking Supports come in threes, the middle ones in twos.
            var copies = _tuning.RandomCopies ? 1 + (int)(plan.Rng.Double() * 3) : pickScore >= 3.2 ? 3 : pickScore >= 1.6 ? 2 : 1;
            var before = plan.Free;
            Put(plan, pick, Math.Min(copies, slots - spent));
            spent += before - plan.Free;
            plan.Score += pickScore;
        }
    }

    /// <summary>A Support's worth for this deck, or null when its words do not fit it.</summary>
    private double? SupportScore(Plan plan, VCardCard support)
    {
        var text = support.Text ?? "";
        // An Element the deck does not use: a Shield, a Guardian or a search for that Element is a dead card.
        foreach (var name in _elementsNamed[support.Id])
            if (!plan.Elements.Contains(name)) return null;
        if (_mentions.TryGetValue(support.Id, out var names))
        {
            if (names.Any(n => !InDeck(plan, n))) return null;
        }
        if (_namesOwner.Contains(support.Id)) return null;

        var s = Score(support);
        if (text.StartsWith("Choose one: Search your deck for a", StringComparison.Ordinal)) s += 3.0;
        else if (text.StartsWith("Must be attached to", StringComparison.Ordinal)) s += 1.5;
        return s;
    }

    private void FillRest(Plan plan)
    {
        var guard = 0;
        while (plan.Free > 0 && guard++ < 40)
        {
            if (TopUp(plan, plan.Free)) continue;
            // Any support that fits.
            var pick = _supports.Where(s => plan.Deck.GetValueOrDefault(s.Id) < Cap(s) && SupportScore(plan, s) is not null)
                .OrderByDescending(s => SupportScore(plan, s) + plan.Rng.Double()).FirstOrDefault();
            if (pick is null || !Put(plan, pick, 1)) break;
        }
    }
}
