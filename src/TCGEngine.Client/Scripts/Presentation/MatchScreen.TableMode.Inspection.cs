// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// What a scripted tour or a native check can observe of table mode. Read-only: it reports where the
/// clickable cards are and what they signal, which is exactly what a player already sees on screen.
/// </summary>
public partial class MatchScreen
{
    /// <summary>One entry per card with a clickable body: id, screen rect, zone and current light.</summary>
    /// <remarks>
    /// Keys: <c>id</c> (long), <c>rect</c> (Rect2 in this screen's coordinates), <c>hand</c> (bool),
    /// <c>light</c> (the <see cref="GlowState"/> as int), <c>name</c> (empty for an undisclosed card) and
    /// <c>finish</c> (the copy's <see cref="CardFinish"/>, empty for an ordinary or undisclosed one).
    /// </remarks>
    public Godot.Collections.Array<Godot.Collections.Dictionary> TableCardsOnScreen()
    {
        var result = new Godot.Collections.Array<Godot.Collections.Dictionary>();
        if (_view is null) return result;
        foreach (var id in AnchoredCards())
        {
            if (TableAnchor(id) is not { } rect) continue;
            var held = !_cards.ContainsKey(id);
            var known = _known.TryGetValue(id, out var card);
            result.Add(new Godot.Collections.Dictionary
            {
                ["id"] = id.Value, ["rect"] = rect, ["hand"] = held, ["light"] = (int)LightOf(id),
                ["name"] = known ? card!.Name : "", ["finish"] = known ? card!.Finish ?? "" : "",
            });
        }
        return result;
    }

    internal bool HandGlowDrawn => _hand.GlowDrawn;

    internal GlowState LightOf(CardInstanceId id)
    {
        if (!_cards.TryGetValue(id, out var actor)) return _hand.GlowOf(id);
        var face = actor.FaceSurface;
        return face.Selected ? GlowState.Selected : face.Targetable ? GlowState.Target
            : face.Playable ? GlowState.Actionable : GlowState.None;
    }

    /// <summary>True while the server waits for this viewer to answer a question.</summary>
    public bool DecisionPending => _view is { PendingDecisions.Count: > 0 };

    /// <summary>The captions of the round buttons that are open right now, in display order.</summary>
    public string[] ActionRingCaptions() => ActionRingItems.Select(item => item.Caption).ToArray();

    /// <summary>The kinds of the round buttons that are open right now, in display order.</summary>
    public string[] ActionRingKinds() => ActionRingItems.Select(item => item.Kind.ToString()).ToArray();
}
