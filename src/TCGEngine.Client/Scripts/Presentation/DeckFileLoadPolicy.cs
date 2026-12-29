// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>Prepares a replacement without changing the editor's current deck.</summary>
public static class DeckFileLoadPolicy
{
    public static DeckBuilder Read(IDeckSource source, string text)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(text);
        var parsed = DeckList.ParseText(text);
        var lines = text.Split('\n').Select(line => line.Trim()).ToArray();
        if (parsed.Warnings.Count > 0)
            throw new InvalidDataException(string.Join("; ", parsed.Warnings));
        if (lines.Any(line => line.StartsWith("SIDEBOARD:", StringComparison.OrdinalIgnoreCase)))
            throw new InvalidDataException("Sideboard sections cannot be preserved by this editor.");
        if (lines.Any(line => line.StartsWith("FORMAT:", StringComparison.OrdinalIgnoreCase))
            && !parsed.Format.Equals(source.FormatName, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException($"Deck format '{parsed.Format}' does not match editor format '{source.FormatName}'.");


        var replacement = new DeckBuilder(source) { Name = parsed.Name };
        DeckBuilder.LoadInto(replacement, parsed);
        if (replacement.Unresolved.Count > 0)
            throw new InvalidDataException("Unknown cards: " + string.Join(", ", replacement.Unresolved));
        if (parsed.Leader is not null && replacement.Leader is null)
            throw new InvalidDataException($"Leader '{parsed.Leader}' could not be loaded in this format.");
        // LoadInto keeps a refused Signature Spell as an import problem (reported above as an unknown card).
        if (parsed.SignatureSpell is not null && replacement.SignatureSpell is null)
            throw new InvalidDataException($"Signature Spell '{parsed.SignatureSpell}' could not be loaded in this format.");

        // Illegal but representable quantities are editable drafts, not lossy imports.
        // Independently verify that the complete requested quantities survived before UI replacement.
        // Name-only imports need neither a printing index nor the generic-source id index.
        DeckPrintingLookup? printings = null;
        Dictionary<string, CardDefinition>? byId = null;
        var expected = parsed.Cards.GroupBy(entry => (entry.SetCode is not null || entry.CollectorNumber is not null
                ? (printings ??= new DeckPrintingLookup(source.All, source.SetNamesFor)).FindOrStandIn(entry.Name, entry.SetCode, entry.CollectorNumber, source.StandInFor, out _)!
                // Mirror DeckBuilder's game-specific resolution, rather than overriding a game's printing choice with a colliding starter ID.
                : (byId ??= replacement.CardNames()).GetValueOrDefault(entry.Name) ?? source.Find(entry.Name)!).Id, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.Sum(entry => (long)entry.Count), StringComparer.OrdinalIgnoreCase);
        if (replacement.Leader is { } leader)
            expected[leader.Id] = Math.Max(1L, expected.GetValueOrDefault(leader.Id));
        if (replacement.SignatureSpell is { } signatureSpell)
            expected[signatureSpell.Id] = Math.Max(1L, expected.GetValueOrDefault(signatureSpell.Id));
        if (expected.Values.Sum() > int.MaxValue)
            throw new InvalidDataException("Deck quantity exceeds the supported total card count.");
        foreach (var (id, count) in expected)
            if (replacement.CountOf(id) != count)
                throw new InvalidDataException($"Card '{source.Find(id)?.Name ?? id}' requested {count} copies, but only {replacement.CountOf(id)} could be loaded.");
        return replacement;
    }
}
