// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;
using TCGEngine.Server;

namespace TCGEngine.Client.Model;

public sealed partial class ClientModel
{
    public bool SupportsCardBacks { get; private set; }

    /// <summary>Whether the server lets a lone person set its bots' pace (<see cref="WelcomeMessage.SupportsBotSpeed"/>).</summary>
    public bool SupportsBotSpeed { get; private set; }
    public IReadOnlyDictionary<PlayerId, CardBackView> CardBacks { get; private set; } = new Dictionary<PlayerId, CardBackView>();

    public bool Apply(CardBacksMessage message)
    {
        if (!SupportsCardBacks || !IsInRoom || message.LobbyId != Room.LobbyId) return false;
        if (message.Backs is null || message.Backs.Count > CardBackSnapshotPolicy.MaximumPlayers
            || message.Backs.Any(b => !CardBackSnapshotPolicy.IsValid(b))
            || message.Backs.Select(b => b.Player).Distinct().Count() != message.Backs.Count)
        {
            LastError = "card_back.invalid_from_server";
            return false;
        }
        CardBacks = message.Backs.ToDictionary(b => b.Player, b =>
            CardBacks.TryGetValue(b.Player, out var old) && old.Hash == b.Hash
                ? old : b with { Rgb = b.Rgb.ToArray() });
        return true;
    }

    private void ClearCardBacks() => CardBacks = new Dictionary<PlayerId, CardBackView>();
}
