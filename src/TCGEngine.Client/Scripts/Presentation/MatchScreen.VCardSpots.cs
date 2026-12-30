// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// The VCard stage's spots as part of the table: the statuses that sit on a spot (Burn, Fracture, 8.2.7) as chips
/// on the spot, and the spots a question can be answered with as places the player clicks.
/// </summary>
/// <remarks>
/// <para>
/// <b>A spot is answered on the spot.</b> A status question ("Burn any VT spot") names board spots, not cards
/// (<c>spot:active</c>, <c>spot:backstage:&lt;n&gt;</c>). The frames of those spots light up mint, a click on a
/// frame - or on the VTuber standing in it - selects the option, and the main button confirms it, exactly as a
/// card option is answered on the card. The option's row stays in the side list, so the keyboard and the
/// classic rail keep a way to answer it. <see cref="VCardEffectPresentation.SpotOf"/> says how a spot id is read.
/// </para>
/// <para>
/// <b>Statuses are read from the seat's public resources</b> (<c>vcard:burn:backstage:2</c>) and drawn under the
/// spot, where the rules put them; the seat panel does not repeat them as raw keys.
/// </para>
/// </remarks>
public partial class MatchScreen
{
    private readonly Dictionary<(ZoneId Spot, string Token), Label> _spotStatusChips = new();
    private PlayerView? _spotStatusView;

    /// <summary>The status chips shown now, for checks: spot, printed status name, count, visible.</summary>
    public IReadOnlyList<(ZoneId Spot, string Text, bool Visible)> SpotStatusChips =>
        _spotStatusChips.Select(pair => (pair.Key.Spot, pair.Value.Text, pair.Value.Visible)).ToArray();

    /// <summary>The lights of the stage's spots now, for checks.</summary>
    public IReadOnlyDictionary<ZoneId, SpotLight> VCardSpotLights =>
        _world.VCardStage?.SpotLights ?? new Dictionary<ZoneId, SpotLight>();

    /// <summary>Each framed VCard spot's outline on screen, in this screen's coordinates; empty on other tables.</summary>
    public IReadOnlyDictionary<ZoneId, Vector2[]> VCardSpotsOnScreen()
    {
        var result = new Dictionary<ZoneId, Vector2[]>();
        if (_world.VCardStage is not { } stage || !stage.IsVisibleInTree()) return result;
        var area = GetNode<Control>("Arena").Position;
        foreach (var (id, frame) in stage.Frames)
        {
            if (!stage.FrameSizes.TryGetValue(id, out var size) || _camera.IsPositionBehind(frame.GlobalPosition)) continue;
            var half = size / 2;
            result[id] = new[] { new Vector3(-half.X, 0, -half.Y), new Vector3(half.X, 0, -half.Y), new Vector3(half.X, 0, half.Y), new Vector3(-half.X, 0, half.Y) }
                .Select(corner => _camera.UnprojectPosition(frame.ToGlobal(corner)) + area).ToArray();
        }
        return result;
    }

    /// <summary>
    /// A click on the board that hit no card: when it lies in the frame of a spot the open question offers, the
    /// spot's option is selected. True when the click was such an answer.
    /// </summary>
    private bool ChooseVCardSpotAtPointer()
    {
        if (_view is not { } view || _sending || GameplayBlocked || view.PendingDecisions.FirstOrDefault() is not { } decision) return false;
        // The opponent's spots of a status question and (rules version 11) the own free Backstage Spots of the Board Setup.
        var options = VCardStageChoices.QuestionSpots(view, decision);
        if (options.Count == 0 || !GetNode<Control>("BoardInput").GetRect().HasPoint(Pointer)) return false;
        foreach (var (spot, outline) in VCardSpotsOnScreen())
        {
            if (!options.TryGetValue(spot, out var id) || !Geometry2D.IsPointInPolygon(Pointer, outline)) continue;
            ToggleOption(decision, id);
            return true;
        }
        return false;
    }

    /// <summary>The cards standing in the spots the open question offers, and those of the chosen spots.</summary>
    private (HashSet<CardInstanceId> Offered, HashSet<CardInstanceId> Chosen) VCardSpotOccupants(PlayerView view, DecisionView? decision)
    {
        var offered = new HashSet<CardInstanceId>(); var chosen = new HashSet<CardInstanceId>();
        foreach (var (spot, id) in VCardStageChoices.QuestionSpots(view, decision))
            foreach (var card in view.Zones.Where(zone => zone.Zone == spot).SelectMany(zone => zone.Cards))
            {
                offered.Add(card.Id);
                if (_selectedOptions.Contains(id)) chosen.Add(card.Id);
            }
        return (offered, chosen);
    }

    /// <summary>Lights the frames of the spots the open question offers; called with every highlight update.</summary>
    private void RefreshVCardSpotLights(PlayerView view)
    {
        if (_world.VCardStage is not { } stage) return;
        var lights = new Dictionary<ZoneId, SpotLight>();
        if (!_sending && view.Outcome is null)
        {
            foreach (var (spot, id) in VCardStageChoices.QuestionSpots(view, view.PendingDecisions.FirstOrDefault()))
                lights[spot] = _selectedOptions.Contains(id) ? SpotLight.Chosen : SpotLight.Target;
            AddStageChoiceSpotLights(view, lights); // the free spots a hand card's offers name (MatchScreen.VCardStageChoice)
        }
        stage.SetSpotLights(lights);
    }

    /// <summary>Builds the status chips for the current view (once per view) and places them under their spots.</summary>
    private void PositionVCardSpotStatuses()
    {
        if (_fieldLayout is null || _presentation != MatchPresentationProfile.VCard || _view is not { } view)
        {
            foreach (var chip in _spotStatusChips.Values) chip.Visible = false;
            return;
        }
        if (!ReferenceEquals(view, _spotStatusView)) RebuildVCardSpotStatuses(view);
        var area = GetNode<Control>("Arena");
        // The chips of a spot stand side by side, the row in its middle.
        const float between = 4;
        var rows = new Dictionary<ZoneId, float>(); var stacked = new Dictionary<ZoneId, float>();
        foreach (var ((spot, _), chip) in _spotStatusChips)
        {
            chip.Size = chip.GetCombinedMinimumSize();
            rows[spot] = (rows.TryGetValue(spot, out var wide) ? wide + between : 0) + chip.Size.X;
        }
        foreach (var ((spot, _), chip) in _spotStatusChips)
        {
            var slot = _fieldLayout.FirstOrDefault(entry => entry.Id == spot);
            if (slot is null) { chip.Visible = false; continue; }
            // Under the spot, on the edge towards the viewer, so the caption on the far edge stays readable.
            var point = new Vector3(slot.Position.X, .04f, slot.Position.Y + slot.CardScale * HalfCardDepth(slot) + .12f);
            var offset = stacked.TryGetValue(spot, out var used) ? used : 0;
            stacked[spot] = offset + chip.Size.X + between;
            chip.Position = _camera.UnprojectPosition(point) + area.Position - new Vector2(rows[spot] / 2 - offset, 0);
            chip.Visible = !_camera.IsPositionBehind(point) && area.GetRect().Encloses(chip.GetRect());
        }
    }

    private void RebuildVCardSpotStatuses(PlayerView view)
    {
        _spotStatusView = view;
        var wanted = view.Players.SelectMany(player => VCardEffectPresentation.SpotStatuses(player.Id, player.Resources))
            .ToDictionary(status => (status.Spot, status.Token), status => status.Amount);
        foreach (var key in _spotStatusChips.Keys.Where(key => !wanted.ContainsKey(key)).ToArray())
        {
            var old = _spotStatusChips[key]; _fieldLabels.RemoveChild(old); old.QueueFree(); _spotStatusChips.Remove(key);
        }
        foreach (var ((spot, token), amount) in wanted)
        {
            if (!_spotStatusChips.TryGetValue((spot, token), out var chip))
            {
                chip = new Label { Name = $"SpotStatus_{token[VCardEffectPresentation.Prefix.Length..]}_{spot.Owner?.Value}_{spot.Kind}_{spot.Slot}",
                    MouseFilter = MouseFilterEnum.Ignore, AutoTranslateMode = AutoTranslateModeEnum.Disabled };
                chip.AddThemeFontSizeOverride("font_size", 12);
                chip.AddThemeColorOverride("font_color", Colors.White);
                var style = new StyleBoxFlat { BgColor = new Color(token == TCGEngine.Games.VCard.VCardTokens.Burn ? "c4502a" : "7a4fc4"),
                    BorderColor = new Color("03101c"), ContentMarginLeft = 6, ContentMarginRight = 6, ContentMarginTop = 1, ContentMarginBottom = 1 };
                style.SetCornerRadiusAll(5); style.SetBorderWidthAll(1);
                chip.AddThemeStyleboxOverride("normal", style);
                _fieldLabels.AddChild(chip); _spotStatusChips.Add((spot, token), chip);
            }
            // The status keeps the publisher's word; the explanation is the reader's (seen in a tooltip-capable list).
            var name = VCardEffectPresentation.TokenName(token)!;
            chip.Text = amount > 1 ? $"{name.ToUpperInvariant()} ×{amount}" : name.ToUpperInvariant();
            chip.TooltipText = VCardEffectPresentation.TokenHelp(token, UiLocalization.Text);
        }
    }
}
