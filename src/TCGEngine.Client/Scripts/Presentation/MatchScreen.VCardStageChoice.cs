// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// The VCard table's choices of place: a hand card whose offers differ only by the VTuber it is played onto or the
/// Backstage Spot it goes to has one round button; pressing it lights exactly the places those offers name on the
/// stage, and a click on one of them - or dropping the dragged card there - sends that exact offer.
/// </summary>
/// <remarks>
/// <para>
/// <b>What a click sends.</b> Only a received offer (<see cref="VCardStageChoices"/> forms the group from the view and
/// never builds an action). The main button sends the plain offer, the one the rules take without a target, and is
/// captioned with where that goes; Escape or a right click puts the choice away. A stray click on anything that is no
/// place does nothing, so a half-made choice cannot open another card's buttons underneath.
/// </para>
/// <para>
/// <b>Beside the existing paths.</b> The classic list and the card's list still show every offer as a row; this
/// partial only replaces the round buttons of such a card in table mode at a VCard table.
/// </para>
/// </remarks>
public partial class MatchScreen
{
    private VCardStageChoice? _stageChoice;
    private PlayerView? _stageChoiceView;

    /// <summary>The choice of place that is open now, for checks; null when none is.</summary>
    public VCardStageChoice? OpenStageChoice => _stageChoice is not null && ReferenceEquals(_stageChoiceView, _view) ? _stageChoice : null;

    private bool VCardStageTable => _presentation == MatchPresentationProfile.VCard && _artworkGameId == "vcard";

    /// <summary>The choice of place of a card on this table, or null (another game, the classic list, one offer only).</summary>
    private VCardStageChoice? StageChoiceFor(PlayerView view, CardInstanceId card) =>
        _tableMode && VCardStageTable && view.PendingDecisions.Count == 0 ? VCardStageChoices.ForCard(view, card, _artworkGameId) : null;

    private void BeginStageChoice(PlayerView view, VCardStageChoice choice)
    {
        if (!TableCanAct(view) || choice.Offers.Any(offer => !IsCurrentOffer(view, offer))) return;
        _stageChoice = choice; _stageChoiceView = view;
        _aim = null; _pending = null; _cardFilter = null; _listCard = null; _page = 0;
        BuildActions();
    }

    private bool StageChoiceOpen(PlayerView view) => _stageChoice is not null && ReferenceEquals(_stageChoiceView, view);

    private void EndStageChoice() { _stageChoice = null; _stageChoiceView = null; }

    private void SendStageChoice(PlayerView view, LegalAction offer)
    {
        if (!TableCanAct(view) || !IsCurrentOffer(view, offer)) return;
        EndStageChoice();
        _cardFilter = null; _listCard = null; _pending = null;
        Submit(offer);
    }

    /// <summary>
    /// A click on a card while a choice of place is open: a named VTuber sends its offer, the card itself reopens its
    /// buttons, anything else is ignored. False when no choice is open for this view.
    /// </summary>
    private bool ChooseStageChoiceCard(PlayerView view, CardInstanceId id)
    {
        if (_stageChoice is not { } choice) return false;
        if (!ReferenceEquals(_stageChoiceView, view)) { EndStageChoice(); return false; }
        if (choice.ForVtuber(id) is { } offer) { SendStageChoice(view, offer); return true; }
        if (id == choice.Card) { EndStageChoice(); _cardFilter = id; _listCard = null; _page = 0; BuildActions(); }
        return true;
    }

    /// <summary>
    /// A hand card dropped on the stage: when the pointer lies on a place its offers name, that offer is sent (the drag
    /// is the same choice as press-then-click). False when the card has no choice of place or the drop hit none.
    /// </summary>
    private bool DropOnStagePlace(PlayerView view, CardInstanceId id)
    {
        if (!_hand.CardIds.Contains(id) || StageChoiceFor(view, id) is not { } choice || !TableCanAct(view)) return false;
        var offer = StagePlaceAtPointer(choice);
        if (offer is null) return false;
        SendStageChoice(view, offer);
        return true;
    }

    /// <summary>The offer of the place under the pointer: a named VTuber's body or a named spot's frame.</summary>
    private LegalAction? StagePlaceAtPointer(VCardStageChoice choice)
    {
        if (!GetNode<Control>("BoardInput").GetRect().HasPoint(Pointer)) return null;
        foreach (var place in choice.Places)
        {
            if (place.Vtuber is { } vtuber && TableAnchor(vtuber) is { } rect && !_hand.CardIds.Contains(vtuber) && rect.HasPoint(Pointer)) return place.Offer;
            if (place.Spot is { } spot && VCardSpotsOnScreen().TryGetValue(spot, out var outline) && Geometry2D.IsPointInPolygon(Pointer, outline)) return place.Offer;
        }
        return null;
    }

    /// <summary>A click on the board that hit no card: a named free spot's frame sends its offer.</summary>
    private bool ChooseStageChoiceSpotAtPointer()
    {
        if (_view is not { } view || !StageChoiceOpen(view) || _sending || GameplayBlocked) return false;
        if (StagePlaceAtPointer(_stageChoice!) is { } offer) { SendStageChoice(view, offer); return true; }
        // Beside every place: the choice stays open (Escape or a right click puts it away).
        return true;
    }

    /// <summary>The main button during a choice of place sends the plain offer. True when it did (or the choice is stale).</summary>
    private bool ConfirmStageChoice()
    {
        if (_stageChoice is not { } choice || _view is not { } view) return false;
        if (!ReferenceEquals(_stageChoiceView, view)) { EndStageChoice(); return false; }
        SendStageChoice(view, choice.Default);
        return true;
    }

    /// <summary>
    /// The rows of an open choice of place: every offer that names a place, the plain one excepted (the main button
    /// sends it). A row selects its offer like any list row; the main button then confirms it.
    /// </summary>
    private IReadOnlyList<LegalAction> StageChoiceRows() =>
        _stageChoice is { } choice ? choice.Offers.Where(offer => !ReferenceEquals(offer, choice.Default)).ToArray() : Array.Empty<LegalAction>();

    /// <summary>The cards a choice of place lights: the named VTubers as targets, the card being placed as selected.</summary>
    private void AddStageChoiceHighlights(PlayerView view, HashSet<CardInstanceId> selected, HashSet<CardInstanceId> targets)
    {
        if (!StageChoiceOpen(view)) return;
        selected.Add(_stageChoice!.Card);
        foreach (var place in _stageChoice.Places)
            if (place.Vtuber is { } vtuber) targets.Add(vtuber);
    }

    /// <summary>The frames a choice of place lights: every named free spot.</summary>
    private void AddStageChoiceSpotLights(PlayerView view, Dictionary<ZoneId, SpotLight> lights)
    {
        if (!StageChoiceOpen(view)) return;
        foreach (var place in _stageChoice!.Places)
            if (place.Spot is { } spot) lights[spot] = SpotLight.Target;
    }

    /// <summary>The prompt and the main button of an open choice of place. True when it wrote them.</summary>
    private bool RefreshStageChoiceCaptions(PlayerView view, Label hint)
    {
        if (!StageChoiceOpen(view)) return false;
        var choice = _stageChoice!;
        var name = choice.Default.CardName ?? (_known.TryGetValue(choice.Card, out var card) ? card.Name : UiLocalization.Text("match.action.unknown_source"));
        hint.Text = UiLocalization.Text(choice.Places.Any(place => place.Vtuber.HasValue) ? "match.vcard.place.hint_vtuber" : "match.vcard.place.hint_spot", name);
        _primary.Text = StageChoiceDefaultCaption(view, choice);
        _primary.TooltipText = PlainCaption(ActionButtonLabel(choice.Default));
        _primary.Disabled = _sending || !IsCurrentOffer(view, choice.Default);
        return true;
    }

    /// <summary>Where the main button puts the card: a Backstage Spot, a VTuber, or the plain offer's own caption.</summary>
    private string StageChoiceDefaultCaption(PlayerView view, VCardStageChoice choice)
    {
        if (choice.DefaultPlace is { Spot: { } spot }) return UiLocalization.Text("match.vcard.place.default_spot", spot.Slot + 1);
        if (choice.DefaultPlace is { Vtuber: { } vtuber } && _known.TryGetValue(vtuber, out var host))
            return UiLocalization.Text("match.vcard.place.default_vtuber", host.Name);
        return PlainCaption(ActionButtonLabel(choice.Default));
    }
}
