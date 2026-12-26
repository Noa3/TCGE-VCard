// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

public partial class TabletopZones3D
{
    private sealed class PilePulse(Node3D pile, StandardMaterial3D material)
    {
        public readonly Node3D Pile = pile;
        public readonly StandardMaterial3D Material = material;
        public bool Active;
        public double Age;
    }
    private const double PilePulseDuration = .6;
    private readonly Dictionary<ZoneId, PilePulse> _pilePulses = new();
    private int _pilePulseLimit = 4;
    private bool _pilePulsesEnabled = true;
    public int ActivePulseCount => _pilePulses.Values.Count(pulse => pulse.Active);
    public int PulseMaterialCount => _pilePulses.Count;
    public int TotalPulseStarts { get; private set; }

    public void SetPulsePreferences(int quality, bool reduced)
    {
        _pilePulseLimit = quality >= 2 ? 8 : 4;
        _pilePulsesEnabled = quality > 0 && !reduced;
        if (!_pilePulsesEnabled) { ClearPilePulses(); return; }
        var retained = 0;
        foreach (var pulse in _pilePulses.Values)
            if (pulse.Active && ++retained > _pilePulseLimit) StopPilePulse(pulse);
        SetProcess(ActivePulseCount > 0);
    }

    public void ApplyPileEvents(PublicPresentationDelta changes)
    {
        if (changes.IsBaseline || !_pilePulsesEnabled || !IsInsideTree() || !IsVisibleInTree() || IsQueuedForDeletion())
        { ClearPilePulses(); return; }
        var disclosed = changes.DisclosedPublicPiles.ToHashSet();
        foreach (var (zone, pulse) in _pilePulses)
            if (pulse.Active && (!disclosed.Contains(zone) || !LivePile(pulse.Pile))) StopPilePulse(pulse);
        foreach (var zone in changes.PublicPileArrivals.Distinct())
        {
            if (zone.Kind is not (ZoneKind.Graveyard or ZoneKind.Exile or ZoneKind.CommandZone or ZoneKind.Banished)) continue;
            if (!disclosed.Contains(zone) || !_piles.TryGetValue(zone, out var pile) || !LivePile(pile)) continue;
            _pilePulses.TryGetValue(zone, out var pulse);
            if (pulse?.Active != true && ActivePulseCount >= _pilePulseLimit) continue;
            if (pulse is null)
            {
                var source = _materials[zone.Kind];
                // Every seat owns its animated rim; ordinary materials remain shared and immutable.
                var material = new StandardMaterial3D { AlbedoColor = source.AlbedoColor, Metallic = source.Metallic,
                    Roughness = source.Roughness, EmissionEnabled = true, Emission = source.Emission, EmissionEnergyMultiplier = .14f };
                foreach (var edge in pile.GetNode<Node3D>("Pad").GetChildren().OfType<MeshInstance3D>()) edge.MaterialOverride = material;
                _pilePulses[zone] = pulse = new PilePulse(pile, material);
            }
            pulse.Active = true; pulse.Age = 0; TotalPulseStarts++;
        }
        SetProcess(ActivePulseCount > 0);
    }

    private static bool LivePile(Node3D pile) => IsInstanceValid(pile) && !pile.IsQueuedForDeletion()
        && pile.IsInsideTree() && pile.IsVisibleInTree()
        && pile.GetNodeOrNull<CardActor3D>("Face") is { IsRevealed: true, PresentedCard: not null } face
        && !face.IsQueuedForDeletion() && face.IsVisibleInTree();

    private static void StopPilePulse(PilePulse pulse)
    {
        pulse.Active = false; pulse.Material.EmissionEnergyMultiplier = .14f;
    }

    public void ClearPilePulses()
    {
        foreach (var pulse in _pilePulses.Values) StopPilePulse(pulse);
        SetProcess(false);
    }

    private void ForgetPilePulse(ZoneId zone)
    {
        if (!_pilePulses.Remove(zone, out var pulse)) return;
        pulse.Material.Dispose();
        if (ActivePulseCount == 0) SetProcess(false);
    }

    public override void _Process(double delta)
    {
        if (!IsVisibleInTree() || IsQueuedForDeletion()) { ClearPilePulses(); return; }
        if (!double.IsFinite(delta) || delta <= 0) return;
        foreach (var pulse in _pilePulses.Values)
        {
            if (!pulse.Active) continue;
            pulse.Age += delta;
            if (!LivePile(pulse.Pile) || pulse.Age >= PilePulseDuration) { StopPilePulse(pulse); continue; }
            pulse.Material.EmissionEnergyMultiplier = .14f + .9f * (float)Math.Sin(Math.PI * pulse.Age / PilePulseDuration);
        }
        if (ActivePulseCount == 0) SetProcess(false);
    }
}
