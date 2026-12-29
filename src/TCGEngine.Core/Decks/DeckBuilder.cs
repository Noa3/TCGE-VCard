// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;

namespace TCGEngine.Core;

/// <summary>
/// A deck under construction, checked against the format it is being built for.
/// </summary>
/// <remarks>
/// <para>
/// Separate from the loader and the writer because those two do not know about formats. The loader
/// reads forty cards without asking whether forty is right; the writer prints whatever it is given.
/// A deck creator that used them directly could produce a file which loads cleanly and is illegal in
/// the format it declares - and the error would only surface at the table, in a lobby, in front of
/// other players.
/// </para>
/// <para>
/// So the rules live here, and a deck is only written when it is legal. The alternative - write it
/// and let the server complain - is the failure mode this class exists to prevent.
/// </para>
/// <remarks>
public sealed partial class DeckBuilder
{
    private readonly IDeckSource _source;

    /// <summary>The game's word for a leader in the builder's English refusals ("leader" unless the game names it).</summary>
    partial void NameLeader(ref string word);

    /// <summary>What the game asks of a leader's card beyond being in its pool: sets a refusal, or leaves it null.</summary>
    partial void CheckLeader(CardDefinition definition, ref string? refusal);
    private readonly Dictionary<string, int> _cards = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, DeckList.Entry> _printingSelections = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// The copies of a printing the deck holds that are marked foil or etched, by finish (only finishes the printing
    /// was made in). The rest of its copies are unmarked: ordinary, or the printing's only finish where it has no
    /// ordinary copy.
    /// </summary>
    private readonly Dictionary<string, Dictionary<string, int>> _marked = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<string> _importProblems = new();

    /// <summary>
    /// Any game's cards and deck rules.
    /// </summary>
    /// <remarks>
    /// <b>One editor for every game.</b> The rules and the card lookup come from the source; a source
    /// that also implements <see cref="IDeckEditPolicy"/> adds its game's own deck rules (finishes,
    /// cards exempt from copy limits, a designated leader card).
    /// </remarks>
    public DeckBuilder(IDeckSource source)
    {
        ArgumentNullException.ThrowIfNull(source);

        _source = source;
        _policy = source as IDeckEditPolicy;
    }

    private readonly IDeckEditPolicy? _policy;

    /// <summary>The cards and deck rules this deck is built from.</summary>
    public IDeckSource Source => _source;

    /// <summary>The rules the deck must satisfy, from whichever game this builder was built for.</summary>
    private DeckBuildRules Rules => _source.Rules;

    private CardDefinition? FindCard(string nameOrId) => _policy?.FindsByPrintingId == true
        ? _source.Find(nameOrId)
        : _source.All.FirstOrDefault(card => card.Id.Equals(nameOrId, StringComparison.OrdinalIgnoreCase)) ?? _source.Find(nameOrId);

    public string Name { get; set; } = "Neues Deck";

    /// <summary>The cards in the deck, by card id, in the order they were added.</summary>
    public IReadOnlyList<string> Cards => _cards.Keys.ToList();

    /// <summary>How many copies of a card the deck holds.</summary>
    /// <remarks>
    /// <b>Public because a count is the first thing anybody asks about a deck.</b> Without it the only
    /// way to learn "how many Forests is this" is to re-read the file it was just written to, which
    /// is a way of not having the answer.
    /// </remarks>
    /// <param name="cardId">The card's id, as in <see cref="Cards"/>.</param>
    public int CountOf(string cardId) => _cards.GetValueOrDefault(cardId);

    /// <summary>
    /// The deck's leader, once one is set: the card a format names in the deck's header. A card in the deck like any
    /// other, tracked separately because the format asks different questions about it.
    /// </summary>
    /// <remarks>
    /// The leader counts among the deck's cards, not beside it. A builder that subtracted one would refuse every legal
    /// deck at its size and accept every illegal one a card short: the number would mean two different things in the
    /// same program. A format without leader rules has none, and setting one there would be inventing a rule.
    /// </remarks>
    public CardDefinition? Leader { get; private set; }

    /// <summary>Removes the leader designation without removing any card copies.</summary>
    public void ClearLeader()
    {
        Leader = null;
        SecondLeader = null;
    }

    /// <summary>How many cards the deck holds without the leader.</summary>
    /// <remarks>
    /// <b>Not what the size rule counts, and that distinction used to be the bug.</b> The leader is inside the deck's
    /// size, not beside it. This property is kept because the leader is a separate object in the builder and its own
    /// count is a real question, but <c>Validate</c> measures <see cref="Size"/>.
    /// </remarks>
    public int MainboardSize => _cards.Values.Sum() - (Leader is not null && _cards.ContainsKey(Leader.Id) ? 1 : 0)
        - (SignatureSpell is not null && _cards.ContainsKey(SignatureSpell.Id) ? 1 : 0)
        - (SecondLeader is not null && _cards.ContainsKey(SecondLeader.Id) ? 1 : 0);

    /// <summary>
    /// Sets the leader, and says why if it cannot be one.
    /// </summary>
    public string? SetLeader(string cardName)
    {
        ArgumentNullException.ThrowIfNull(cardName);

        var word = "leader";
        NameLeader(ref word);
        if (!Rules.HasLeaderRules)
            return $"{_source.DisplayName} is played without a {word}.";

        var definition = FindCard(cardName);

        if (definition is null)
            return $"'{cardName}' is not a card this game knows.";

        // What the game asks of a leader's card (its types), before what every deck asks of it.
        string? refusal = null;
        CheckLeader(definition, ref refusal);
        if (refusal is not null)
            return refusal;

        // A deck text holds its leader's card in one printing: the readers refuse a leader beside another
        // printing of the same card, so a draft like that saves to a file nothing opens again. Another printing
        // of the leader itself replaces the leader's one copy. Another printing of a card the deck holds
        // otherwise is refused, and the player decides which printing stays.
        var replaced = Leader is { } current && !current.Id.Equals(definition.Id, StringComparison.OrdinalIgnoreCase)
            && current.Name.Equals(definition.Name, StringComparison.OrdinalIgnoreCase)
            && _cards.GetValueOrDefault(current.Id) <= 1 ? current : null;
        if (_cards.Keys.Any(id => !id.Equals(definition.Id, StringComparison.OrdinalIgnoreCase)
                && !id.Equals(replaced?.Id, StringComparison.OrdinalIgnoreCase)
                && FindCard(id) is { } held && held.Name.Equals(definition.Name, StringComparison.OrdinalIgnoreCase)))
            return $"{definition.Name} liegt schon in einer anderen Druckvariante im Deck. Mach diese zum {char.ToUpperInvariant(word[0])}{word[1..]} oder nimm sie zuerst heraus.";

        var proposedSize = _cards.Values.Sum(value => (long)value) - _cards.GetValueOrDefault(definition.Id) + 1;
        if (proposedSize > int.MaxValue)
            return "The card count exceeds the supported range.";
        if (replaced is not null)
        {
            _cards.Remove(replaced.Id);
            _printingSelections.Remove(replaced.Id);
            _marked.Remove(replaced.Id);
        }
        Leader = definition;

        // The leader goes into the deck as one copy, inside its size, not beside it. A first version took it out and
        // Validate() counted MainboardSize, so the two mistakes were meant to cancel; they did not, and a correct deck
        // arrived two cards short.
        _cards[definition.Id] = 1;
        FitMarks(definition);

        // The header alone can select a non-default printing; its automatic body copy must keep
        // the same id even when the imported main deck never explicitly listed the leader.
        if (cardName.Equals(definition.Id, StringComparison.OrdinalIgnoreCase)
            && _source.Find(definition.Name)?.Id != definition.Id)
            _printingSelections[definition.Id] = new DeckList.Entry(definition.Id, 1, null, null);

        return null;
    }

    /// <summary>
    /// The finish of the deck's copies of this printing: the one the player or the file picked, or the printing's only
    /// finish when it has no ordinary copy; <see cref="CardFinish.None"/> for a card the deck does not hold. Where the
    /// copies have different finishes, the one most of them have (<see cref="FinishCopies"/> names each).
    /// </summary>
    /// <remarks>
    /// A finish is cosmetic: it is kept only where the printing was offered in it.
    /// </remarks>
    public string FinishOf(string cardId)
    {
        ArgumentNullException.ThrowIfNull(cardId);
        var copies = FinishCopies(cardId);
        // A stable sort: among equal counts the earlier of ordinary, foil, etched.
        return copies.Count == 0 ? CardFinish.None : copies.OrderByDescending(copy => copy.Count).First().Finish;
    }

    /// <summary>
    /// The deck's copies of this printing by the finish they are dealt in, in the order ordinary, foil, etched; empty
    /// for a card the deck does not hold. Two foil copies beside two ordinary ones are two entries.
    /// </summary>
    public IReadOnlyList<(string Finish, int Count)> FinishCopies(string cardId)
    {
        ArgumentNullException.ThrowIfNull(cardId);
        if (!_cards.TryGetValue(cardId, out var total) || total <= 0 || FindCard(cardId) is not { } card)
            return Array.Empty<(string, int)>();
        if (!KnowsFinishes) return new[] { (CardFinish.None, total) };
        var marked = _marked.GetValueOrDefault(card.Id);
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        var unmarked = total - (marked?.Values.Sum() ?? 0);
        if (unmarked > 0) counts[Unmarked(card)] = unmarked;
        foreach (var (finish, count) in marked ?? new Dictionary<string, int>())
            if (count > 0) counts[finish] = counts.GetValueOrDefault(finish) + count;
        return FinishOrder(card)
            .Where(finish => counts.GetValueOrDefault(finish) > 0).Select(finish => (finish, counts[finish])).ToArray();
    }

    /// <summary>
    /// The finishes this printing was offered in, the ordinary copy first: what an editor may offer. A card whose game
    /// prints no finishes is an ordinary copy.
    /// </summary>
    public IReadOnlyList<string> FinishesOffered(string cardId)
    {
        ArgumentNullException.ThrowIfNull(cardId);
        if (FindCard(cardId) is not { } card) return new[] { CardFinish.None };
        return Versions is not null ? FinishOrder(card) : _policy is not null ? _policy.OfferedFinishes(card) : new[] { CardFinish.None };
    }

    // Another game whose cards come in versions (ICopyVersions) uses the same marks: the ordinary copy and the module's
    // versions take the place of foil and etched, and the module says which of them a card has.
    private ICopyVersions? Versions => _source as ICopyVersions;
    private bool KnowsFinishes => _policy is not null || Versions is not null;
    private string Known(string? finish) => Versions is null ? CardFinish.Sanitize(finish) : CardFinish.SanitizeCopy(finish);
    private string Unmarked(CardDefinition card) => Versions is null ? _policy?.ResolveFinish(card, CardFinish.None) ?? CardFinish.None : CardFinish.None;
    private IReadOnlyList<string> FinishOrder(CardDefinition card) => Versions is { } versions
        ? versions.VersionsOf(card.Id).Prepend(CardFinish.None).ToArray() : new[] { CardFinish.None, CardFinish.Foil, CardFinish.Etched };

    /// <summary>Sets the finish of every copy of a printing the deck holds, and says why if it cannot.</summary>
    public string? SetFinish(string cardId, string finish)
    {
        ArgumentNullException.ThrowIfNull(cardId);
        if (FindCard(cardId) is not { } card || !_cards.ContainsKey(card.Id))
            return $"'{cardId}' ist nicht im Deck.";
        var wanted = Known(finish);
        if (NotOffered(card, wanted) is { } refusal) return refusal;
        if (wanted == CardFinish.None) _marked.Remove(card.Id);
        else _marked[card.Id] = new Dictionary<string, int>(StringComparer.Ordinal) { [wanted] = _cards[card.Id] };
        return null;
    }

    /// <summary>
    /// Gives <paramref name="count"/> copies of a printing the deck holds another finish - two of four ordinary copies
    /// foil, say - and says why if it cannot. The number of copies stays as it is.
    /// </summary>
    public string? MoveFinish(string cardId, string from, string to, int count = 1)
    {
        ArgumentNullException.ThrowIfNull(cardId);
        if (FindCard(cardId) is not { } card || !_cards.ContainsKey(card.Id))
            return $"'{cardId}' ist nicht im Deck.";
        var source = Known(from);
        var target = Known(to);
        if (NotOffered(card, target) is { } refusal) return refusal;
        if (count <= 0 || source == target) return null;
        var held = FinishCopies(card.Id).FirstOrDefault(copy => copy.Finish == source).Count;
        if (held < count)
            return $"Das Deck hält nur {held} Kopien von {card.Name} in dieser Ausführung.";
        TakeMarks(card, source, count);
        Mark(card, target, count);
        return null;
    }

    /// <summary>Why this printing cannot have this finish, or null when it can.</summary>
    private string? NotOffered(CardDefinition card, string finish) =>
        FinishesOffered(card.Id).Contains(finish, StringComparer.Ordinal) ? null
        : Versions is not null ? $"{card.Name} gibt es nicht in dieser Version."
        : finish == CardFinish.None
            ? $"{card.Name} gibt es in dieser Druckvariante nicht als gewöhnliche Karte."
            : $"{card.Name} gibt es in dieser Druckvariante nicht als {(finish == CardFinish.Etched ? "Etched-Foil" : "Foil")}.";

    /// <summary>Marks <paramref name="count"/> more copies with a finish; an ordinary copy stays unmarked.</summary>
    private void Mark(CardDefinition card, string finish, int count)
    {
        if (finish == CardFinish.None || count <= 0 || !KnowsFinishes) return;
        if (!_marked.TryGetValue(card.Id, out var marked))
            _marked[card.Id] = marked = new Dictionary<string, int>(StringComparer.Ordinal);
        marked[finish] = marked.GetValueOrDefault(finish) + count;
    }

    /// <summary>
    /// Keeps no more marks than the printing has copies, after its count was set rather than added to (a leader or
    /// a Signature Spell is one copy): the etched marks go first, then the foil ones.
    /// </summary>
    private void FitMarks(CardDefinition card)
    {
        if (!_marked.TryGetValue(card.Id, out var marked)) return;
        var excess = marked.Values.Sum() - _cards.GetValueOrDefault(card.Id);
        foreach (var finish in FinishOrder(card).Reverse())
        {
            if (excess <= 0) break;
            if (!marked.TryGetValue(finish, out var have)) continue;
            var taken = Math.Min(have, excess);
            excess -= taken;
            if (have == taken) marked.Remove(finish);
            else marked[finish] = have - taken;
        }
        if (marked.Count == 0) _marked.Remove(card.Id);
    }

    /// <summary>
    /// Takes the marks of up to <paramref name="count"/> copies dealt in this finish, unmarked copies first; for a
    /// removal the caller lowers the count, for a change of finish it marks them anew.
    /// </summary>
    private void TakeMarks(CardDefinition card, string finish, int count)
    {
        if (count <= 0 || !_marked.TryGetValue(card.Id, out var marked)) return;
        var unmarked = _cards.GetValueOrDefault(card.Id) - marked.Values.Sum();
        if (Unmarked(card) == finish) count -= Math.Min(count, Math.Max(0, unmarked));
        if (count <= 0 || !marked.TryGetValue(finish, out var have)) return;
        if (have <= count) marked.Remove(finish);
        else marked[finish] = have - count;
        if (marked.Count == 0) _marked.Remove(card.Id);
    }

    /// <summary>
    /// Card lines of the files read into this deck whose mark the copies did not get: a finish the printing was not
    /// made in, or lines that cannot say which copy they mean (the game's split of finishes). Those copies are
    /// what the printing is without a mark; the list is what a status says about them.
    /// </summary>
    public List<string> FinishesNotKept { get; } = new();

    /// <summary>Card lines of the files read into this deck whose printing is not listed; another printing of the same card stands in.</summary>
    public List<string> PrintingsReplaced { get; } = new();

    /// <summary>How many cards the deck holds, counting copies.</summary>
    public int Size => _cards.Values.Sum();

    /// <summary>
    /// Adds copies of a card, and says why if it will not.
    /// </summary>
    /// <remarks>
    /// The reason, and never a bare false. "Wood Elf is a Land type" tells a builder which card is
    /// the problem; a false tells them nothing and they go looking for a bug.
    /// </remarks>
    public string? Add(string cardName, int count) => AddCopies(cardName, count, null);

    /// <summary>Adds copies of a card in one finish, and says why if it will not.</summary>
    /// <remarks>Only a finish the printing was made in; the other overload gives new copies the mark the copies share.</remarks>
    public string? Add(string cardName, int count, string finish) => AddCopies(cardName, count, Known(finish));

    private string? AddCopies(string cardName, int count, string? finish)
    {
        ArgumentNullException.ThrowIfNull(cardName);

        if (count <= 0)
            return $"The number of copies to add must be at least 1, not {count}.";

        var definition = FindCard(cardName);

        if (definition is null)
            return $"'{cardName}' is not a card this game knows.";

        if (finish is not null && NotOffered(definition, finish) is { } unavailable)
            return unavailable;

        var already = _cards.GetValueOrDefault(definition.Id);
        // Unlimited is a copy-rule exemption, not permission to overflow the serialized int counts.
        if (_cards.Values.Sum(value => (long)value) + count > int.MaxValue)
            return "The card count exceeds the supported range.";
        var wanted = already + count;
        var namedCount = (_policy?.FindsByPrintingId == true || Rules.UniqueCardNames || Rules.MaxCopiesPerCard is not null)
            ? CopiesWithName(definition.Name) + count : wanted;

        // Dieselbe Unterscheidung wie in Validate: der Kommandeur hat seine eigene Grenze, die
        // uebrigen Karten die des Formats. Ohne das war ein Deck, in dem der Anfuehrer
        // stand, schon beim zweiten Hinzufuegen gescheitert - "1x erlaubt, 2 vorhanden" - obwohl
        // das Setzen des Kommandeurs ihn vorher aus dem Deck genommen hatte und die Regel genau
        // eine Kopie erlaubt.
        if (Leader is not null && Leader.Id == definition.Id)
        {
            if (Rules.LeaderMaxCopies is { } leaderCap && wanted > leaderCap)
                return $"{_source.DisplayName} allows at most {leaderCap}× {definition.Name}, and the deck would hold {wanted}.";
            if (Rules.ValidateCard?.Invoke(_policy?.FindsByPrintingId == true ? definition.Id : definition.Name, (int)namedCount) is { } leaderProblem)
                return leaderProblem;
        }
        else if (Rules.UniqueCardNames
                 && namedCount > 1
                 && !IsExemptFromCopyLimits(definition)
                 && !HasPrintedCopyLimit(definition))
        {
            // CR 903.5b, beim Bauen und nicht erst beim Checkn: wer vier Forests hinzufuegt, soll
            // es da hoeren, nicht drei Karten weiter, wenn er auf Speichern drueckt.
            //
            // Geprueft wird `wanted`, nicht `already`: "Add(Forest, 2)" auf ein leeres Deck ist
            // genauso ein Verstoß wie ein zweiter Aufruf mit einer Kopie. Die erste Fassung sah nur
            // nach already und liess deshalb den ersten Doppelaufruf durch, um den zweiten zu melden -
            // die Meldung kam, aber das Deck enthielt schon zwei.
            return $"{_source.DisplayName} allows only one copy of {definition.Name}, because every card other than a basic land must have a different English name (CR 903.5b), and the deck would hold {namedCount}.";
        }
        else if (Rules.ValidateCard?.Invoke(_policy?.FindsByPrintingId == true ? definition.Id : definition.Name, (int)namedCount) is { } card)
        {
            return card;
        }
        else if (Rules.MaxCopiesPerCard is { } cap && namedCount > cap
                 && !IsExemptFromCopyLimits(definition)
                 && !HasPrintedCopyLimit(definition))
        {
            return $"{_source.DisplayName} allows at most {cap}× {definition.Name}, and the deck would hold {namedCount}.";
        }

        var banned = Rules.BannedTypes.FirstOrDefault(b => definition.HasType(b));

        if (banned is not null)
            return $"{definition.Name} has the card type {banned}, which {_source.DisplayName} does not allow.";

        _cards[definition.Id] = wanted;
        // New copies take the mark every copy already carries, so a printing made foil stays foil as it grows; a row of
        // one finish adds copies in that finish.
        Mark(definition, finish ?? SharedMark(definition, already), count);
        RememberPickedPrinting(cardName, definition);
        return null;
    }

    /// <summary>The mark all of a printing's <paramref name="copies"/> copies carry, or none where they differ or carry none.</summary>
    private string SharedMark(CardDefinition card, int copies) =>
        copies > 0 && _marked.TryGetValue(card.Id, out var marked) && marked.Count == 1 && marked.Values.Single() == copies
            ? marked.Keys.Single() : CardFinish.None;

    private DeckPrintingLookup? _printings;

    /// <summary>
    /// Keeps a printing that was asked for by its own id where the card's name stands for another one.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>The same promise a file line gets.</b> <see cref="LoadInto"/> keeps a printing a line names by set and
    /// number or by id, and <see cref="SetLeader"/> keeps a leader named by id. A printing picked in the
    /// editor is the third way to ask for one, and it was the only one written as the bare name: the deck that
    /// was saved was not the deck that had been built.
    /// </para>
    /// <para>
    /// <b>Written as a file would write it</b>, "Forest (SET) 168", when exactly that line reads
    /// back as this card; otherwise as the id, which always does. A request by name, and the printing the name
    /// stands for anyway, leave no mark, so a deck built from names is written as before.
    /// </para>
    /// </remarks>
    private void RememberPickedPrinting(string asked, CardDefinition definition)
    {
        if (_printingSelections.ContainsKey(definition.Id)
            || !asked.Equals(definition.Id, StringComparison.OrdinalIgnoreCase)
            || _source.Find(definition.Name)?.Id == definition.Id)
            return;

        var number = definition.CollectorNumber.Length > 0 ? definition.CollectorNumber : null;
        var line = $"1 {definition.Name} ({definition.SetCode})" + (number is null ? string.Empty : $" {number}");
        var read = definition.SetCode.Length > 0 ? DeckList.ParseText(line) : null;
        var asFile = read is { Warnings.Count: 0, Cards.Count: 1 }
            && read.Cards[0] is { } entry
            && (_printings ??= new DeckPrintingLookup(_source.All, _source.SetNamesFor))
                .Find(entry.Name, entry.SetCode, entry.CollectorNumber)?.Id == definition.Id;

        if (asFile)
            _printingSelections[definition.Id] = new DeckList.Entry(definition.Name, 1, definition.SetCode, number);
        else if (FindCard(definition.Id)?.Id == definition.Id)
            _printingSelections[definition.Id] = new DeckList.Entry(definition.Id, 1, null, null);
    }

    /// <summary>
    /// Basic-land copy exemptions depend on the Basic supertype, not basic land subtypes.
    /// </summary>
    /// <remarks>
    /// CR 305.8 permits subtype-less basics such as Wastes and excludes nonbasic lands that happen
    /// to have Forest or Island subtypes. CR 903.5b exempts basic cards, not those five subtype names.
    /// </remarks>
    private bool IsExemptFromCopyLimits(CardDefinition definition) => _policy?.IsExemptFromCopyLimits(definition) == true;

    /// <summary>
    /// Whether a card's own text sets how many of it a deck can have: its number, checked by the format's card check,
    /// replaces the format's copy limit and its singleton rule.
    /// </summary>
    private bool HasPrintedCopyLimit(CardDefinition definition) =>
        _policy?.HasPrintedCopyLimit(definition) == true;

    private long CopiesWithName(string name)
    {
        var names = _policy?.FindsByPrintingId == true ? null : CardNames();
        return _cards.Sum(entry => string.Equals(
            (names is null ? _source.Find(entry.Key) : names.GetValueOrDefault(entry.Key))?.Name,
            name, StringComparison.OrdinalIgnoreCase) ? (long)entry.Value : 0L);
    }

    /// <summary>Removes copies of a card, unmarked ones first. Removing more than are there is not an error.</summary>
    public void Remove(string cardName, int count) => RemoveCopies(cardName, count, null);

    /// <summary>Removes copies of a card that are dealt in one finish. Removing more than are there is not an error.</summary>
    public void Remove(string cardName, int count, string finish) => RemoveCopies(cardName, count, Known(finish));

    private void RemoveCopies(string cardName, int count, string? finish)
    {
        var definition = FindCard(cardName);

        if (definition is null)
            return;

        if (!_cards.TryGetValue(definition.Id, out var have))
            return;

        if (finish is not null)
            count = Math.Min(count, FinishCopies(definition.Id).FirstOrDefault(copy => copy.Finish == finish).Count);
        if (count <= 0)
            return;

        var left = have - count;

        if (left <= 0)
        {
            _cards.Remove(definition.Id);
            _printingSelections.Remove(definition.Id);
            _marked.Remove(definition.Id);
        }
        else
        {
            // The marks first, while the count still says how many copies are unmarked.
            if (finish is not null) TakeMarks(definition, finish, count);
            else TakeAnyMarks(definition, count);
            _cards[definition.Id] = left;
        }
    }

    /// <summary>Takes the marks of <paramref name="count"/> copies that leave: unmarked copies leave first, then etched, then foil.</summary>
    private void TakeAnyMarks(CardDefinition card, int count)
    {
        if (!_marked.TryGetValue(card.Id, out var marked)) return;
        var unmarked = _cards.GetValueOrDefault(card.Id) - marked.Values.Sum();
        var rest = count - Math.Min(count, Math.Max(0, unmarked));
        foreach (var finish in FinishOrder(card).Reverse())
        {
            if (rest <= 0) break;
            if (!marked.TryGetValue(finish, out var have)) continue;
            var taken = Math.Min(have, rest);
            rest -= taken;
            if (have == taken) marked.Remove(finish);
            else marked[finish] = have - taken;
        }
        if (marked.Count == 0) _marked.Remove(card.Id);
    }

    /// <summary>
    /// Every reason this deck cannot be played in this format, or an empty list when it can.
    /// </summary>
    /// <remarks>
    /// All of them, not the first. A game's match admission reports the first
    /// because a game has to refuse; a builder is the other way round, and a player fixing a deck
    /// wants the whole list in one pass rather than discovering the next problem each time they save.
    /// </remarks>
    public IReadOnlyList<string> Validate()
        => ValidateIssues().Select(issue => issue.Message).ToArray();

    /// <summary>The same validation pass with structured UI diagnostics; custom source messages remain literal.</summary>
    public IReadOnlyList<DeckValidationIssue> ValidateIssues()
    {
        var problems = _importProblems.Select(message => new DeckValidationIssue(DeckValidationCode.Source, message)).ToList();

        if (Rules.MinimumSize > 0 || Rules.MaximumSize is not null)
        {
            // Size, not MainboardSize: the leader counts among the deck's cards. Counting MainboardSize reported every
            // deck with a leader one card short, and refused it.
            // Cards the game sets aside at setup are counted on their own (AddPileIssues).
            var counted = DrawnSize;

            if (counted < Rules.MinimumSize)
                problems.Add(new(DeckValidationCode.MinimumSize, $"{_source.DisplayName} requires at least {Rules.MinimumSize} cards, and the deck has {counted}.",
                    FormatName: _source.DisplayName, Limit: Rules.MinimumSize, Count: counted));

            if (counted > Rules.MaximumSize)
                problems.Add(new(DeckValidationCode.MaximumSize, $"{_source.DisplayName} allows at most {Rules.MaximumSize} cards, and the deck has {counted}.",
                    FormatName: _source.DisplayName, Limit: Rules.MaximumSize!.Value, Count: counted));
        }

        // Einmal nachschlagen statt einmal pro Karte. GetAllDefinitions() baut jedes Mal eine neue
        // Liste ueber den ganzen Pool - 65 000 Definitionen, 40 Mal aufgerufen, fuer ein Deck, das
        // man in unter einer Sekunde pruefen will.
        var names = CardNames();

        if ((SecondLeader is null ? _policy?.DeckIssue(_cards, Leader?.Id, SignatureSpell?.Id)
                : _policy?.DeckIssue(_cards, Leader?.Id, SignatureSpell?.Id, SecondLeader.Id)) is { } leaderIssue)
            problems.Add(leaderIssue);

        // Zwei Grenzwerte, und sie gelten fuer verschiedene Karten.
        //
        // The leader's own copy limit, and the limits of every other card (a singleton format exempts basic lands).
        // Both used to live in one field, and a deck full of basic lands was refused with "at most 1x" - the one
        // number was applied to every card it was not meant for.
        var groups = _cards.GroupBy(entry => names.GetValueOrDefault(entry.Key)?.Name ?? entry.Key, StringComparer.OrdinalIgnoreCase);
        foreach (var group in groups)
        {
            var id = group.First().Key;
            var copies = group.Sum(entry => (long)entry.Value);
            var definition = names.GetValueOrDefault(id);
            var cardName = definition?.Name ?? id;
            var isLeader = Leader is not null && Leader.Id == id;

            // Leader copy limits differ, but source-wide card and type restrictions still apply.
            // A format's legality list answers in a structured issue the workshop can translate; it is the
            // same sentence ValidateCard would return, so it stands in for it rather than beside it.
            var legality = _policy?.LegalityIssue(cardName, checked((int)copies));
            var cardProblem = legality?.Message
                ?? Rules.ValidateCard?.Invoke(_policy?.FindsByPrintingId == true ? id : cardName, checked((int)copies));
            if (legality is not null)
                problems.Add(legality);
            else if (cardProblem is not null)
                problems.Add(new(DeckValidationCode.Source, cardProblem));
            var banned = definition is null
                ? null
                : Rules.BannedTypes.FirstOrDefault(b => definition.HasType(b));
            if (banned is not null)
                problems.Add(new(DeckValidationCode.BannedType, $"{cardName} has the card type {banned}, which {_source.DisplayName} does not allow.",
                    FormatName: _source.DisplayName, CardName: cardName, CardType: banned));

            // Der Kommandeur wird nicht als Kopie gezaehlt: er ist ein einziges Deck, kein
            // Vierer-Stapel, und eine Deckliste, die ihn mitzaehlt, meldet zu viele Kopien fuer
            // eine Karte, die es nur einmal gibt.
            if (isLeader)
            {
                if (Rules.LeaderMaxCopies is { } leaderCap && copies > leaderCap)
                    problems.Add(new(DeckValidationCode.CopyLimit, $"{_source.DisplayName} allows at most {leaderCap}× {cardName}, and the deck holds {copies}.",
                        FormatName: _source.DisplayName, CardName: cardName, Limit: leaderCap, Count: copies));

                continue;
            }

            if (cardProblem is null && Rules.MaxCopiesPerCard is { } cap && copies > cap
                && !(definition is not null && IsExemptFromCopyLimits(definition))
                && !(definition is not null && HasPrintedCopyLimit(definition)))
                problems.Add(new(DeckValidationCode.CopyLimit, $"{_source.DisplayName} allows at most {cap}× {cardName}, and the deck holds {copies}.",
                    FormatName: _source.DisplayName, CardName: cardName, Limit: cap, Count: copies));

            // CR 903.5b: jede andere Karte als ein Grundland braucht einen anderen englischen Namen.
            // Das ist keine Kopiengrenze, die man umrechnen kann, sondern eine Regel ueber Namen -
            // "Forest" darf nicht viermal vorkommen, egal wie viele Kopien das Deck noch hat. Und es
            // ist eine andere Regel als die Vierfachgrenze, weshalb sie auch eine andere Pruefung
            // verdient: die Kartengrenze zaehlt Exemplare, diese zaehlt Namen.
            if (Rules.UniqueCardNames
                && copies > 1
                && definition is not null
                && !IsExemptFromCopyLimits(definition)
                && !HasPrintedCopyLimit(definition))
            {
                problems.Add(new(DeckValidationCode.UniqueName, $"{_source.DisplayName} allows only one copy of {cardName}, because every card other than a basic land must have a different English name (CR 903.5b), and the deck holds {copies}.",
                    FormatName: _source.DisplayName, CardName: cardName, Count: copies));
            }

        }

        AddPileIssues(problems);
        return problems;
    }

    /// <summary>Whether this deck may be played in its format.</summary>
    public bool IsLegal => Validate().Count == 0;


    /// <summary>
    /// Fills an existing deck from an already-parsed deck file.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Separate from <c>FromDeckFile</c> so that the file format is not one game's.</b>
    /// Everything below the format header is the same work whatever the game: resolve a name,
    /// count it, report the ones that did not resolve. Only choosing the format is the game's, and
    /// every game's editor reuses the rest instead of writing a second parser for the same file.
    /// </para>
    /// <para>
    /// <b>Unresolved names are reported, not skipped</b>, and an over-count is not an import
    /// error: the first goes to <c>Unresolved</c> because the card is not in the deck and nobody
    /// will find it, the second is left to <c>Validate</c> because the card is there and only the
    /// amount is wrong. Two problems, two places.
    /// </para>
    /// </remarks>
    public static void LoadInto(DeckBuilder builder, DeckList.Parsed parsed)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(parsed);

        if (parsed.Leader is { } leader)
            builder.SetLeader(leader);
        foreach (var entry in parsed.Side)
            builder.LoadSide(entry);
        // The Signature Spell header. A refusal is kept as an import problem rather than dropped, so a
        // file that names one for a format without one (or names no spell it may be) is not saved as a deck without it.
        // The second leader header (PARTNER:): a refusal is kept as an import problem, as the Signature Spell's is.
        if (parsed.Partner is { } second && builder.SetSecondLeader(second) is { } secondProblem)
        {
            builder.Unresolved.Add(secondProblem);
            builder._importProblems.Add(secondProblem);
        }
        if (parsed.SignatureSpell is { } signature && builder.SetSignatureSpell(signature) is { } signatureProblem)
        {
            builder.Unresolved.Add(signatureProblem);
            builder._importProblems.Add(signatureProblem);
        }

        DeckPrintingLookup? printings = null;
        // Every line's finish and count per printing, decided once all lines are read (the game's split of finishes).
        var asked = new Dictionary<string, List<(string Finish, int Count, string Line)>>(StringComparer.OrdinalIgnoreCase);
        void Ask(string id, string finish, string line, int count)
        {
            if (!asked.TryGetValue(id, out var list)) asked[id] = list = new();
            list.Add((finish, count, line));
        }
        if (builder.Leader is { } named && parsed.LeaderFinish.Length > 0)
            Ask(named.Id, parsed.LeaderFinish, DeckList.LeaderHeader + " " + parsed.Leader, 1);
        foreach (var eintrag in parsed.Cards)
        {
            var standIn = false;
            var selected = eintrag.SetCode is not null || eintrag.CollectorNumber is not null
                ? (printings ??= new DeckPrintingLookup(builder._source.All, builder._source.SetNamesFor))
                    .FindOrStandIn(eintrag.Name, eintrag.SetCode, eintrag.CollectorNumber, builder._source.StandInFor, out standIn) : builder.FindCard(eintrag.Name);
            if (selected is null)
            {
                builder.Unresolved.Add(eintrag.SetCode is not null || eintrag.CollectorNumber is not null
                    ? $"Unavailable or ambiguous printing: {eintrag.Name} ({eintrag.SetCode}) {eintrag.CollectorNumber}"
                    : eintrag.Name);
                continue;
            }
            if (builder.Leader is { } leaderCard
                && (printings ??= new DeckPrintingLookup(builder._source.All, builder._source.SetNamesFor)).ConflictsWithLeader(leaderCard.Id, new[] { selected }))
            {
                var word = "leader";
                builder.NameLeader(ref word);
                var problem = $"The {word} header and main-deck printing disagree; use the {word}'s exact definition id in the header.";
                builder.Unresolved.Add(problem); builder._importProblems.Add(problem); continue;
            }
            if (builder.SignatureSpell is { } signatureSpell
                && (printings ??= new DeckPrintingLookup(builder._source.All, builder._source.SetNamesFor)).ConflictsWithLeader(signatureSpell.Id, new[] { selected }))
            {
                var problem = "The Signature Spell header and main-deck printing disagree; use the Signature Spell's exact definition id in the header.";
                builder.Unresolved.Add(problem); builder._importProblems.Add(problem); continue;
            }
            if (eintrag.SetCode is not null || eintrag.CollectorNumber is not null)
            {
                builder._printingSelections[selected.Id] = eintrag with
                {
                    Name = eintrag.Name.Equals(selected.Id, StringComparison.Ordinal) ? selected.Id : selected.Name,
                    SetCode = selected.SetCode,
                    CollectorNumber = (standIn ? null : eintrag.CollectorNumber) ?? (selected.CollectorNumber.Length > 0 ? selected.CollectorNumber : null),
                };
            }
            else if (eintrag.Name.Equals(selected.Id, StringComparison.OrdinalIgnoreCase)
                && builder._source.Find(selected.Name)?.Id != selected.Id)
                builder._printingSelections[selected.Id] = eintrag with { Name = selected.Id };
            var asWritten = eintrag.Name + (eintrag.SetCode is null ? string.Empty : $" ({eintrag.SetCode})")
                + (eintrag.CollectorNumber is null ? string.Empty : $" {eintrag.CollectorNumber}");
            if (standIn) builder.PrintingsReplaced.Add(asWritten);
            Ask(selected.Id, eintrag.Finish, asWritten, eintrag.Count);
            // The header and the card list may name the same card, and the leader belongs inside the deck's size, so it
            // stands in both. Counted once, not twice: SetLeader already put one copy into the deck.
            if (parsed.Leader is { } k
                && builder.Leader is { } gesetzt
                && gesetzt.Id == selected.Id)
            {
                var vorhanden = builder.CountOf(gesetzt.Id);

                if (vorhanden >= eintrag.Count)
                    continue;

                builder.ImportCard(eintrag.Name, eintrag.Count - vorhanden, selected);
                continue;
            }

            // The Signature Spell likewise: its header put one copy into the deck, and the card list may name it too.
            if (parsed.SignatureSpell is not null
                && builder.SignatureSpell is { } designated
                && designated.Id == selected.Id)
            {
                var held = builder.CountOf(designated.Id);
                if (held >= eintrag.Count)
                    continue;
                builder.ImportCard(eintrag.Name, eintrag.Count - held, selected);
                continue;
            }

            builder.ImportCard(eintrag.Name, eintrag.Count, selected);
        }

        if (builder.Versions is { } versions)
            foreach (var (id, copies) in builder._cards.ToArray())
                if (builder.FindCard(id) is { } versioned)
                    foreach (var (finish, count) in CopyVersions.Keep(versions, id, copies, parsed.Versions)) builder.Mark(versioned, finish, count);

        // Line by line, as the server decides it: each line's copies get the finish it asks for where the printing was
        // made in it, and a mark the copies do not get is said rather than dropped in silence.
        foreach (var (id, lines) in asked)
        {
            if (!builder._cards.TryGetValue(id, out var copies) || builder.FindCard(id) is not { } card) continue;
            if (builder._policy is null)
            {
                foreach (var line in lines)
                    if (CardFinish.Sanitize(line.Finish).Length > 0) builder.FinishesNotKept.Add(line.Line);
                continue;
            }
            var split = builder._policy.SplitFinishes(card, lines.Select(line => (line.Finish, line.Count)).ToArray(), copies);
            foreach (var (finish, count) in split.Kept) builder.Mark(card, finish, count);
            foreach (var index in split.NotKept) builder.FinishesNotKept.Add(lines[index].Line);
        }
    }

    private void ImportCard(string name, int count, CardDefinition selected)
    {
        // A draft must retain known illegal quantities/types so Validate can report them and the
        // editor can repair them. Use the resolved definition directly: generic sources promise
        // name lookup, not id lookup. Interactive Add keeps refusing illegal edits as before.
        if (count > 0 && _cards.Values.Sum(value => (long)value) + count <= int.MaxValue)
            _cards[selected.Id] = _cards.GetValueOrDefault(selected.Id) + count;
        else
            // Unrepresentable totals cannot be retained in int counts. Keep their existing error
            // visible until a corrected file is imported, rather than silently accepting a subset.
            _importProblems.Add($"Card '{name}' has a quantity that cannot be preserved in this deck.");
    }

    /// <summary>
    /// Card names from the file that this card pool does not have.
    /// </summary>
    /// <remarks>
    /// Kept, never printed into the deck. A name that was not resolved is a question for the person
    /// building it — did they mistype it, or is the pool missing the card? — and a builder that
    /// quietly dropped it would turn that question into a deck that plays wrong.
    /// </remarks>
    public List<string> Unresolved { get; } = new();

    /// <summary>
    /// Writes the deck in the format a deck file uses, with the printed card names.
    /// </summary>
    /// <remarks>
    /// The printed names and not the internal ids, because a deck file is read by other deck
    /// tools - that is the whole reason the format exists. An id is meaningless outside this
    /// engine, and a file only one program can read is not an interchange format.
    ///
    /// Sorted by count and then by name, so the same deck written twice is byte-identical. A deck
    /// that changes when it is saved is a deck nobody can keep in version control.
    /// </remarks>
    public string ToDeckFile()
    {
        if (_importProblems.Count > 0)
            throw new InvalidOperationException(_importProblems[0]);
        var names = CardNames();

        // The leader stays a line of the card list: it counts among the deck's cards, and the header is extra
        // information for the reader, not a second place the same card stands. A reader counting both is one over.
        // One line per printing and mark: two foil copies beside two ordinary ones are two lines, as a deck site writes them.
        var cards = new List<(string, int)>();
        foreach (var (id, total) in _cards)
        {
            var printed = _printingSelections.TryGetValue(id, out var printing)
                ? printing.Name + (printing.SetCode is null ? string.Empty : $" ({printing.SetCode})")
                    + (printing.CollectorNumber is null ? string.Empty : $" {printing.CollectorNumber}")
                : names.GetValueOrDefault(id)?.Name ?? id;
            // A module's versions stand on lines of their own below the cards; the card line names all copies.
            var marked = Versions is null ? _marked.GetValueOrDefault(id) : null;
            var unmarked = total - (marked?.Values.Sum() ?? 0);
            if (unmarked > 0) cards.Add((printed, unmarked));
            foreach (var finish in new[] { CardFinish.Foil, CardFinish.Etched })
                if (marked is not null && marked.TryGetValue(finish, out var copies) && copies > 0)
                    cards.Add((printed + FinishMark(finish), copies));
        }
        cards = cards.OrderByDescending(c => c.Item2).ThenBy(c => c.Item1, StringComparer.Ordinal).ToList();

        var leaderLine = Leader is null
            ? null
            : _printingSelections.ContainsKey(Leader.Id) ? Leader.Id : names.GetValueOrDefault(Leader.Id)?.Name ?? Leader.Name;
        var signatureSpell = SignatureSpell is null
            ? null
            : _printingSelections.ContainsKey(SignatureSpell.Id) ? SignatureSpell.Id : names.GetValueOrDefault(SignatureSpell.Id)?.Name ?? SignatureSpell.Name;

        var secondLeader = SecondLeader is null
            ? null
            : _printingSelections.ContainsKey(SecondLeader.Id) ? SecondLeader.Id : names.GetValueOrDefault(SecondLeader.Id)?.Name ?? SecondLeader.Name;

        var text = DeckList.WriteText(Name, _source.FormatName, cards, leaderLine, signatureSpell, secondLeader);
        if (_side.Count > 0 && !text.EndsWith('\n')) text += Environment.NewLine;
        return text + SideLines() + VersionLines();
    }

    /// <summary>The <c># VERSION:</c> lines of the deck, by card id and in the module's order; empty without versions.</summary>
    private string VersionLines() => Versions is null ? string.Empty
        : string.Concat(_marked.OrderBy(entry => entry.Key, StringComparer.Ordinal)
            .SelectMany(entry => FinishCopies(entry.Key).Where(copy => copy.Finish != CardFinish.None)
                .Select(copy => CopyVersions.Write(new CopyVersions.Line(copy.Count, entry.Key, copy.Finish)) + Environment.NewLine)));

    /// <summary>The mark a finish adds to a card line, as Moxfield writes it; nothing for an ordinary copy.</summary>
    public static string FinishMark(string finish) => CardFinish.Sanitize(finish) switch
    {
        CardFinish.Foil => " *F*",
        CardFinish.Etched => " *E*",
        _ => string.Empty,
    };

    /// <summary>The card definitions of the deck, by id, looked up once.</summary>
    /// <remarks>
    /// <b>Public because "which card is this?" is a real question.</b> The builder works in card ids
    /// internally, but a person reading a deck — and a client drawing one — needs the printed name,
    /// and the only honest way to get it is from the same pool the deck was built against.
    /// </remarks>
    public Dictionary<string, CardDefinition> CardNames() =>
        _source.All.ToDictionary(d => d.Id, StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Searches the card pool, so a builder can find a card by part of its name.
    /// </summary>
    /// <remarks>
    /// Case-insensitive and substring, because a person remembers one word of a card's name, not how it
    /// begins. A prefix-only search would miss every card with that word in the middle, which is the wrong way round.
    /// </remarks>
    public IReadOnlyList<CardDefinition> Search(string query, int limit = 20)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (string.IsNullOrWhiteSpace(query))
            return Array.Empty<CardDefinition>();

        return _source.All
            .Where(d => d.Name.Contains(query, StringComparison.OrdinalIgnoreCase))
            .OrderBy(d => d.Name, StringComparer.OrdinalIgnoreCase)
            .Take(limit)
            .ToList();
    }
}
