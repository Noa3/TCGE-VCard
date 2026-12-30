// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Globalization;
using TCGEngine.Client.Presentation;
using TCGEngine.Core;
using TCGEngine.Games.VCard;

namespace TCGEngine.Web;

/// <summary>
/// What a seat may know of the table, as plain records. Built from one <see cref="PlayerView"/> alone: nothing here reads
/// the engine's inside, so a state cannot hold a card its viewer was not shown.
/// </summary>
public sealed class Presenter
{
    private readonly VCardCatalog _catalogue;
    private readonly Texts _t;
    private readonly PlayerView _view;
    private readonly Dictionary<CardInstanceId, CardView> _known;
    private readonly Dictionary<CardInstanceId, CardInspectionView> _inspect;
    private readonly Dictionary<CardInstanceId, (ZoneId Zone, CardRefView Ref)> _where = new();
    private static readonly Dictionary<string, Dictionary<string, VCardCard>> BySetAndNumber = new();

    public Presenter(VCardCatalog catalogue, Texts texts, PlayerView view)
    {
        (_catalogue, _t, _view) = (catalogue, texts, view);
        _known = view.AllKnownCards.GroupBy(c => c.Id).ToDictionary(g => g.Key, g => g.First());
        _inspect = view.InspectableCards.GroupBy(c => c.Id).ToDictionary(g => g.Key, g => g.First());
        foreach (var zone in view.Zones) foreach (var reference in zone.Cards) _where[reference.Id] = (zone.Zone, reference);
    }

    public PlayerView View => _view;
    public PlayerId You => _view.Viewer;
    public PlayerId Foe => _view.Players.First(p => p.Id != _view.Viewer).Id;

    // ------------------------------------------------------------------ places

    public string Side(PlayerId? owner) => owner is { } o && o == You ? "you" : "foe";

    /// <summary>The page's name of a zone (the contract's place names); null for a zone the table does not show.</summary>
    public string? Place(ZoneId zone) => zone.Kind switch
    {
        ZoneKind.ActiveSpot => Side(zone.Owner) + ":active",
        ZoneKind.Backstage => Side(zone.Owner) + ":backstage:" + zone.Slot.ToString(CultureInfo.InvariantCulture),
        ZoneKind.Hand => Side(zone.Owner) + ":hand",
        ZoneKind.Library => Side(zone.Owner) + ":deck",
        ZoneKind.Graveyard => Side(zone.Owner) + ":trash",
        ZoneKind.MascotSlot => Side(zone.Owner) + ":mascot",
        ZoneKind.WorldZone => "world",
        ZoneKind.AttachedSupport => Side(zone.Owner) + ":support",
        ZoneKind.OutsideTheGame => Side(zone.Owner) + ":under:" + zone.Slot.ToString(CultureInfo.InvariantCulture),
        _ => null,
    };

    public string? PlaceOf(CardInstanceId id) => _where.TryGetValue(id, out var at) ? Place(at.Zone) : null;
    public bool KnownOnTable(CardInstanceId id) => _where.ContainsKey(id);
    public ZoneId? ZoneOf(CardInstanceId id) => _where.TryGetValue(id, out var at) ? at.Zone : null;
    public int CardsAt(string place) => _view.Zones.Where(z => Place(z.Zone) == place).Sum(z => z.Cards.Count);
    public bool Revealed(CardInstanceId id) => _where.TryGetValue(id, out var at) && at.Ref.Revealed;

    // ------------------------------------------------------------------ cards

    private VCardCard? Printed(string setCode, string number)
    {
        lock (BySetAndNumber)
        {
            if (!BySetAndNumber.TryGetValue(_catalogue.DataVersion, out var index))
            {
                index = new(StringComparer.OrdinalIgnoreCase);
                foreach (var card in _catalogue.Cards) if (card.CollectorNumber is { } n) index[card.SetCode + "|" + n] = card;
                BySetAndNumber.Clear(); BySetAndNumber[_catalogue.DataVersion] = index;
            }
            return index.GetValueOrDefault(setCode + "|" + number);
        }
    }

    public static Card Hidden(long? id) => new() { Id = id, Kind = "hidden", Name = "" };

    public Card CardById(CardInstanceId id, bool listUnder = true)
    {
        if (_known.TryGetValue(id, out var view)) return Map(view, listUnder);
        if (_inspect.TryGetValue(id, out var seen)) return MapInspected(seen);
        return Hidden(id.Value);
    }

    private string Kind(VCardCard? printed, CardView? view)
    {
        if (printed is not null) return printed.Kind switch { VCardCardKind.Vt => "vt", VCardCardKind.Mascot => "mascot", VCardCardKind.Support => "support", _ => "world" };
        var type = view?.Types.FirstOrDefault(x => x is "Vt" or "Mascot" or "Support" or "World");
        return type switch { "Vt" => "vt", "Mascot" => "mascot", "Support" => "support", "World" => "world", _ => "hidden" };
    }

    private Card MapInspected(CardInspectionView seen)
    {
        var printed = Printed(seen.SetCode, seen.CollectorNumber);
        return Describe(printed, seen.Id.Value, seen.Name, seen.OracleText, seen.PrintedPower, seen.PrintedPower, seen.Types, [], [], false, true);
    }

    public Card Map(CardView view, bool listUnder = true)
    {
        var printed = Printed(view.SetCode, view.CollectorNumber);
        var card = Describe(printed, view.Id.Value, view.Name, view.OracleText, view.Power, printed?.PowerLevel ?? view.Power, view.Types, view.Keywords, view.Counters, true, false);
        if (view.Keywords.Contains(VCardRules.FaceDownTag)) card = card with { Note = _t.Text("match.vcard.setup_reveal") };
        return listUnder ? card with { Under = UnderOf(view.Id), Attached = AttachedOf(view.Id) } : card;
    }

    private Card Describe(VCardCard? printed, long id, string name, string? printedText, int pl, int printedPl, IReadOnlyList<string> types,
        IReadOnlyList<string> keywords, IReadOnlyList<(string Type, int Amount)> counters, bool onTable, bool inspected)
    {
        var text = printedText ?? printed?.Text ?? "";
        var kind = Kind(printed, null);
        if (kind == "hidden") kind = types.FirstOrDefault(x => x is "Vt" or "Mascot" or "Support" or "World") switch { "Vt" => "vt", "Mascot" => "mascot", "Support" => "support", "World" => "world", _ => "hidden" };
        var element = types.FirstOrDefault(x => VCardElements.Of(x) is not null)?.ToLowerInvariant();
        var effect = VCardEffectPresentation.Read(keywords);
        var typeLine = TypeLine(kind, element, effect?.Subtype);
        var explained = VCardCardText.Explain(text, _t.Func);
        return new Card
        {
            Id = id, Def = printed?.Id, Name = name, Kind = kind, Element = element, Pl = pl, PrintedPl = printedPl,
            Strength = printed?.Strength, Weakness = printed?.Weakness, Text = text,
            TextLocal = _t.Locale != "en" && VCardCardText.IsEffect(text) ? VCardCardText.Read(text, _t.Locale) : null,
            Explain = explained.Count > 0 ? string.Join("\n", explained) : null,
            Type = typeLine,
            Tokens = VCardEffectPresentation.Chips(counters).Select(c => new Token { Id = c.Token[(VCardEffectPresentation.Prefix.Length)..], Name = VCardEffectPresentation.TokenName(c.Token) ?? c.Token, Amount = c.Amount, Good = c.Tone switch { VCardEffectPresentation.ChipTone.Gain => true, VCardEffectPresentation.ChipTone.Loss => false, _ => (bool?)null } }).ToList(),
            Locked = keywords.Contains(VCardRules.LockedTag),
            Supported = effect is null || effect.Refused is false,
            Note = effect?.RefusalCode is { } code ? _t.Find("match.vcard.refused." + RefusalKey(code)) ?? _t.Text("match.vcard.unsupported") : null,
            Rarity = printed?.CanonicalPrinting.Rarity, Set = printed?.Set, Number = printed?.CollectorNumber,
            Art = printed is null ? null : VCardArtwork.UrlFor(printed),
        };
    }

    private static string RefusalKey(string code)
    {
        var tail = code.Contains(':') ? code[(code.LastIndexOf(':') + 1)..] : code;
        return tail.Replace('-', '_') switch { var x when x is "not_a_rule" or "maybe_rule" or "no_effect_type" or "reinforcement_speed" or "keyword" or "sentence" or "passive_trigger" or "static_effect" => x, _ => "other" };
    }

    private string TypeLine(string kind, string? element, string? subtype)
    {
        var name = _t.Find("deck_vcard.kind." + kind) ?? "";
        var detail = kind == "support" ? subtype : element is null ? null : _t.Find("deck_vcard.element." + element);
        return string.IsNullOrEmpty(detail) ? name : name + " · " + detail;
    }

    private List<Card> UnderOf(CardInstanceId top)
    {
        var result = new List<Card>();
        if (!_where.TryGetValue(top, out var at) || at.Zone.Owner is not { } owner) return result;
        var slot = at.Zone.Kind == ZoneKind.Backstage ? at.Zone.Slot + 1 : at.Zone.Kind == ZoneKind.ActiveSpot ? 0 : -1;
        if (slot < 0) return result;
        var zone = _view.Zones.FirstOrDefault(z => z.Zone.Kind == ZoneKind.OutsideTheGame && z.Zone.Owner == owner && z.Zone.Slot == slot);
        foreach (var reference in zone?.Cards ?? []) if (reference.Revealed) result.Add(CardById(reference.Id, false));
        return result;
    }

    private List<Card> AttachedOf(CardInstanceId top)
    {
        var result = new List<Card>();
        if (!_where.TryGetValue(top, out var at) || at.Zone.Owner is not { } owner) return result;
        var slot = at.Zone.Kind == ZoneKind.Backstage ? at.Zone.Slot + 1 : at.Zone.Kind == ZoneKind.ActiveSpot ? 0 : -1;
        if (slot < 0) return result;
        var zone = _view.Zones.FirstOrDefault(z => z.Zone.Kind == ZoneKind.AttachedSupport && z.Zone.Owner == owner && z.Zone.Slot == slot);
        foreach (var reference in zone?.Cards ?? []) if (reference.Revealed) result.Add(CardById(reference.Id, false));
        return result;
    }

    private Card OfRef(CardRefView reference) => reference.Revealed ? CardById(reference.Id) : Hidden(reference.Id.Value);

    private List<Card> CardsIn(ZoneKind kind, PlayerId owner) =>
        _view.Zones.Where(z => z.Zone.Kind == kind && z.Zone.Owner == owner).SelectMany(z => z.Cards).Select(OfRef).ToList();

    // ------------------------------------------------------------------ seats

    private Spot SpotOf(ZoneKind kind, PlayerId owner, int slot, string id, IReadOnlyList<VCardEffectPresentation.SpotStatus> statuses)
    {
        var zone = _view.Zones.FirstOrDefault(z => z.Zone.Kind == kind && z.Zone.Owner == owner && z.Zone.Slot == slot);
        var card = zone?.Cards.FirstOrDefault();
        return new Spot
        {
            Id = id, Card = card is null ? null : OfRef(card),
            Status = statuses.Where(s => s.Spot.Kind == kind && (kind == ZoneKind.ActiveSpot || s.Spot.Slot == slot))
                .Select(s => new Counter { Id = s.Token[VCardEffectPresentation.Prefix.Length..], Name = VCardEffectPresentation.TokenName(s.Token) ?? s.Token, Amount = s.Amount }).ToList(),
        };
    }

    private Counter? CounterOf(string key, int amount)
    {
        string? template = key switch
        {
            "vcard:mana" when amount > 0 => "match.hud.vcard_mana", "vcard:coins" when amount > 0 => "match.hud.vcard_coins",
            "vcard:supports-played" => "match.hud.vcard_supports", _ => null,
        };
        if (template is null) return null;
        var name = _t.Text(template, "").Replace("0", "").TrimEnd(' ', ':', '：', '\u00a0').Trim();
        return new Counter { Id = key[VCardEffectPresentation.Prefix.Length..], Name = name, Amount = amount };
    }

    public Seat SeatOf(PlayerId id, string name, bool mine)
    {
        var entry = _view.Players.First(p => p.Id == id);
        var statuses = VCardEffectPresentation.SpotStatuses(id, entry.Resources);
        var hand = mine ? _view.Zones.Where(z => z.Zone.Kind == ZoneKind.Hand && z.Zone.Owner == id).SelectMany(z => z.Cards).Where(r => r.Revealed).Select(r => CardById(r.Id)).ToList() : null;
        var library = _view.Zones.FirstOrDefault(z => z.Zone.Kind == ZoneKind.Library && z.Zone.Owner == id)?.Count ?? 0;
        var supports = new List<Card>();
        foreach (var z in _view.Zones.Where(z => z.Zone.Kind == ZoneKind.AttachedSupport && z.Zone.Owner == id)) foreach (var r in z.Cards) if (r.Revealed) supports.Add(CardById(r.Id, false));
        return new Seat
        {
            Name = name, Points = entry.Score, Hand = hand, HandCount = entry.HandSize, Deck = library, DeckCount = library,
            Trash = CardsIn(ZoneKind.Graveyard, id), Active = SpotOf(ZoneKind.ActiveSpot, id, 0, "active", statuses),
            Backstage = Enumerable.Range(0, VCardRules.BackstageSlots).Select(i => SpotOf(ZoneKind.Backstage, id, i, "backstage:" + i, statuses)).ToList(),
            Supports = supports, Mascots = CardsIn(ZoneKind.MascotSlot, id),
            Counters = entry.Resources.OrderBy(r => r.Key, StringComparer.Ordinal).Select(r => CounterOf(r.Key, r.Value)).OfType<Counter>().ToList(),
        };
    }

    public Card? World() => _view.Zones.FirstOrDefault(z => z.Zone.Kind == ZoneKind.WorldZone)?.Cards.Select(OfRef).FirstOrDefault();

    public List<QueueItem> Queue() => _view.Stack.Select(item => new QueueItem
    {
        Text = _t.Server(item.Description), Yours = item.Controller == You,
        Card = item.Targets.Count > 0 && item.Targets[0].Revealed ? CardById(item.Targets[0].Id) : null,
    }).ToList();

    // ------------------------------------------------------------------ offers and questions

    public ActionOffer? Offer(int index, LegalAction offer, bool onlyMain)
    {
        var action = offer.Action;
        string kind = "other"; long? card = null; string? spot = null;
        switch (action)
        {
            case PassPriorityAction: kind = "pass"; break;
            case ActivateAbilityAction ability: kind = "ability"; card = ability.Card.Value; spot = PlaceOf(ability.Card); break;
            case PlayCardAction play:
                card = play.Card.Value;
                var printed = _known.TryGetValue(play.Card, out var cv) ? Printed(cv.SetCode, cv.CollectorNumber) : null;
                kind = printed is null ? "play" : printed.Kind switch
                {
                    VCardCardKind.Vt => printed.EvolvesFrom is not null ? "evolve" : "place",
                    _ => "play",
                };
                spot = printed?.Kind switch
                {
                    VCardCardKind.Mascot => "you:mascot",
                    VCardCardKind.World => "world",
                    VCardCardKind.Vt when play.Targets.Count > 0 => PlaceOf(play.Targets[0]),
                    VCardCardKind.Vt => BackstageOfMode(play) ?? FirstFreeBackstage(),
                    VCardCardKind.Support when play.Targets.Count > 0 => PlaceOf(play.Targets[0]),
                    _ => null,
                };
                break;
        }
        var label = offer.LabelKey is { } key && _t.Find(key, (offer.LabelArgs ?? []).Cast<object>().ToArray()) is { } own ? own : _t.Server(offer.Label);
        return new ActionOffer { I = index, Label = label, Kind = kind, Card = card, Spot = spot, Main = kind == "pass" && onlyMain };
    }

    private string? BackstageOfMode(PlayCardAction play)
    {
        foreach (var mode in play.ChosenModes)
            if (mode.StartsWith("vcard:backstage:", StringComparison.Ordinal) && int.TryParse(mode["vcard:backstage:".Length..], NumberStyles.None, CultureInfo.InvariantCulture, out var slot))
                return "you:backstage:" + slot;
        return null;
    }

    private string? FirstFreeBackstage()
    {
        for (var slot = 0; slot < VCardRules.BackstageSlots; slot++)
            if (!_view.Zones.Any(z => z.Zone.Kind == ZoneKind.Backstage && z.Zone.Owner == You && z.Zone.Slot == slot && z.Count > 0)) return "you:backstage:" + slot;
        return null;
    }

    public Ask? AskOf(DecisionView? decision, Func<DecisionOption, string?>? spotOf = null)
    {
        if (decision is null) return null;
        var title = _t.Server(VCardEffectPresentation.Question(decision.Prompt));
        var text = _view.Phase == VCardRules.PhaseSetup && VCardEffectPresentation.PlacesTheFirstFaceDown(decision.Prompt) ? _t.Text("match.vcard.setup_reveal") : "";
        return new Ask
        {
            Id = decision.Id.Value.ToString(CultureInfo.InvariantCulture), Title = title, Text = text, Min = decision.MinSelections, Max = decision.MaxSelections,
            Ordered = decision.RequiresOrdering,
            Options = decision.Options.Select(o => new AskOption
            {
                Id = o.Id, Label = _t.Server(o.Label), Enabled = o.Enabled,
                Card = o.Card is { } c ? CardById(c) : null, Spot = o.Card is { } c2 ? PlaceOf(c2) : spotOf?.Invoke(o),
            }).ToList(),
        };
    }
}
