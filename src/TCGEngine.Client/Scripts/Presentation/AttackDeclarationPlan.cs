// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// A snapshot-bound draft of which creatures attack, made only from received single-attacker offers.
/// </summary>
/// <remarks>
/// <para>
/// The rules module offers each legal attacker on its own, plus "everything", because the full set of
/// combinations is exponential. A player who wants two of three creatures to attack therefore has no
/// received offer to pick. This draft collects the single offers the player clicked and sends them as
/// one declaration, exactly like <see cref="BlockDeclarationPlan"/> does for blocks.
/// </para>
/// <para>
/// <b>Intent, not authority.</b> Each member has to be a current received offer for one creature and
/// the same defender. The combined declaration is validated by the server again as a whole; a
/// received offer with exactly this set is preferred so the common cases stay unmodified offers.
/// </para>
/// <para>
/// <b>A target per creature (CR 802.3, 805.10b).</b> Where the received offers let the same creatures attack several
/// players at once (<see cref="OffersSeveralDefenders"/>: the attack multiple players option of a table of three or
/// more, or a team's combined attack), a draft made with <c>perCreatureTargets</c> keeps each creature's own offer -
/// an opponent, or an attackable permanent an opponent controls - and sends one declaration that names the player each creature
/// attacks (<see cref="DeclareAttackersAction.AttackedPlayers"/>) and the permanents
/// (<see cref="DeclareAttackersAction.AttackedPermanents"/>). Aimed at one player it stays the ordinary declaration.
/// </para>
/// </remarks>
public sealed class AttackDeclarationPlan
{
    private readonly PlayerView _view;
    private readonly List<LegalAction> _choices = new();

    public AttackDeclarationPlan(PlayerView view, bool perCreatureTargets = false)
    {
        _view = view;
        PerCreatureTargets = perCreatureTargets;
    }

    /// <summary>Whether the creatures of this draft may attack different players (see the class remarks).</summary>
    public bool PerCreatureTargets { get; }

    public IReadOnlyList<LegalAction> Choices => _choices;
    public int Count => _choices.Count;
    public PlayerId Defender => _choices.Count == 0 ? PlayerId.None
        : PerCreatureTargets ? TargetOf((DeclareAttackersAction)_choices[0].Action).Player : ((DeclareAttackersAction)_choices[0].Action).Defender;
    public IEnumerable<CardInstanceId> Attackers => _choices.Select(choice => ((DeclareAttackersAction)choice.Action).Attackers[0]);

    /// <summary>The different players this draft attacks (an attacked permanent counts for its controller).</summary>
    public int DefenderCount => _choices.Select(choice => TargetOf((DeclareAttackersAction)choice.Action).Player).Distinct().Count();

    public bool IsCurrent(PlayerView view) => ReferenceEquals(view, _view) && view.Viewer.IsValid
        && view.Outcome is null && view.PendingDecisions.Count == 0;

    public bool Contains(CardInstanceId attacker) => Attackers.Contains(attacker);

    /// <summary>
    /// A received offer for exactly one creature, with nothing the draft would have to re-decide.
    /// </summary>
    /// <remarks>
    /// A single offer that already carries a payment or a band is a complete answer of its own; adding
    /// creatures to it would silently change what the player agreed to pay. For the same reason nothing is
    /// draft material while any received attack of this player carries a payment: attacking then costs
    /// something, and a combined declaration without a chosen payment would leave it to the rules how the
    /// sum is paid. The received declarations stay selectable as they are.
    /// </remarks>
    public static bool IsSingle(PlayerView view, LegalAction offer) =>
        offer.Action is DeclareAttackersAction { Attackers.Count: 1, AttackBands: null, ChosenPayment.Count: 0 } attack
        && attack.Player == view.Viewer && attack.Attackers[0].IsValid
        && view.LegalActions.Count(current => ReferenceEquals(current, offer)) == 1
        && !view.LegalActions.Any(other => other.Action is DeclareAttackersAction { ChosenPayment.Count: > 0 } paid
            && paid.Player == view.Viewer);

    /// <summary>
    /// The player a single-attacker declaration attacks and the permanent it attacks, if any: the player it names for
    /// its creature, else its defender.
    /// </summary>
    public static (PlayerId Player, CardInstanceId? Walker) TargetOf(DeclareAttackersAction attack)
    {
        var attacker = attack.Attackers.Count > 0 ? attack.Attackers[0] : default;
        return TargetOf(attack, attacker);
    }

    private static (PlayerId Player, CardInstanceId? Walker) TargetOf(DeclareAttackersAction attack, CardInstanceId attacker)
    {
        var player = attack.AttackedPlayers?.FirstOrDefault(entry => entry is not null && entry.Attacker == attacker)?.Player ?? attack.Defender;
        var walker = attack.AttackedPermanents?.FirstOrDefault(entry => entry is not null && entry.Attacker == attacker)?.Permanent;
        return (player, walker);
    }

    /// <summary>
    /// Whether the viewer's received single attacks name more than one defending player at a table of three or more: the
    /// rules then let each creature attack a player of its own in one declaration (CR 802.3; a team's attack, CR 805.10b).
    /// </summary>
    public static bool OffersSeveralDefenders(PlayerView view) =>
        view.Players.Count > 2
        && view.LegalActions.Where(offer => IsSingle(view, offer))
            .Select(offer => TargetOf((DeclareAttackersAction)offer.Action).Player).Where(player => player.IsValid).Distinct().Skip(1).Any();

    /// <summary>Where this creature attacks in the draft: its player and permanent, or null when it does not attack.</summary>
    public (PlayerId Player, CardInstanceId? Walker)? TargetFor(CardInstanceId attacker)
    {
        foreach (var choice in _choices)
            if (((DeclareAttackersAction)choice.Action).Attackers[0] == attacker) return TargetOf((DeclareAttackersAction)choice.Action);
        return null;
    }

    public bool CanToggle(PlayerView view, LegalAction single)
    {
        if (!IsCurrent(view) || !IsSingle(view, single)) return false;
        var attack = (DeclareAttackersAction)single.Action;
        if (_choices.Any(choice => ReferenceEquals(choice, single))) return true;
        if (Contains(attack.Attackers[0])) return false;
        // One declaration names one defender, unless each creature may attack a player of its own (CR 802.3).
        return PerCreatureTargets || _choices.Count == 0 || attack.Defender == Defender;
    }

    /// <summary>Adds the creature, or takes it back out when it is already attacking.</summary>
    public bool Toggle(PlayerView view, LegalAction single)
    {
        if (!CanToggle(view, single)) return false;
        var index = _choices.FindIndex(choice => ReferenceEquals(choice, single));
        if (index >= 0) _choices.RemoveAt(index);
        else _choices.Add(single);
        return true;
    }

    public bool Remove(PlayerView view, CardInstanceId attacker)
    {
        if (!IsCurrent(view)) return false;
        return _choices.RemoveAll(choice => ((DeclareAttackersAction)choice.Action).Attackers[0] == attacker) > 0;
    }

    /// <summary>
    /// The declaration to send: a received offer when one says exactly this, otherwise the combination.
    /// </summary>
    /// <param name="exact">The unmodified received offer, when the draft equals one.</param>
    public bool TryBuild(PlayerView view, out DeclareAttackersAction? declaration, out LegalAction? exact)
    {
        declaration = null; exact = null;
        if (!IsCurrent(view) || _choices.Count == 0) return false;
        if (_choices.Any(choice => !IsSingle(view, choice))) return false;
        if (PerCreatureTargets) return TryBuildPerCreature(view, out declaration, out exact);
        var defender = Defender;
        var chosen = Attackers.ToHashSet();
        if (chosen.Count != _choices.Count
            || _choices.Any(choice => ((DeclareAttackersAction)choice.Action).Defender != defender)) return false;
        foreach (var offer in view.LegalActions)
        {
            if (offer.Action is not DeclareAttackersAction { AttackBands: null, ChosenPayment.Count: 0 } received
                || received.Player != view.Viewer || received.Defender != defender
                || received.Attackers.Count != chosen.Count || !chosen.SetEquals(received.Attackers)) continue;
            exact = offer; declaration = received;
            return true;
        }
        // Keep the server's own order, so the same draft always produces the same declaration.
        var ordered = view.LegalActions.Where(offer => _choices.Any(choice => ReferenceEquals(choice, offer)))
            .Select(offer => ((DeclareAttackersAction)offer.Action).Attackers[0]).ToArray();
        // This is intent only. The server must validate the entire declaration again at submission.
        declaration = new DeclareAttackersAction { Player = view.Viewer, Defender = defender, Attackers = ordered };
        return true;
    }

    /// <summary>
    /// CR 802.3: each creature with the player (and permanent) of its own offer. A received declaration that says
    /// exactly this is sent unchanged; aimed at one player the combination is the ordinary declaration with that defender.
    /// </summary>
    private bool TryBuildPerCreature(PlayerView view, out DeclareAttackersAction? declaration, out LegalAction? exact)
    {
        declaration = null; exact = null;
        var targets = new Dictionary<CardInstanceId, (PlayerId Player, CardInstanceId? Walker)>();
        foreach (var choice in _choices)
        {
            var single = (DeclareAttackersAction)choice.Action;
            if (!targets.TryAdd(single.Attackers[0], TargetOf(single)) || !targets[single.Attackers[0]].Player.IsValid) return false;
        }
        foreach (var offer in view.LegalActions)
        {
            if (offer.Action is not DeclareAttackersAction { AttackBands: null, ChosenPayment.Count: 0 } received
                || received.Player != view.Viewer || received.Attackers.Count != targets.Count
                || !received.Attackers.All(targets.ContainsKey)
                || received.Attackers.Any(attacker => TargetOf(received, attacker) != targets[attacker])) continue;
            exact = offer; declaration = received;
            return true;
        }
        // Keep the server's own order, so the same draft always produces the same declaration.
        var ordered = view.LegalActions.Where(offer => _choices.Any(choice => ReferenceEquals(choice, offer)))
            .Select(offer => ((DeclareAttackersAction)offer.Action).Attackers[0]).ToArray();
        var walkers = ordered.Where(attacker => targets[attacker].Walker.HasValue)
            .Select(attacker => new AttackedPermanent(attacker, targets[attacker].Walker!.Value)).ToArray();
        var players = ordered.Select(attacker => targets[attacker].Player).Distinct().ToArray();
        // This is intent only. The server must validate the entire declaration again at submission.
        declaration = players.Length == 1
            ? new DeclareAttackersAction
            {
                Player = view.Viewer, Defender = players[0], Attackers = ordered, AttackedPermanents = walkers.Length == 0 ? null : walkers,
            }
            : new DeclareAttackersAction
            {
                Player = view.Viewer, Attackers = ordered,
                AttackedPlayers = ordered.Select(attacker => new AttackedPlayer(attacker, targets[attacker].Player)).ToArray(),
                AttackedPermanents = walkers.Length == 0 ? null : walkers,
            };
        return true;
    }
}
