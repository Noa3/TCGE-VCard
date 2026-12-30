// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// The match screen's side of the VCard set: face-down VTubers shown with the VCard back, the owner's eye mark and
/// peek, the flip when a card turns face up, and the view handed to the stage's lights.
/// </summary>
/// <remarks>
/// <para>
/// <b>Face down (the contract with the rules module, <see cref="VCardStageCues"/>).</b> The opponent's view of a
/// face-down VTuber is an unrevealed reference, which every card actor already shows with the table's back. The
/// owner's view carries the card with <c>vcard:face-down</c>; the stage shows it with the back as well (it lies
/// face down for both players), adds a small eye mark only the owner sees and lets the owner peek: hovering it
/// previews the owner's own card. The opponent never receives the card, so there is nothing to peek at.
/// </para>
/// <para>
/// <b>Turning face up.</b> A card that lay face down in the last view and lies face up in this one (the same id) flips
/// up from its edge. Reduced motion shows it face up at once.
/// </para>
/// </remarks>
public partial class MatchScreen
{
    private readonly HashSet<CardInstanceId> _vcardFaceDown = new();
    private readonly HashSet<CardInstanceId> _vcardFaceDownOwn = new();
    private IReadOnlyDictionary<CardInstanceId, bool> _vcardFaceDownNow = new Dictionary<CardInstanceId, bool>();

    /// <summary>The face-down VTubers on the stage now, with whether the viewer knows them (its owner), for checks.</summary>
    public IReadOnlyDictionary<CardInstanceId, bool> VCardFaceDown => _vcardFaceDownNow;

    /// <summary>How many cards have flipped face up on this screen, for checks.</summary>
    public int VCardFlips { get; private set; }

    /// <summary>The cards that turned face up in the view being applied, flipped in reveal order once it is placed.</summary>
    private readonly List<(CardActor3D Actor, CardInstanceId Id)> _pendingFlips = new();

    /// <summary>Seconds between two flips of one reveal (6.1.1.6: Active first, then Backstage left to right).</summary>
    private const float RevealStagger = .3f;

    private ulong _revealHoldUntil;

    /// <summary>
    /// True while the cards of a reveal are still turning and the question their effects ask waits for them: the rail
    /// shows "revealing" and accepts no answer until the last card lies face up (never with reduced motion).
    /// </summary>
    public bool VCardRevealHoldActive => Time.GetTicksMsec() < _revealHoldUntil;

    /// <summary>The ids of the cards the last applied view flipped, in the order they turn, for checks.</summary>
    public IReadOnlyList<CardInstanceId> LastRevealOrder { get; private set; } = Array.Empty<CardInstanceId>();

    private readonly Dictionary<ZoneKind, StyleBoxFlat> _stageCaptionPills = new();

    /// <summary>
    /// A stage spot's caption sits on the set's LED edges (the stage's lip, the podium's ring), so it gets a dark pill
    /// behind it with a thin line in the spot's colour - the "ON AIR" sign of the set, readable over any light.
    /// </summary>
    private void StyleStageCaption(Label label, ZoneKind kind)
    {
        if (!_stageCaptionPills.TryGetValue(kind, out var pill))
        {
            pill = new StyleBoxFlat { BgColor = new Color("03101cd8"), BorderColor = new Color(VCardStageStyle.CaptionColor(kind), .7f),
                ContentMarginLeft = 7, ContentMarginRight = 7, ContentMarginTop = 0, ContentMarginBottom = 1 };
            pill.SetCornerRadiusAll(8); pill.SetBorderWidthAll(1);
            _stageCaptionPills[kind] = pill;
        }
        label.AddThemeStyleboxOverride("normal", pill);
    }

    /// <summary>Shows a card of the stage: a face-down VTuber with the back, every other card as received.</summary>
    private void ShowStageCard(CardActor3D actor, CardRefView reference, CardView? card)
    {
        var ownFaceDown = _presentation == MatchPresentationProfile.VCard && reference.Revealed && VCardStageCues.IsFaceDown(card);
        var wasFaceDown = _vcardFaceDown.Contains(reference.Id);
        actor.SetCard(ownFaceDown ? reference with { Revealed = false } : reference, ownFaceDown ? null : card, _presentation);
        var mark = actor.GetNodeOrNull<Node3D>(VCardStage3D.FaceDownMarkName);
        if (ownFaceDown && mark is null && _world.VCardStage is { } stage) actor.AddChild(stage.FaceDownMark());
        else if (!ownFaceDown && mark is not null) { actor.RemoveChild(mark); mark.QueueFree(); }
        if (wasFaceDown && actor.IsRevealed && _presentation == MatchPresentationProfile.VCard) _pendingFlips.Add((actor, reference.Id));
    }

    /// <summary>After the stage's cards are placed: remembers the face-down cards and lights the set for the view.</summary>
    private void ApplyVCardStage(PlayerView view)
    {
        FlipInRevealOrder(view);
        _vcardFaceDownNow = _presentation == MatchPresentationProfile.VCard ? VCardStageCues.FaceDown(view) : new Dictionary<CardInstanceId, bool>();
        _vcardFaceDown.Clear(); _vcardFaceDownOwn.Clear();
        foreach (var (id, own) in _vcardFaceDownNow) { _vcardFaceDown.Add(id); if (own) _vcardFaceDownOwn.Add(id); }
        if (_world.VCardStage is { } stage) stage.HoldsCombat = VCardShowEnabled;
        _world.VCardStage?.ApplyView(view);
        // The coin's scene and pictures load with the table, not in the middle of the first throw.
        if (_presentation == MatchPresentationProfile.VCard && !_world.ReducedMotion) _ = VCardCoinView();
        ApplyVCardWorld(view);
    }

    /// <summary>The owner's peek: hovering an own face-down VTuber previews the card. False for every other card.</summary>
    private bool PreviewOwnFaceDown(CardInstanceId id)
    {
        if (!_vcardFaceDownOwn.Contains(id) || !_known.TryGetValue(id, out var card)) return false;
        Preview(card);
        return true;
    }

    /// <summary>
    /// Turns the cards of this view face up one after the other in the order the Reveal Phase reveals them (6.1.1.6:
    /// the Active Spot, then the Backstage left to right), and holds the question their effects ask until the last one
    /// lies face up - the player reads the card before answering for it.
    /// </summary>
    private void FlipInRevealOrder(PlayerView view)
    {
        if (_pendingFlips.Count == 0) { LastRevealOrder = Array.Empty<CardInstanceId>(); return; }
        var ordered = _pendingFlips.OrderBy(flip => RevealRank(view, flip.Id)).ToArray();
        _pendingFlips.Clear();
        LastRevealOrder = ordered.Select(flip => flip.Id).ToArray();
        if (!_world.ReducedMotion) _soundsTurning.UnionWith(LastRevealOrder);
        // The Active VTuber's turning up is an entrance of its own; the others stand on their edge until it is over.
        var entering = ordered.Count(flip => EntersWithShow(view, flip.Id));
        if (entering > 0)
        {
            _show?.Finish();
            VCardFlips += entering;
            foreach (var flip in ordered.Where(flip => !EntersWithShow(view, flip.Id))) { StandOnEdge(flip.Actor); _flipsAfterShow.Add(flip); }
        }
        else for (var index = 0; index < ordered.Length; index++) FlipUp(ordered[index].Actor, ordered[index].Id, index * RevealStagger);
        if (_world.ReducedMotion || view.PendingDecisions.Count == 0) return;
        var hold = entering * VCardShowLayer.EntranceSeconds + (ordered.Length - 1) * RevealStagger + .5f;
        _revealHoldUntil = Time.GetTicksMsec() + (ulong)(hold * 1000);
    }

    private bool _revealRebuildPending;

    /// <summary>
    /// Called while the rail shows "revealing": rebuilds it once the hold is over. A timer of the scene counts frame time,
    /// the hold wall time, so a rebuild that comes too early simply schedules the next one.
    /// </summary>
    private void ScheduleRevealRebuild()
    {
        if (_revealRebuildPending || !IsInsideTree()) return;
        _revealRebuildPending = true;
        var view = _view;
        var remaining = Math.Max(.02, (_revealHoldUntil - Math.Min(_revealHoldUntil, Time.GetTicksMsec())) / 1000.0 + .03);
        GetTree().CreateTimer(remaining).Timeout += () =>
        {
            _revealRebuildPending = false;
            if (IsInstanceValid(this) && IsInsideTree() && ReferenceEquals(_view, view)) BuildActions();
        };
    }

    private static int RevealRank(PlayerView view, CardInstanceId id)
    {
        var zone = view.Zones.FirstOrDefault(entry => entry.Cards.Any(card => card.Id == id))?.Zone;
        return zone switch
        {
            { Kind: ZoneKind.ActiveSpot } spot => (spot.Owner == view.ActivePlayer ? 0 : 10),
            { Kind: ZoneKind.Backstage } spot => (spot.Owner == view.ActivePlayer ? 1 : 11) + spot.Slot,
            _ => 20,
        };
    }

    private static void StandOnEdge(CardActor3D actor) =>
        actor.SetCombatPose(new Transform3D(new Basis(Vector3.Back, Mathf.Pi / 2), new Vector3(0, .3f, 0)));

    private void FlipUp(CardActor3D actor, CardInstanceId id, float delay = 0)
    {
        VCardFlips++;
        if (_world.ReducedMotion) return;
        // Waiting for its turn, the card stands on its long edge; then it falls face up with a small hop.
        StandOnEdge(actor);
        var tween = actor.CreateTween();
        if (delay > 0) tween.TweenInterval(delay);
        tween.TweenMethod(Callable.From<float>(t =>
        {
            if (!IsInstanceValid(actor)) return;
            var angle = (1 - t) * Mathf.Pi / 2;
            actor.SetCombatPose(new Transform3D(new Basis(Vector3.Back, angle), new Vector3(0, .45f * Mathf.Sin(t * Mathf.Pi) + .3f * (1 - t), 0)));
        }), 0f, 1f, .42f).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        tween.Parallel().TweenCallback(Callable.From(() => { if (IsInstanceValid(this)) RevealOnStage(id); })).SetDelay(.2f);
        // The recorded card touches the table an eighth of a second into its sound, this one a quarter of a second into its fall.
        tween.Parallel().TweenCallback(Callable.From(() => { if (IsInstanceValid(this)) SoundTurning(id); })).SetDelay(.12f);
    }
}
