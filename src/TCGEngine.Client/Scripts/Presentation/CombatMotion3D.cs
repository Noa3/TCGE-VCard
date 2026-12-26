// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>Short, bounded card gestures for observed relationships, never hit/damage simulation.</summary>
public partial class CombatMotion3D : Node
{
    private sealed class Gesture
    {
        public required CardActor3D Actor;
        public required TableLink Link;
        public required CombatMotionStyle Style;
        public float Age;
    }
    private readonly List<Gesture> _active = new();
    private Func<TableEndpoint, Vector3?>? _resolve;
    private int _quality = 1;
    private bool _reduced;
    public int ActiveCount => _active.Count;
    public int TotalStarted { get; private set; }
    public int Limit => _reduced || _quality == 0 ? 0 : _quality == 1 ? 6 : 10;
    public event Action? PosesChanged;

    private static bool CanAnimate(CardActor3D actor) => IsInstanceValid(actor)
        && !actor.IsQueuedForDeletion() && actor.IsInsideTree() && actor.IsVisibleInTree()
        && actor.IsRevealed && actor.PresentedCard is not null;

    public override void _Ready() => SetProcess(false);

    public void SetPreferences(int quality, bool reduced)
    {
        _quality = Math.Clamp(quality, 0, 2); _reduced = reduced;
        while (_active.Count > Limit) Stop(_active.Count - 1);
        SetProcess(_active.Count > 0); PosesChanged?.Invoke();
    }

    public void Apply(PublicPresentationDelta delta,
        IReadOnlyDictionary<CardInstanceId, CardActor3D> actors, MatchPresentationProfile profile,
        Func<TableEndpoint, Vector3?> resolve)
    {
        var current = delta.VisibleCombat;
        _resolve = resolve;
        if (delta.IsBaseline) Clear();
        bool Public(TableEndpoint endpoint) => endpoint.Card is not { } card ||
            actors.TryGetValue(card, out var a) && CanAnimate(a);
        for (var i = _active.Count - 1; i >= 0; i--)
        {
            var g = _active[i];
            if (!CanAnimate(g.Actor) || !actors.TryGetValue(g.Actor.CardId, out var actor) || actor != g.Actor ||
                !current.Contains(g.Link) || !Public(g.Link.From) || !Public(g.Link.To)) Stop(i);
        }
        if (Limit > 0 && !delta.IsBaseline)
            foreach (var link in delta.StartedCombat.OrderByDescending(l => l.Kind).DistinctBy(l => l.From))
            {
                if (link.State != TableLinkState.Confirmed || link.Kind == TableLinkKind.Target || !current.Contains(link) ||
                    !Public(link.From) || !Public(link.To) || link.From.Card is not { } id ||
                    !actors.TryGetValue(id, out var actor) || resolve(link.To) is null) continue;
                var existing = _active.FindIndex(g => g.Actor == actor);
                if (existing >= 0) Stop(existing);
                // No backlog: late replay after combat ended would tell a false visual story.
                if (_active.Count >= Limit) break;
                _active.Add(new Gesture { Actor = actor, Link = link, Style = profile.CombatMotion }); TotalStarted++;
            }
        SetProcess(_active.Count > 0); PosesChanged?.Invoke();
    }

    public override void _Process(double delta)
    {
        for (var i = _active.Count - 1; i >= 0; i--)
        {
            var g = _active[i]; g.Age += (float)delta;
            if (!CanAnimate(g.Actor) ||
                g.Age >= g.Style.Duration || _resolve?.Invoke(g.Link.To) is not { } target)
            { Stop(i); continue; }
            var direction = target - g.Actor.GlobalPosition; direction.Y = 0;
            if (direction.LengthSquared() < .0001f) { Stop(i); continue; }
            // Recompute in the current card basis: tapped yaw and board interpolation remain
            // root-owned, while the cosmetic gesture always aims toward the published target.
            direction = (g.Actor.GlobalBasis.Inverse() * direction).Normalized();
            var t = g.Age / g.Style.Duration;
            float Ease(float x) => g.Style.Crisp ? Mathf.Clamp(x, 0, 1) : Mathf.SmoothStep(0, 1, x);
            var envelope = t < .24f ? Ease(t / .24f) : t < .52f ? 1 : 1 - Ease((t - .52f) / .48f);
            var block = g.Link.Kind == TableLinkKind.Block;
            var advance = block ? g.Style.Advance * .58f * envelope :
                t < .2f ? -.07f * Ease(t / .2f) : t < .5f ? Mathf.Lerp(-.07f, g.Style.Advance, Ease((t - .2f) / .3f)) :
                g.Style.Advance * (1 - Ease((t - .5f) / .5f));
            var lift = g.Style.Lift * envelope * (block ? .7f : 1);
            var tilt = Mathf.DegToRad(g.Style.TiltDegrees) * envelope * (block ? -.7f : 1);
            g.Actor.SetCombatPose(new Transform3D(new Basis(Vector3.Up.Cross(direction).Normalized(), tilt), direction * advance + Vector3.Up * lift));
        }
        SetProcess(_active.Count > 0);
        // Refresh projected targets after this frame's root and cosmetic transforms, not one frame late.
        PosesChanged?.Invoke();
    }

    private void Stop(int index)
    {
        var actor = _active[index].Actor;
        if (IsInstanceValid(actor)) actor.SetCombatPose(Transform3D.Identity);
        _active.RemoveAt(index);
    }
    public void Clear()
    {
        for (var i = _active.Count - 1; i >= 0; i--) Stop(i);
        SetProcess(false); PosesChanged?.Invoke();
    }
    public override void _ExitTree()
    {
        PosesChanged = null; _resolve = null;
        Clear();
    }
}
