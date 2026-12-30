// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

public partial class MatchScreen
{
    private MatchPresentationProfile _presentation = MatchPresentationProfile.Default;
    private IReadOnlyList<DuelFieldSlot>? _fieldLayout;
    private FieldSlots3D _fieldSlots = null!;
    private Control _fieldLabels = null!;
    private Label _layoutNotice = null!;
    private readonly Dictionary<ZoneId, Label> _fieldCaptions = new();
    private (string Accent, bool Overlay, bool Table, bool Shared)? _railAppearance;
    public MatchPresentationProfile Presentation => _presentation;
    public bool UsesFieldSlots => _fieldLayout is not null;

    public void SetGameFormat(string? format)
    {
        _gameFormat = format; _gameFormatKnown = true;
        ApplyPresentationProfile();
    }

    private string? _gameFormat;
    private UiPalette _look = UiLook.Now;
    private bool _gameFormatKnown;

    /// <summary>A match no game module claims (the neutral table) is played at the edition's own table, when the
    /// edition names one (<see cref="EditionLook.DefaultTable"/>); the full edition names none and keeps the neutral one.</summary>
    private static MatchPresentationProfile EditionTable(MatchPresentationProfile profile) =>
        profile == MatchPresentationProfile.Generic && UiLook.Edition?.DefaultTable is { } table
            && table == MatchPresentationProfile.VCard.Id ? MatchPresentationProfile.VCard :
            profile;

    /// <summary>The table of the room's game and format; rebuilt only when it actually changes.</summary>
    private void ApplyPresentationProfile()
    {
        var profile = EditionTable(MatchPresentationProfile.For(_artworkGameId, _gameFormat));
        if (_presentation == profile) return;
        _presentation = profile;
        _look = UiLook.Change(this, _look, UiLook.Of(_artworkGameId, _gameFormat), ofScreen: true);
        _historyPanel?.Clear();
        _cardEvents?.Clear();
        _publicDepartures?.Clear();
        _tabletopZones?.ClearPilePulses();
        _combatMotion?.Clear();
        _audio?.SetProfile(profile);
        _soundscape?.SetProfile(profile);
        _damage?.Clear();
        _lifeGains?.Clear();
        _playerDamage?.Clear();
        ClearSpiritFigures();
        _eventBaselinePending = true;
        if (_view is null) return;
        Preview(null); ConfigureTable(_view); ApplyBoard(_view, true);
        BuildPlayers(_view, null);
        GetNode<TurnBanner>("Rail/Content/Turn").Apply(_view, _presentation);
        BuildStack(_view); ApplyTabletopZones(); BuildActions();
        RefreshSpiritFigures();
    }

    /// <summary>True while a duel fills the picture with its game's own table (<see cref="ArenaTable.OwnDuelTable"/>).</summary>
    private bool OwnDuelTable => _world.OwnDuelTable && _fieldLayout is not null;

    // What a duel's own table asks of the screen; the game that brings the table implements them.
    partial void ConfigureOwnDuelTable();
    partial void ResizeOwnDuelTable();
    partial void ApplyOwnDuelZones(PlayerView view);
    partial void ApplyOwnDuelEvents(PlayerView? previous, PlayerView view, PublicPresentationDelta changes);
    partial void DressOwnDuelCard(CardActor3D actor, DuelFieldSlot slot);
    partial void TurnOwnDuelCard(CardRefView reference, CardView? known, DuelFieldSlot slot, ref bool sideways);
    partial void StyleOwnDuelCaption(DuelFieldSlot slot, Label label);
    partial void PlaceOwnPileCaption(TabletopZone pile, Button button, Control area);
    partial void PlaceOwnDuelCaption(DuelFieldSlot slot, Label label, Control area);

    private void CreatePresentation()
    {
        CreateSpiritFigures();
        _fieldSlots = new FieldSlots3D { Name = "FieldSlots" }; _world.AddChild(_fieldSlots);
        _fieldLabels = new Control { Name = "FieldLabels", MouseFilter = MouseFilterEnum.Ignore };
        AddChild(_fieldLabels); _fieldLabels.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MoveChild(_fieldLabels, GetNode("BoardInput").GetIndex());
        _layoutNotice = new Label { Name = "LayoutNotice", Position = new Vector2(24, 52), Visible = false, MouseFilter = MouseFilterEnum.Ignore };
        _layoutNotice.AddThemeFontSizeOverride("font_size", 13); _layoutNotice.AddThemeColorOverride("font_color", MatchStyle.Gold);
        AddChild(_layoutNotice);
    }

    private void ConfigurePresentation(PlayerView view)
    {
        _world.SetPresentation(_presentation, TableLayout.IsShared(view));
        _world.GetNode<OpponentHands3D>("OpponentHands").SetPresentation(_presentation);
        _fieldLayout = DuelFieldLayout.Build(view, _presentation);
        _fieldLayout ??= VCardStageLayout.Build(view, _presentation);
        var slots = _fieldLayout ?? Array.Empty<DuelFieldSlot>();
        // A stage draws its own spot frames; the duel outlines belong to another game's board.
        var stage = _presentation.IsStage;
        _fieldSlots.Apply(stage || OwnDuelTable ? Array.Empty<DuelFieldSlot>() : slots, _presentation);
        _tabletopZones.HideStands = OwnDuelTable;
        _world.SetStageSlots(stage ? slots : Array.Empty<DuelFieldSlot>(), _cardMode == CardDisplayMode.Compact ? 1.3f : 1.82f);
        var header = GetNode<Label>("Header"); header.Text = EditionTitle.Of(_presentation.Title);
        header.AddThemeColorOverride("font_color", new Color(_presentation.Accent));
        if (_railAppearance != (_presentation.Accent, HasPriorityOverlay, _tableMode, TableLayout.IsShared(view)))
        {
            _railAppearance = (_presentation.Accent, HasPriorityOverlay, _tableMode, TableLayout.IsShared(view));
            DressStageButtons();
            // Tint the backing only: confirmed actions, focus rings and phase text stay opaque.
            var accent = new Color(_presentation.Accent);
            // Table mode reads as one compact prompt card, so it needs a backing text can sit on.
            if (_tableMode && !TableLayout.IsShared(view)) MatchStyle.AddCard(GetNode<PanelContainer>("Rail"), new Color(accent, .42f));
            else MatchStyle.AddBox(GetNode<PanelContainer>("Rail"), "panel", HasPriorityOverlay ? new Color(UiLook.Now.RailOverlay) : MatchStyle.Panel,
                HasPriorityOverlay ? new Color(accent, .23f) : accent.Darkened(.65f), 10);
        }
        _layoutNotice.Visible = (_presentation.IsDuel || _presentation.IsStage) && _fieldLayout is null
            || _presentation == MatchPresentationProfile.Generic;
        _layoutNotice.Text = "match.layout.unassigned_field"; // a key: Godot words it in the current language
        foreach (var id in _fieldCaptions.Keys.Where(id => !slots.Any(s => s.Id == id)).ToArray())
        { var old = _fieldCaptions[id]; _fieldLabels.RemoveChild(old); old.QueueFree(); _fieldCaptions.Remove(id); }
        foreach (var slot in slots)
        {
            if (!_fieldCaptions.TryGetValue(slot.Id, out var label))
            {
                // Hidden until PositionFieldLabels places it: a caption created while the screen no longer processes (the
                // result's last view) stayed at the screen's top-left corner ("World · geteilt" over the result screen).
                label = new Label { MouseFilter = MouseFilterEnum.Ignore, HorizontalAlignment = HorizontalAlignment.Center, Visible = false };
                label.AddThemeFontSizeOverride("font_size", 11);
                _fieldLabels.AddChild(label); _fieldCaptions.Add(slot.Id, label);
            }
            label.Text = slot.LabelKey is { } key ? UiLocalization.Text(key, slot.LabelArguments) : slot.Label;
            label.AddThemeColorOverride("font_color",
                stage ? VCardStageStyle.CaptionColor(slot.Id.Kind) :
                new Color(slot.Id.Kind == ZoneKind.SpellTrapZone ? _presentation.Secondary : _presentation.Accent));
            if (stage)
            {
                // Small caps over a dark rim read on the glowing floor; the stage has no engraved plates.
                label.AddThemeColorOverride("font_outline_color", new Color("03101cdd"));
                label.AddThemeConstantOverride("outline_size", 4);
                label.AddThemeFontSizeOverride("font_size", 12);
                StyleStageCaption(label, slot.Id.Kind);
            }
            if (OwnDuelTable) StyleOwnDuelCaption(slot, label);
            label.Size = label.GetCombinedMinimumSize();
        }
        if (OwnDuelTable) ApplyOwnDuelZones(view);
    }

    /// <summary>Captions from catalogue keys in the current language; the duel slots' literal labels stay.</summary>
    private void RefreshFieldCaptionLanguage()
    {
        if (_fieldLayout is null) return;
        foreach (var slot in _fieldLayout)
        {
            if (slot.LabelKey is not { } key || !_fieldCaptions.TryGetValue(slot.Id, out var label)) continue;
            label.Text = UiLocalization.Text(key, slot.LabelArguments);
            label.Size = label.GetCombinedMinimumSize();
        }
    }

    private void PositionFieldLabels()
    {
        if (_fieldLayout is null) return;
        var area = GetNode<Control>("Arena");
        var stage = _presentation.IsStage;
        foreach (var slot in _fieldLayout)
        {
            var label = _fieldCaptions[slot.Id];
            if (stage) { PositionStageCaption(slot, label, area); continue; }
            if (OwnDuelTable) { PlaceOwnDuelCaption(slot, label, area); continue; }
            var anchor = slot.Position;
            // Extra-slot edges touch the monster rows; place their captions in the lateral clearance.
            if (slot.Id.Kind == ZoneKind.ExtraMonsterZone)
                anchor.X += MathF.Sign(anchor.X) * 1.5f;
            var lift = slot.Id.Kind == ZoneKind.ExtraMonsterZone ? 0 : .95f;
            var point = new Vector3(anchor.X, .04f, anchor.Y - lift);
            label.Position = _camera.UnprojectPosition(point) + area.Position - new Vector2(label.Size.X / 2, label.Size.Y);
            label.Visible = label.Text.Length > 0 && !_camera.IsPositionBehind(point) && area.GetRect().Encloses(label.GetRect());
        }
    }

    private bool ApplySlottedBoard(PlayerView view, bool first, IReadOnlySet<CardInstanceId> actionable)
    {
        if (_fieldLayout is null) return false;
        foreach (var slot in _fieldLayout)
        {
            var zone = view.Zones.First(z => z.Zone == slot.Id);
            for (var index = 0; index < zone.Cards.Count; index++)
            {
                var reference = zone.Cards[index];
                // Fanned slots (a card tucked under another) step sideways and sink a little per card.
                var place = slot.Position + slot.Spread * index;
                // The sink stays within .05 however many cards the fan holds, so none falls through the floor.
                var height = slot.Height - (slot.Spread == System.Numerics.Vector2.Zero || zone.Cards.Count < 2 ? 0 : .05f * index / (zone.Cards.Count - 1));
                if (!_cards.TryGetValue(reference.Id, out var actor))
                {
                    actor = _actorScene.Instantiate<CardActor3D>(); _world.GetNode<Node3D>("Cards").AddChild(actor);
                    _cards.Add(reference.Id, actor); actor.Position = new Vector3(place.X, height + .05f, place.Y);
                }
                actor.SetDisplayMode(CardModeOn(slot));
                if (HasStageOverlay) actor.SetSurfaceDensity(SurfaceDensityOn(slot));
                actor.SetTurned(_presentation == MatchPresentationProfile.VCard && reference.IsTapped);
                actor.SetUnder(_presentation == MatchPresentationProfile.VCard && index == 0 ? VCardUnder.CountUnder(view, slot.Id) : 0);
                _known.TryGetValue(reference.Id, out var card); ShowStageCard(actor, reference, card);
                if (OwnDuelTable) DressOwnDuelCard(actor, slot);
                actor.Scale = Vector3.One * slot.CardScale;
                // A card the rules lay sideways (a duel's Defense Position) turns like a tapped one; ReducedMotion turns it at once.
                var sideways = reference.IsTapped;
                _known.TryGetValue(reference.Id, out var seen); TurnOwnDuelCard(reference, seen, slot, ref sideways);
                actor.MoveTo(new Vector3(place.X, height, place.Y),
                    slot.Yaw + (sideways ? -Mathf.Pi / 2 : 0), first || _world.ReducedMotion);
                actor.SetHighlight(actionable.Contains(reference.Id), false, false);
            }
        }
        ApplyVCardStage(view);
        return true;
    }
}
