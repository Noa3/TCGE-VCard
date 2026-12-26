// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Text.Json;
using TCGEngine.Client.Localization;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

// Public, recipient-owned grants only. A source card in hand, play or the graveyard is not a grant.
internal static class PlayerMonuments
{
    internal sealed record Mark(string Id, string Motif, string Name, int Count);
    private static readonly Lazy<Dictionary<string,(string Name,string Motif)>> Catalogue = new(LoadCatalogue);

    private static Dictionary<string,(string Name,string Motif)> LoadCatalogue()
    {
        // Embedded by the game that grants emblems; an edition without that game has no catalogue and no emblem.
        using var stream = typeof(PlayerMonuments).Assembly.GetManifestResourceStream("TCGEngine.Client.EmblemCatalogue.json");
        if (stream is null) return new(StringComparer.Ordinal);
        using var document = JsonDocument.Parse(stream);
        return document.RootElement.EnumerateArray().ToDictionary(e => e.GetProperty("id").GetString()!,
            e => (e.GetProperty("name").GetString()!, e.GetProperty("motif").GetString()!), StringComparer.Ordinal);
    }

    internal static Mark[] Read(PlayerViewEntry p, bool includeOffices = true)
    {
        return [];
    }

    internal static string Offices(IReadOnlyList<Mark> marks)
    {
        return "";
    }
    internal static string Tooltip(IEnumerable<Mark> marks) =>
        "";

}
