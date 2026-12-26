// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

public readonly record struct CardDamageImpact(CardInstanceId Target, long Amount);

/// <summary>Consumes server telemetry once; no inference from life, damage totals, logs or attack flags.</summary>
public sealed class CardDamageTracker
{
    public bool IsBaseline { get; private set; }
    private string? _epoch;
    private PlayerId _viewer;
    private long _sequence;
    private Dictionary<CardInstanceId, CardDamageTotal> _totals = new();
    private bool _hasTotals;
    public IReadOnlyList<CardDamageImpact> Observe(PlayerView view,bool baseline=false)
    {
        var feed=view.CardDamage;
        if(feed is null) { IsBaseline=true; _epoch=null; _sequence=0; _totals.Clear(); _hasTotals=false; return Array.Empty<CardDamageImpact>(); }
        var hasTotals=feed.Totals is not null;
        var reset=baseline || _epoch!=feed.Epoch || _viewer!=view.Viewer || feed.Sequence<_sequence || view.Outcome is not null
            || (_epoch is not null && _hasTotals!=hasTotals);
        IsBaseline=reset;
        var previous=_sequence; _sequence=Math.Max(0,feed.Sequence); _epoch=feed.Epoch; _viewer=view.Viewer; _hasTotals=hasTotals;
        if(hasTotals)
        {
            var current=feed.Totals!.Where(total=>total is not null)
                .GroupBy(total=>total.Target).Where(group=>group.Count()==1).Select(group=>group.First())
                .Where(total=>total.FirstSequence>0 && total.Sequence>=total.FirstSequence
                    && total.Sequence<=_sequence && total.Amount>0).ToDictionary(total=>total.Target);
            var before=_totals; _totals=current;
            if(reset || string.IsNullOrEmpty(feed.Epoch))return Array.Empty<CardDamageImpact>();
            // Index disclosure once: token bursts must not perform a whole-board scan per target.
            var disclosed=DisclosedCards(view);
            return current.Values.Where(total=>total.Sequence>previous && disclosed.Contains(total.Target))
                .Select(total=>new CardDamageImpact(total.Target,
                    before.TryGetValue(total.Target,out var old) && old.FirstSequence==total.FirstSequence
                        ? total.Amount-old.Amount : total.Amount))
                .Where(impact=>impact.Amount>0).ToArray();
        }
        _totals.Clear();
        if(reset || string.IsNullOrEmpty(feed.Epoch))return Array.Empty<CardDamageImpact>();
        var fresh=(feed.Events??Array.Empty<CardDamageCue>()).TakeLast(32)
            .Where(c=>c is not null && c.Sequence>previous && c.Sequence<=_sequence && c.Amount>0)
            .GroupBy(c=>c.Sequence).Where(g=>g.Count()==1).Select(g=>g.First()).ToArray();
        if(fresh.Length==0)return Array.Empty<CardDamageImpact>();
        var legacyDisclosed=DisclosedCards(view);
        return fresh
            .Where(c=>legacyDisclosed.Contains(c.Target)).GroupBy(c=>c.Target)
            .Select(g=>new CardDamageImpact(g.Key,g.Sum(c=>(long)c.Amount))).ToArray();
    }
    /// <summary>Fresh snapshot-local authorization: all card disclosures agree and metadata is present.</summary>
    public static IReadOnlySet<CardInstanceId> DisclosedCards(PlayerView view)
    {
        var disclosed=new HashSet<CardInstanceId>();
        var concealed=new HashSet<CardInstanceId>();
        foreach(var zone in view.Zones)
        foreach(var card in zone.Cards)
        {
            if(card.Revealed)disclosed.Add(card.Id);
            else concealed.Add(card.Id);
        }
        disclosed.ExceptWith(concealed);
        disclosed.IntersectWith(view.AllKnownCards.Select(card=>card.Id));
        return disclosed;
    }

    public static bool IsDisclosed(PlayerView view,CardInstanceId target)
    {
        var refs=view.Zones.SelectMany(z=>z.Cards).Where(c=>c.Id==target).ToArray();
        return refs.Length>0 && refs.All(c=>c.Revealed) && view.AllKnownCards.Any(c=>c.Id==target);
    }
}
