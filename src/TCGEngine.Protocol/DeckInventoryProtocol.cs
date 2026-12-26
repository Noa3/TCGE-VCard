// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

namespace TCGEngine.Server;

/// <summary>Requests private offers over the already authenticated socket, without changing a deck.</summary>
public sealed record RefreshDeckInventoryMessage : ClientMessage
{
    public override string ToString() => Redact.Render(this);
    public string LobbyId { get; init; } = string.Empty;
}

public sealed record DeckInventoryMessage : ServerMessage
{
    public override string ToString() => Redact.Render(this);
    public string LobbyId { get; init; } = string.Empty;
    public string GameId { get; init; } = string.Empty;
    public string GameFormat { get; init; } = string.Empty;
    public IReadOnlyList<string> Decks { get; init; } = Array.Empty<string>();
    public IReadOnlyDictionary<string, string> DeckNames { get; init; } = new Dictionary<string, string>();
}
