// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;
using TCGEngine.Games.VCard;

namespace TCGEngine.Client.Presentation;

/// <summary>What one spot shows of its statuses: how much Burn and how much Fracture lies on it.</summary>
/// <param name="Turned">The card on the spot lies turned sideways: the flames follow its edge.</param>
public readonly record struct StatusSign(int Burn, int Fracture, bool Turned = false)
{
    public bool Any => Burn > 0 || Fracture > 0;
}

/// <summary>A status that came onto a spot or left it between two views.</summary>
/// <param name="Applied">True when it came (a flare, cracks opening), false when it went (smoke, cracks closing).</param>
public readonly record struct StatusMoment(ZoneId Spot, string Token, bool Applied);

/// <summary>
/// Reads the spot statuses the VCard stage shows round its cards from the seats' public resources
/// (<see cref="VCardEffectPresentation.SpotStatuses"/>), and which of them came or went between two views.
/// </summary>
/// <remarks>
/// Pure (no Godot types). Only the public resources are read, so nothing hidden is told. A first view, a view of another
/// viewer (a seat swap, a replay), a view that ends the match and the first after an ended one bring no moment: the signs then simply stand.
/// </remarks>
public static class StageStatusSigns
{
    /// <summary>Every spot with a status in <paramref name="view"/>.</summary>
    public static IReadOnlyDictionary<ZoneId, StatusSign> Of(PlayerView view)
    {
        var signs = new Dictionary<ZoneId, StatusSign>();
        foreach (var player in view.Players)
            foreach (var status in VCardEffectPresentation.SpotStatuses(player.Id, player.Resources))
            {
                var sign = signs.GetValueOrDefault(status.Spot);
                signs[status.Spot] = status.Token == VCardTokens.Burn ? sign with { Burn = sign.Burn + status.Amount }
                    : status.Token == VCardTokens.Fracture ? sign with { Fracture = sign.Fracture + status.Amount } : sign;
            }
        foreach (var spot in signs.Where(pair => !pair.Value.Any).Select(pair => pair.Key).ToArray()) signs.Remove(spot);
        foreach (var zone in view.Zones)
            if (signs.TryGetValue(zone.Zone, out var sign) && zone.Cards.FirstOrDefault() is { IsTapped: true })
                signs[zone.Zone] = sign with { Turned = true };
        return signs;
    }

    /// <summary>The statuses that came onto a spot or left it from <paramref name="before"/> to <paramref name="now"/>.</summary>
    public static IReadOnlyList<StatusMoment> Moments(PlayerView? before, PlayerView now)
    {
        if (before is null || before.Viewer != now.Viewer || now.Outcome is not null || before.Outcome is not null) return Array.Empty<StatusMoment>();
        var was = Of(before); var signs = Of(now);
        var moments = new List<StatusMoment>();
        foreach (var spot in was.Keys.Union(signs.Keys).OrderBy(spot => spot.Owner?.Value ?? -1).ThenBy(spot => spot.Kind).ThenBy(spot => spot.Slot))
        {
            var from = was.GetValueOrDefault(spot); var to = signs.GetValueOrDefault(spot);
            if (from.Burn == 0 && to.Burn > 0) moments.Add(new(spot, VCardTokens.Burn, true));
            if (from.Burn > 0 && to.Burn == 0) moments.Add(new(spot, VCardTokens.Burn, false));
            if (from.Fracture == 0 && to.Fracture > 0) moments.Add(new(spot, VCardTokens.Fracture, true));
            if (from.Fracture > 0 && to.Fracture == 0) moments.Add(new(spot, VCardTokens.Fracture, false));
        }
        return moments;
    }

    /// <summary>How hot a Burn of <paramref name="amount"/> looks: 1 for one, rising more slowly after it, never past 2.</summary>
    public static float Heat(int amount) => amount <= 0 ? 0 : MathF.Min(2, 1 + .35f * (amount - 1));
}
