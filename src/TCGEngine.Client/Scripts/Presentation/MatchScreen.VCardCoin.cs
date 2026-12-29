// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>The match screen's side of the VCard coin throw: gives the stage the table's own view of a coin and tells it what is free.</summary>
public partial class MatchScreen
{
    private VCardCoinThrow? _coinThrow;
    private bool _coinThrowMissing;

    /// <summary>The VCard coin throw as the stage's view of a coin, or null where the table is not the VCard stage (the flat coin shows then).</summary>
    internal VCardCoinThrow? CoinThrowView => _coinThrow;

    private ICoinThrowView? VCardCoinView()
    {
        if (_presentation != MatchPresentationProfile.VCard || _coinThrowMissing || _world.VCardStage is null) return null;
        if (_coinThrow is not null && IsInstanceValid(_world) && _coinThrow.IsAttachedTo(_world)) return _coinThrow;
        try
        {
            _coinThrow = new VCardCoinThrow(_world, _camera, point => _camera.UnprojectPosition(point) + GetNode<Control>("Arena").Position, CoinRectsFree)
            {
                BeatSource = () => _soundscape.Beat,
                Sound = kind => _audio.PlayNow(new(kind)),
                Cheer = near => _world.VCardStage?.Cheer(near),
                FloorLight = coins => _world.VCardStage?.ShowCoins(coins) == true,
                FloorRing = (touch, at, near) => _world.VCardStage?.CoinRing(touch, at, near),
                IsNear = who => _view is not null && who == _view.Viewer,
            };
        }
        catch (Exception error) when (error is NullReferenceException or InvalidCastException or ArgumentException)
        {
            // The coin is decoration: without its scene the flat coin is shown.
            GD.PushError("The VCard coin scene could not be built: " + error.Message);
            _coinThrowMissing = true; _coinThrow = null;
        }
        return _coinThrow;
    }

    /// <summary>Whether coins lying in these rectangles (with room for their words) stay inside the play area and touch nothing the screen draws above the stage.</summary>
    private bool CoinRectsFree(IReadOnlyList<Rect2> rects)
    {
        var area = OutcomeArea();
        var obstacles = OutcomeObstacles();
        return rects.All(rect => area.Encloses(rect) && obstacles.All(obstacle => !obstacle.Rect.Intersects(rect)));
    }
}
