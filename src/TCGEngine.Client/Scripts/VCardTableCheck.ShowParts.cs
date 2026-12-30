// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Presentation;
using TCGEngine.Core;
using TCGEngine.Games.VCard;

namespace TCGEngine.Client;

public partial class VCardTableCheck
{
    /// <summary>The show's parts beyond the floor: <c>burn</c>, the statuses round the cards.</summary>
    private async Task StageShowPart(string part, MatchEngine engine, PlayerView view)
    {
        switch (part)
        {
            case "burn": await BurnSeries(view); break;
            case "points": await PointsSeries(engine); break; // VCardTableCheck.Points
            default: await Frames(1); Check(false, $"show: no part named '{part}'"); break;
        }
    }

    /// <summary>The view with these spot statuses on its seats' public resources (and no other spot status).</summary>
    private static PlayerView WithStatuses(PlayerView view, params (ZoneId Spot, string Token, int Amount)[] statuses)
    {
        var players = view.Players.Select(player =>
        {
            var resources = player.Resources.Where(pair => !VCardEffectPresentation.IsSpotStatusKey(pair.Key)).ToDictionary(pair => pair.Key, pair => pair.Value);
            foreach (var (spot, token, amount) in statuses.Where(status => status.Spot.Owner == player.Id)) resources[VCardTokens.SpotKey(token, spot)] = amount;
            return player with { Resources = resources };
        }).ToArray();
        var copy = Reshaped(view, view.Zones);
        typeof(PlayerView).GetProperty(nameof(PlayerView.Players))!.SetValue(copy, players);
        return copy;
    }

    private async Task BurnSeries(PlayerView view)
    {
        var stage = World.VCardStage!;
        var me = view.Viewer; var foe = view.Players.First(player => player.Id != me).Id;
        var reduced = OS.GetCmdlineUserArgs().Contains("--stage-reduced");
        var moves = !reduced && World.Quality > 0;
        await Move(new Vector2(6, 6));
        _screen.Apply(WithStatuses(view)); await Frames(40);
        await Shot("burn-00-none");

        // Burn 1 comes onto the viewer's Active VTuber: the flare.
        var flares = stage.StatusFlares;
        _screen.Apply(WithStatuses(view, (VCardRules.ActiveSpot(me), VCardTokens.Burn, 1)));
        foreach (var (wait, name) in new[] { (2, "a"), (8, "b"), (14, "c"), (30, "d"), (60, "e") }) { await Frames(wait); await Shot($"burn-01-flare-{name}"); }
        Check(stage.StatusSigns.TryGetValue(VCardRules.ActiveSpot(me), out var first) && first.Burn == 1, "statuses: the Active Spot with Burn 1 carries a sign");
        Check(stage.StatusFlares == flares + (moves ? 1 : 0), $"statuses: Burn that comes flares once, not while the stage stands still ({stage.StatusFlares - flares})");

        // Burn 3 against Burn 1, on an Active Spot and Backstage, on both sides.
        var levels = WithStatuses(view, (VCardRules.ActiveSpot(me), VCardTokens.Burn, 3), (VCardRules.BackstageSlot(me, 0), VCardTokens.Burn, 1),
            (VCardRules.BackstageSlot(foe, 1), VCardTokens.Burn, 3), (VCardRules.ActiveSpot(foe), VCardTokens.Burn, 1));
        _screen.Apply(levels); await Frames(70);
        await Shot("burn-02-levels");
        Check(stage.StatusLights == (ClientPreferences.SteadyLights || World.Quality == 0 ? 0 : 4),
            $"statuses: a warm light per burning spot, none where the lights stay steady ({stage.StatusLights}, steady {ClientPreferences.SteadyLights})");
        await CompareCards(stage, "levels", reduced);

        // Fracture alone, and both on one spot.
        var cracks = WithStatuses(view, (VCardRules.ActiveSpot(foe), VCardTokens.Fracture, 1), (VCardRules.BackstageSlot(foe, 2), VCardTokens.Fracture, 2),
            (VCardRules.BackstageSlot(foe, 2), VCardTokens.Burn, 2), (VCardRules.ActiveSpot(me), VCardTokens.Burn, 1), (VCardRules.ActiveSpot(me), VCardTokens.Fracture, 1));
        _screen.Apply(cracks); await Frames(70);
        await Shot("burn-03-fracture");
        Check(stage.StatusSigns.GetValueOrDefault(VCardRules.BackstageSlot(foe, 2)) == new StatusSign(2, 2), "statuses: Burn and Fracture together on one spot");
        await CompareCards(stage, "fracture", reduced);

        // Everything removed: smoke, then nothing.
        var smokes = stage.StatusSmokes;
        _screen.Apply(WithStatuses(view));
        foreach (var (wait, name) in new[] { (2, "a"), (12, "b"), (24, "c"), (36, "d"), (60, "e") }) { await Frames(wait); await Shot($"burn-04-smoke-{name}"); }
        Check(stage.StatusSmokes == smokes + (moves ? 2 : 0), $"statuses: each Burn that goes smokes once, not while the stage stands still ({stage.StatusSmokes - smokes})");
        await Frames(60);
        Check(stage.StatusSigns.Count == 0 && stage.StatusLights == 0, "statuses: once the smoke has risen nothing is left");

        // Under a World.
        if (_showEngine is { } engine && PlayWorld(engine, engine.State.Players[0].Id))
        {
            var played = engine.ViewFor(engine.State.Players[0].Id);
            _screen.Apply(WithStatuses(played, (VCardRules.ActiveSpot(me), VCardTokens.Burn, 2), (VCardRules.ActiveSpot(foe), VCardTokens.Fracture, 1)));
            for (var wait = 0; wait < 600 && stage.WorldBusy; wait++) await Frames(1);
            await Frames(120);
            await Shot("burn-05-world");
            await CompareCards(stage, "world", reduced);
        }
    }

    /// <summary>
    /// The cards in two pictures of the same scene, with and without the signs: they must be equal. Which pixels are cards
    /// is measured: a third picture without any card tells them, inside the outline of each printed face. Time stands still
    /// meanwhile, and a difference of one step in 255 is the light's rounding.
    /// </summary>
    private async Task CompareCards(VCardStage3D stage, string name, bool reduced)
    {
        var cards = new List<CardActor3D>();
        void Find(Node node) { if (node is CardActor3D card && card.Visible) cards.Add(card); foreach (var child in node.GetChildren()) Find(child); }
        Find(World);
        async Task<Image> Picture(bool hidden, bool noCards = false)
        {
            stage.StatusesHidden = hidden;
            foreach (var card in cards) card.Visible = !noCards;
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            return GetViewport().GetTexture().GetImage();
        }
        // Time stands still for the pictures: the audience and the flames move on otherwise, and their pixels count as cards.
        var pace = Engine.TimeScale; Engine.TimeScale = 0;
        // Without the glow: a flame at a card's corner shines a few steps of 255 over it, which is light and nothing drawn on the card.
        var surroundings = Camera.GetWorld3D().Environment ?? Camera.Environment; var glow = surroundings.GlowEnabled; surroundings.GlowEnabled = false;
        await Picture(false); using var with = await Picture(false); using var without = await Picture(true); using var again = await Picture(true);
        using var bare = await Picture(true, noCards: true);
        foreach (var card in cards) card.Visible = true;
        stage.StatusLightsHidden = true;
        using var unlit = await Picture(false);
        stage.StatusLightsHidden = false; stage.StatusesHidden = false; Engine.TimeScale = pace; surroundings.GlowEnabled = glow;
        int w = with.GetWidth(), h = with.GetHeight();
        // Only the printed faces: a card's soft shadow vanishes with it as well, and the flames on the floor belong into it.
        var onFace = new bool[w * h];
        foreach (var card in cards)
        {
            var corners = card.HitCorners; var middle = (corners[0] + corners[1] + corners[2] + corners[3]) / 4;
            var outline = corners.Select(corner => GetViewport().GetFinalTransform() * _screen.GetGlobalTransformWithCanvas()
                * (Camera.UnprojectPosition(card.ToGlobal(middle + (corner - middle) * .97f)) + _screen.GetNode<Control>("Arena").Position)).ToArray();
            for (var y = (int)Math.Max(0, outline.Min(p => p.Y)); y < Math.Min(h, outline.Max(p => p.Y)); y++)
                for (var x = (int)Math.Max(0, outline.Min(p => p.X)); x < Math.Min(w, outline.Max(p => p.X)); x++)
                    if (Geometry2D.IsPointInPolygon(new Vector2(x + .5f, y + .5f), outline)) onFace[y * w + x] = true;
        }
        var face = new bool[w * h];
        for (var y = 0; y < h; y++)
            for (var x = 0; x < w; x++)
                face[y * w + x] = onFace[y * w + x] && without.GetPixel(x, y) != bare.GetPixel(x, y) && without.GetPixel(x, y) == again.GetPixel(x, y);
        // Two pixels in: the card's own outline is drawn smooth over what lies beside it.
        var inner = new bool[w * h]; var pixels = 0;
        for (var y = 2; y < h - 2; y++)
            for (var x = 2; x < w - 2; x++)
            {
                var all = true;
                for (var dy = -2; dy <= 2 && all; dy++) for (var dx = -2; dx <= 2 && all; dx++) all = face[(y + dy) * w + x + dx];
                if (all) { inner[y * w + x] = true; pixels++; }
            }
        // How far a pixel lies inside its card's face, up to 8: a difference only at the rim is light spilling over the edge.
        int Depth(int x, int y)
        {
            for (var r = 3; r <= 8; r++)
                for (var d = -r; d <= r; d++)
                    if (!Face(x + d, y - r) || !Face(x + d, y + r) || !Face(x - r, y + d) || !Face(x + r, y + d)) return r;
            return 9;
            bool Face(int px, int py) => px >= 0 && py >= 0 && px < w && py < h && face[py * w + px];
        }
        int worst = 0, deep = 0;
        int Differ(Image a, Image b)
        {
            var count = 0;
            for (var y = 0; y < h; y++)
                for (var x = 0; x < w; x++)
                    if (inner[y * w + x] && a.GetPixel(x, y) != b.GetPixel(x, y))
                    {
                        count++;
                        if (!ReferenceEquals(a, with) || !ReferenceEquals(b, without)) continue;
                        Color p = a.GetPixel(x, y), q = b.GetPixel(x, y);
                        worst = Math.Max(worst, (int)MathF.Round(255 * Math.Max(Math.Abs(p.R - q.R), Math.Max(Math.Abs(p.G - q.G), Math.Abs(p.B - q.B)))));
                        if (Depth(x, y) > 6) deep++;
                    }
            return count;
        }
        var signs = Differ(with, without);
        GD.Print($"STAGE_SHOW: cards {name}: the largest difference is {worst} of 255; {deep} differing pixels lie more than six pixels inside a face"); var still = Differ(without, again); var sheets = Differ(unlit, without);
        GD.Print($"STAGE_SHOW: cards {name}: {cards.Count} cards, {pixels} pixels of their faces; with against without signs {signs} differ, the sheets alone {sheets}, two frames without {still}");
        if (_shots is not null)
        {
            using var marked = (Image)with.Duplicate();
            for (var y = 0; y < h; y++)
                for (var x = 0; x < w; x++)
                    if (inner[y * w + x] && with.GetPixel(x, y) != without.GetPixel(x, y)) marked.SetPixel(x, y, Colors.Magenta);
                    else if (inner[y * w + x] && (x + y) % 6 == 0) marked.SetPixel(x, y, Colors.Lime);
            marked.SavePng(System.IO.Path.Combine(_shots, $"cards-{name}.png"));
        }
        Check(pixels > 20000 && still == 0 && worst <= 1, $"statuses {name}: the printed faces look the same with and without the signs (at most {worst} of 255 on {pixels} pixels)");
    }
}
