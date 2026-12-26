// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;

namespace TCGEngine.Games.VCard;

/// <summary>
/// The decks this module offers a lobby, and the card definitions behind them.
/// </summary>
/// <remarks>
/// <para>
/// <b>The constructor refuses to build an illegal deck.</b> A pool that hands a lobby a list the
/// format forbids produces a match that cannot be played, and the failure surfaces at the first turn
/// as an unreadable board rather than at the lobby as a sentence. So the same
/// <see cref="VCardDeckValidator"/> the deck builder uses runs here, and a violation throws with the
/// deck id and the rule in the message.
/// </para>
/// <para>
/// <b>No registration yet.</b> This type is deliberately not wired into <c>SpielRegistry</c>. Tests
/// elsewhere enumerate every registered game and every format, so registering a new game turns them
/// red for a reason that has nothing to do with this module - the same false alarm the whole
/// isolation work exists to prevent. Registration is its own step, with its own measurements.
/// </para>
/// <para>
/// <b>Definitions are the engine's projection, not the source of truth.</b> Rules read
/// <see cref="VCardCard"/> from the catalogue - power level, element, evolution link - because those
/// are VCard concepts with no place in <see cref="CardDefinition"/>. What the match registry needs is
/// a definition per dealable id, complete enough that no card is unreadable; anything game-specific
/// stays in the catalogue where it can be checked.
/// </para>
/// </remarks>
public sealed class VCardPool : ICardPool
{
    private readonly VCardCatalog _catalogue;
    private readonly Dictionary<string, IReadOnlyList<string>> _decks;
    private readonly Dictionary<string, CardDefinition> _definitions;

    /// <summary>Builds the pool from a catalogue and a set of deck lists, validating each one.</summary>
    /// <param name="catalogue">The card catalogue the deck ids must resolve against.</param>
    /// <param name="decks">Deck id to (card id, copies) list.</param>
    /// <exception cref="InvalidOperationException">A deck breaks a format rule or names an unknown card.</exception>
    public VCardPool(
        VCardCatalog catalogue,
        IReadOnlyDictionary<string, IReadOnlyList<(string Id, int Count)>> decks)
    {
        ArgumentNullException.ThrowIfNull(catalogue);
        ArgumentNullException.ThrowIfNull(decks);

        _catalogue = catalogue;
        _decks = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);
        _definitions = new Dictionary<string, CardDefinition>(StringComparer.Ordinal);

        foreach (var (deckId, list) in decks)
        {
            var cards = new List<VCardCard>();
            var ids = new List<string>();
            foreach (var (cardId, count) in list)
            {
                var card = catalogue.Find(cardId)
                    ?? throw new InvalidOperationException(
                        $"Deck '{deckId}' names the card '{cardId}', which the catalogue " +
                        $"'{catalogue.DataVersion}' does not contain.");

                for (var copy = 0; copy < count; copy++)
                {
                    cards.Add(card);
                    ids.Add(card.Id);
                }
            }

            var refusal = VCardDeckValidator.Validate(VCardFormat.Standard, cards);
            if (refusal is not null)
            {
                throw new InvalidOperationException(
                    $"Deck '{deckId}' is not legal for the standard format: {refusal}");
            }

            _decks[deckId] = ids;

            foreach (var card in cards)
                _definitions[card.Id] = ToDefinition(card);
        }
    }

    /// <summary>Builds the pool this module ships: the catalogue plus both starter decks.</summary>
    public static VCardPool Load() => new(VCardCatalog.Load(), VCardStarterDecks.Decks());

    /// <inheritdoc />
    public IReadOnlyCollection<string> DeckIds => _decks.Keys.Order(StringComparer.Ordinal).ToList();

    /// <inheritdoc />
    public IReadOnlyList<string> GetDeckById(string deckId)
    {
        ArgumentNullException.ThrowIfNull(deckId);

        // Throws rather than returning an empty list: an empty deck starts a match in which nobody
        // holds a card and no rule is broken, which reads as a rules bug instead of a wrong id.
        return _decks.TryGetValue(deckId, out var deck)
            ? deck
            : throw new KeyNotFoundException(
                $"The pool offers no deck '{deckId}'. Known decks: {string.Join(", ", DeckIds)}.");
    }

    /// <inheritdoc />
    public IReadOnlyCollection<CardDefinition> Definitions => _definitions.Values;

    /// <summary>
    /// Projects one catalogue card into the engine's card model.
    /// </summary>
    /// <remarks>
    /// The mapping lives in <see cref="VCardDefinitions"/> because the rules module needs the same
    /// projection for every card a deck may contain, and two copies of it would drift.
    /// </remarks>
    private CardDefinition ToDefinition(VCardCard card) =>
        VCardDefinitions.ToDefinition(card, _catalogue.DataVersion);
}
