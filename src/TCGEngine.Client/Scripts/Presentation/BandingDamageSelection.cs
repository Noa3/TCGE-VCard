// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>Edits only the amounts of a current, explicitly bound single-source banding offer.</summary>
internal sealed class BandingDamageSelection
{
    private readonly PlayerView _view;
    private readonly LegalAction _offer;
    private readonly AssignCombatDamageAction _damage;
    private readonly IReadOnlyList<CardInstanceId> _recipients;
    private readonly PlayerId _spillRecipient;
    private readonly int[] _amounts;

    private BandingDamageSelection(PlayerView view, LegalAction offer, AssignCombatDamageAction damage,
        IReadOnlyList<CardInstanceId> recipients, int total, PlayerId spillRecipient)
    {
        _view = view; _offer = offer; _damage = damage;
        _recipients = recipients; Total = total; _spillRecipient = spillRecipient;
        _amounts = spillRecipient.IsValid ? [.. damage.DamageToBlockers, damage.DamageToPlayer] : damage.DamageToBlockers.ToArray();
    }

    public int Total { get; }
    public long Assigned => _amounts.Sum(amount => (long)amount);
    public int Count => _amounts.Length;
    public int Amount(int index) => _amounts[index];
    public string Source(Func<string, object[], string> text) => CreatureLabel(_view, _damage.Attacker, text);
    public string Recipient(int index, Func<string, object[], string> text) => index < _recipients.Count
        ? CreatureLabel(_view, _recipients[index], text) : PlayerLabel(_view, _spillRecipient, text);

    public void SetAmount(int index, int amount)
    {
        if (amount >= 0 && amount <= Total) _amounts[index] = amount;
    }

    public static BandingDamageSelection? FromOffer(PlayerView view, LegalAction offer)
    {
        if (offer.Action is not AssignCombatDamageAction damage || !IsAuthorized(view, offer)
            || !TryRead(damage, out var recipients, out var total)) return null;
        // A positive trample preset binds the defending seat. Do not infer trample or its lethal threshold
        // from displayed power/toughness. When the defender can take no excess alone, omit that row.
        var spillSeats = view.LegalActions.Select(entry => entry.Action).OfType<AssignCombatDamageAction>()
            .Where(candidate => damage.DefensiveBanding is { } binding && candidate.DefensiveBanding is { } same
                && candidate.Player == damage.Player && candidate.Attacker == damage.Attacker && candidate.DamageToPlayer > 0
                && same.AssignmentTime == binding.AssignmentTime && same.Blockers.SequenceEqual(recipients)
                && TryRead(candidate, out _, out var candidateTotal) && candidateTotal == total
                && view.Players.Any(seat => seat.Id == candidate.Defender && !seat.HasLost))
            .Select(candidate => candidate.Defender).Distinct().Take(2).ToArray();
        if (spillSeats.Length > 1 || damage.DamageToPlayer > 0 && spillSeats.Length != 1) return null;
        return new(view, offer, damage, recipients, total, spillSeats.Length == 1 ? spillSeats[0] : PlayerId.None);
    }

    public bool IsCurrent(PlayerView view, LegalAction? offered) => ReferenceEquals(view, _view) && ReferenceEquals(offered, _offer)
        && IsAuthorized(view, _offer);

    public bool TryBuild(PlayerView view, LegalAction? offered, out AssignCombatDamageAction? action)
    {
        action = null;
        if (!IsCurrent(view, offered) || Assigned != Total) return false;
        var amounts = _amounts.AsSpan(0, _recipients.Count);
        var spill = _spillRecipient.IsValid ? _amounts[^1] : 0;
        action = spill == _damage.DamageToPlayer && amounts.SequenceEqual(_damage.DamageToBlockers.ToArray())
            ? _damage
            : _damage with { DamageToBlockers = amounts.ToArray(), DamageToPlayer = spill, Defender = spill > 0 ? _spillRecipient : PlayerId.None };
        return true;
    }

    public static string? OfferLabel(LegalAction offer, PlayerView view, Func<string, object[], string> text)
    {
        if (offer.Action is not AssignCombatDamageAction damage || !IsAuthorized(view, offer)
            || !TryRead(damage, out var recipients, out _)) return null;
        var rows = recipients.Select((id, i) => $"{CreatureLabel(view, id, text)}: {damage.DamageToBlockers[i]}");
        if (damage.DamageToPlayer > 0) rows = rows.Append($"{PlayerLabel(view, damage.Defender, text)}: {damage.DamageToPlayer}");
        return CreatureLabel(view, damage.Attacker, text) + " · " + string.Join(" / ", rows);
    }

    internal static bool IsAuthorized(PlayerView view, LegalAction offer) => view.Viewer.IsValid
        && view is { Phase: "Combat", PhaseStep: "AssignDamage", Outcome: null, PendingDecisions.Count: 0, Stack.Count: 0 }
        && view.RequiredActionPlayer == view.Viewer && offer.Action.Player == view.Viewer
        && view.LegalActions.Any(current => ReferenceEquals(current, offer));

    private static bool TryRead(AssignCombatDamageAction damage, out IReadOnlyList<CardInstanceId> recipients, out int total)
    {
        recipients = [];
        total = 0;
        if (!damage.Attacker.IsValid || damage.DamageToPlayer < 0 || damage.DamageToBlockers is not { } amounts
            || amounts.Any(amount => amount < 0)) return false;
        if (damage is { BlockerRecipients: { Count: >= 2 } attackers, BlockerAssignmentTime: >= 0, DefensiveBanding: null,
            DamageToPlayer: 0, Defender.IsValid: false }) recipients = attackers;
        else if (damage is { BlockerRecipients: null, BlockerAssignmentTime: null,
            DefensiveBanding: { AssignmentTime: >= 0, Blockers: { Count: > 0 } blockers } }
            && (damage.DamageToPlayer > 0) == damage.Defender.IsValid) recipients = blockers;
        else return false;
        if (recipients.Count != amounts.Count || recipients.Any(id => !id.IsValid || id == damage.Attacker)
            || recipients.Distinct().Count() != recipients.Count) return false;
        var sum = amounts.Sum(amount => (long)amount) + damage.DamageToPlayer;
        if (sum is <= 0 or > int.MaxValue) return false;
        total = (int)sum;
        return true;
    }

    internal static string CreatureLabel(PlayerView view, CardInstanceId id, Func<string, object[], string> text)
    {
        var known = view.AllKnownCards.Where(card => card.Id == id).Take(2).ToArray();
        return known.Length == 1 && !string.IsNullOrWhiteSpace(known[0].Name) && CardDamageTracker.IsDisclosed(view, id)
            && view.Zones.Any(zone => zone.Zone.Kind == ZoneKind.Battlefield && zone.Cards.Any(card => card.Id == id))
            ? text("match.action.combat_entity", [known[0].Name, id.Value])
            : text("match.banding_damage.unknown_creature", [id.Value]);
    }

    internal static string PlayerLabel(PlayerView view, PlayerId id, Func<string, object[], string> text) =>
        view.Players.FirstOrDefault(seat => seat.Id == id) is { DisplayName.Length: > 0 } player
            ? text("match.action.combat_entity", [player.DisplayName, id.Value])
            : text("match.action.combat_unknown_defender", []);
}
