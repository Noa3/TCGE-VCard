// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

public enum MatchSoundKind { Arrival, Reveal, Stack, Attack, Block, CoinToss, CoinLand, CoinCrit, CoinMiss }
public readonly record struct MatchSoundCue(MatchSoundKind Kind, CardInstanceId? Card = null,
    StackItemId? Stack = null, TableLink? Link = null);

/// <summary>Coalesced public presentation cues, never inferred spell resolution or damage.</summary>
public static class MatchSoundCues
{
    /// <summary>The file name of a kind in a bank: <c>arrival</c>, <c>coin-toss</c> (a file may be dropped in without code).</summary>
    public static string FileName(MatchSoundKind kind) =>
        System.Text.RegularExpressions.Regex.Replace(kind.ToString(), "(?<=.)([A-Z])", "-$1").ToLowerInvariant();

    /// <summary>The coin's own sounds: a bank that has no file for one is not a fault.</summary>
    public static bool IsCoin(MatchSoundKind kind) => kind is >= MatchSoundKind.CoinToss and <= MatchSoundKind.CoinMiss;

    /// <summary>The sound that stands in while a kind's own file is missing, or null for silence.</summary>
    public static MatchSoundKind? Fallback(MatchSoundKind kind) => kind switch
    {
        MatchSoundKind.CoinLand => MatchSoundKind.Arrival,
        MatchSoundKind.CoinCrit => MatchSoundKind.Attack,
        _ => null,
    };

    public static IReadOnlyList<MatchSoundCue> Select(PublicPresentationDelta delta)
    {
        if (delta.IsBaseline) return Array.Empty<MatchSoundCue>();
        var cues = new List<MatchSoundCue>();
        foreach (var kind in new[] { TableLinkKind.Block, TableLinkKind.Attack })
        {
            var links = delta.StartedCombat.Where(l => l.Kind == kind && l.State == TableLinkState.Confirmed).Take(1).ToArray();
            if (links.Length > 0) cues.Add(new(kind == TableLinkKind.Block ? MatchSoundKind.Block : MatchSoundKind.Attack, Link:links[0]));
        }
        foreach (var kind in new[] { BoardCueKind.Arrival, BoardCueKind.Reveal })
        {
            var cards = delta.Cards.Where(c => c.Kind == kind).Take(1).ToArray();
            if (cards.Length > 0) cues.Add(new(kind == BoardCueKind.Arrival ? MatchSoundKind.Arrival : MatchSoundKind.Reveal, cards[0].Card));
        }
        if (delta.AddedStack.Count > 0) cues.Add(new(MatchSoundKind.Stack, Stack:delta.AddedStack[0]));
        return cues.Take(2).ToArray();
    }

    public static bool StillPublic(MatchSoundCue cue, PlayerView view)
    {
        if (view.Outcome is not null) return false;
        bool CardShown(CardInstanceId id)
        {
            return view.Zones.Any(zone => TableLayout.IsBoard(zone.Zone.Kind) && zone.Cards.Any(card => card.Id == id))
                && CardDamageTracker.IsDisclosed(view, id);
        }
        if (cue.Card is { } card && !CardShown(card)) return false;
        if (cue.Stack is { } stack && !view.Stack.Any(s => s.Id == stack)) return false;
        if (cue.Link is { } link && (!TableConnections.FromView(view).Contains(link) ||
            link.From.Card is { } from && !CardShown(from) || link.To.Card is { } to && !CardShown(to))) return false;
        return true;
    }
}
