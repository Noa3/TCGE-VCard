// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

namespace TCGEngine.Client.Model;

public sealed partial class ClientModel
{
    private Dictionary<string, string> _deckNames = new(StringComparer.Ordinal);

    public void ApplyDeckNames(IReadOnlyDictionary<string, string>? names)
    {
        var offered = AvailableDecks.ToHashSet(StringComparer.Ordinal);
        // Labels cannot introduce offers or change selection identities. Invalid metadata falls back to ids.
        _deckNames = names is null ? new(StringComparer.Ordinal) : names
            .Where(pair => offered.Contains(pair.Key) && !string.IsNullOrWhiteSpace(pair.Value)
                && pair.Value.Length <= 64 && !pair.Value.Any(char.IsControl))
            .ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal);
    }

    public string DeckDisplayName(string deckId) => AvailableDecks.Contains(deckId, StringComparer.Ordinal)
        && _deckNames.TryGetValue(deckId, out var name) ? name : deckId;
}
