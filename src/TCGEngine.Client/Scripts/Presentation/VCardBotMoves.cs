// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>What a bot did with a card, in the words the table uses for it.</summary>
public enum VCardBotVerb { Plays, Attaches, Evolves }

/// <summary>The card a bot just put on the table, with whose it is and what was done with it.</summary>
public sealed record VCardBotMove(CardView Card, VCardBotVerb Verb, string Player);

/// <summary>
/// Reads out of two received views which card another seat has just played, attached or evolved. Pure, and only from what the
/// viewer is told: a card counts when it is new in a place the table shows face up, so nothing hidden is named.
/// </summary>
public static class VCardBotMoves
{
    /// <summary>The card a seat other than the viewer put on the table between the two views, the last of them when several; null when none.</summary>
    public static VCardBotMove? Between(PlayerView? before, PlayerView now)
    {
        if (before is null || before.Viewer != now.Viewer || now.Outcome is not null || now.TurnNumber < before.TurnNumber) return null;
        var seen = before.Zones.SelectMany(zone => zone.Cards).Where(card => card.Revealed).Select(card => card.Id).ToHashSet();
        VCardBotMove? found = null;
        foreach (var player in now.Players.Where(player => player.Id != now.Viewer))
        {
            var was = before.Players.FirstOrDefault(entry => entry.Id == player.Id);
            var handDropped = was is not null && player.HandSize < was.HandSize;
            foreach (var zone in now.Zones.Where(zone => zone.Zone.Owner == player.Id && Counts(zone.Zone.Kind, handDropped)))
                foreach (var reference in zone.Cards)
                {
                    if (!reference.Revealed || seen.Contains(reference.Id)) continue;
                    if (now.AllKnownCards.FirstOrDefault(card => card.Id == reference.Id) is not { } card) continue;
                    var verb = zone.Zone.Kind == ZoneKind.AttachedSupport ? VCardBotVerb.Attaches
                        : VCardUnder.CountUnder(now, zone.Zone) > VCardUnder.CountUnder(before, zone.Zone) ? VCardBotVerb.Evolves : VCardBotVerb.Plays;
                    found = new VCardBotMove(card, verb, player.DisplayName);
                }
        }
        return found;
    }

    /// <summary>Where a new face-up card is a card played: the places of the table, and the discard pile only when the hand gave a card.</summary>
    private static bool Counts(ZoneKind kind, bool handDropped) => kind switch
    {
        ZoneKind.ActiveSpot or ZoneKind.Backstage or ZoneKind.MascotSlot or ZoneKind.WorldZone or ZoneKind.AttachedSupport => true,
        ZoneKind.Graveyard => handDropped,
        _ => false,
    };
}
