// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;
using TCGEngine.Client.Presentation;
using TCGEngine.Core;
using TCGEngine.Games.VCard;

namespace TCGEngine.Client;

/// <summary>
/// The VCard table check's part for the Worlds' looks: a real match in which the first seat plays a World, what the stage
/// wears then, a World replaced and one gone, the plain fade of reduced motion, a fresh start without the event, the
/// quality levels, ten changes in a row, and pictures of each look from the player's camera.
/// </summary>
/// <remarks>
/// <para>
/// Run alone with <c>--vcard-world-check</c>; <c>--vcard-worlds=fp-229,fp-233</c> names the Worlds to play (default: Sunken
/// City, Molten Outlet, Golden Gates), <c>--vcard-world-sheet</c> pictures only the standing looks (one match per World),
/// <c>--vcard-world-measure</c> adds frame time and video memory per quality.
/// </para>
/// <para>
/// <b>Synthetic where the rules have no move.</b> A World leaves the spot only by an effect the scripted match does not
/// reach; that view is the real one with the spot emptied, applied to the real screen, like the face-down views of
/// <c>VCardTableCheck.Stage</c>.
/// </para>
/// </remarks>
public partial class VCardTableCheck
{
    private async Task CheckWorldLooks()
    {
        var arguments = OS.GetCmdlineUserArgs();
        const string prefix = "--vcard-worlds=";
        var keys = arguments.FirstOrDefault(argument => argument.StartsWith(prefix, StringComparison.Ordinal))?[prefix.Length..].Split(',', StringSplitOptions.RemoveEmptyEntries)
            ?? ["fp-229", "fp-233", "fp-242"];
        const string film = "--vcard-world-film=";
        if (arguments.FirstOrDefault(argument => argument.StartsWith(film, StringComparison.Ordinal)) is { } takes) { await FilmWorlds(takes[film.Length..], keys); return; }
        var sheet = arguments.Contains("--vcard-world-sheet");
        // The table check runs with reduced motion; the looks are judged with motion and at the highest quality.
        World.SetQuality(2, false);
        _screen.OnMotionToggled(false);
        PlayerView? last = null;
        foreach (var key in keys)
        {
            var (engine, before) = await StageBeforeWorld(key);
            var stage = World.VCardStage;
            Check(stage is not null, "worlds: a VCard match draws the VCard stage");
            if (stage is null) return;
            var me = engine.State.Players[0].Id;
            if (!sheet || key == keys[0])
            {
                Check(stage.WorldLookKey is null || stage.WorldLookKey != key, $"worlds {key}: before it is played the stage does not wear it ({stage.WorldLookKey})");
                if (stage.WorldLookKey is null) { await Shot($"world-{key}-0-none"); var (mean, peak, _) = FloorLight(); GD.Print($"VCARD_WORLD: floor none: mean {mean:0.000} p95 {peak:0.000}"); }
            }
            var before3 = CardLight(before);
            // Play the World on the engine, show the view: the change runs as an event.
            var played = PlayWorld(engine, me);
            Check(played, $"worlds {key}: the first seat played the World");
            var events = stage.WorldEvents;
            var view = engine.ViewFor(me);
            _screen.Apply(view);
            await Frames(2);
            for (var wait = 0; wait < 240 && stage.WorldEvents == events; wait++) await Frames(1);
            Check(stage.WorldEvents == events + 1 && stage.WorldLookKey == key, $"worlds {key}: playing it starts the change into its look (events {stage.WorldEvents - events}, look {stage.WorldLookKey})");
            if (!sheet)
            {
                for (var wait = 0; wait < 240 && stage.WorldMoment.Front < 8; wait++) await Frames(1);
                await Shot($"world-{key}-1-wave");
                Check(stage.WorldMoment.Dip > 0 && !stage.WorldMoment.Done, $"worlds {key}: the lights dip while the wave runs ({stage.WorldMoment})");
            }
            for (var wait = 0; wait < 600 && stage.WorldBusy; wait++) await Frames(1);
            await Settle(180);
            Check(stage.WorldMoment.Done && stage.WorldSurroundings is not null && stage.WorldAir.Count > 0,
                $"worlds {key}: its look stands with surroundings and air ({stage.WorldAir.Count} particle systems)");
            Check(stage.WorldScreenShows != "none", $"worlds {key}: the big screens show the World ({stage.WorldScreenShows})");
            await Shot(sheet ? $"sheet-{key}" : $"world-{key}-2-standing");
            CheckFloorLight(key);
            if (_shots is not null && stage.WorldScreenPicture?.GetImage() is { } screen) { screen.SavePng(System.IO.Path.Combine(_shots, $"screen-{key}.png")); screen.Dispose(); }
            if (!sheet) CompareCardLight(before3, CardLight(view), key);
            last = view;
        }
        if (sheet || last is null) return;
        await CheckWorldChanges(last);
        if (OS.GetCmdlineUserArgs().Contains("--vcard-world-measure")) await MeasureWorlds(last);
    }

    /// <summary>A real match for <paramref name="key"/>, played without the World until both stages are busy; the view then is shown.</summary>
    private async Task<(MatchEngine Engine, PlayerView View)> StageBeforeWorld(string key)
    {
        var engine = WorldMatch("vcard:" + key);
        var me = engine.State.Players[0].Id; var foe = engine.State.Players[1].Id;
        for (var step = 0; step < 900 && engine.Outcome is null; step++)
        {
            var view = engine.ViewFor(me);
            if (view.PendingDecisions.Count == 0 && engine.State.PendingDecisions.Count == 0 && BackstageCount(view, me) >= 2 && BackstageCount(view, foe) >= 2
                && engine.State.PriorityPlayer == me && WorldOffer(engine, me) is not null) break;
            if (engine.State.PendingDecisions.Count > 0) { AnswerFirst(engine, engine.State.PendingDecisions[0]); continue; }
            var offers = engine.Rules.GetLegalActions(engine.State, engine.State.PriorityPlayer);
            var chosen = offers.FirstOrDefault(offer => offer.Action is not PassPriorityAction and not ConcedeAction && !(offer.Action is PlayCardAction && VCardWorldLooks.Of(offer.CardName) is not null))
                ?? offers.First(offer => offer.Action is PassPriorityAction);
            Submit(engine, chosen.Action);
        }
        var shown = engine.ViewFor(me);
        await Show(shown);
        await Settle(60);
        return (engine, shown);
    }

    private static LegalAction? WorldOffer(MatchEngine engine, PlayerId me) =>
        engine.Rules.GetLegalActions(engine.State, me).FirstOrDefault(offer => offer.Action is PlayCardAction && VCardWorldLooks.Of(offer.CardName) is not null);

    private bool PlayWorld(MatchEngine engine, PlayerId me)
    {
        if (WorldOffer(engine, me) is not { } offer) return false;
        Submit(engine, offer.Action);
        for (var step = 0; step < 20 && engine.State.PendingDecisions.Count > 0; step++) AnswerFirst(engine, engine.State.PendingDecisions[0]);
        return VCardWorldLooks.InPlay(engine.ViewFor(me)) is not null;
    }

    private async Task Settle(int frames) => await Frames(frames);

    // ------------------------------------------------------------------ readability

    /// <summary>Mean luminance of each card body on screen, and of a band round it, from the frame now drawn.</summary>
    private Dictionary<long, (Rect2 Rect, float Inside, float Beside)> CardLight(PlayerView view)
    {
        using var image = GetViewport().GetTexture().GetImage();
        var result = new Dictionary<long, (Rect2, float, float)>();
        // The rects are in the window's content units; the picture may be larger (content scale).
        var scale = image.GetWidth() / GetViewport().GetVisibleRect().Size.X;
        foreach (var entry in _screen.TableCardsOnScreen())
        {
            var shown = entry["rect"].AsRect2();
            var rect = new Rect2(shown.Position * scale, shown.Size * scale);
            if (rect.Size.X < 20 || rect.Size.Y < 20) continue;
            float Mean(Rect2 area, Rect2? hole)
            {
                double sum = 0; var count = 0;
                for (var y = (int)area.Position.Y; y < (int)area.End.Y; y += 3)
                    for (var x = (int)area.Position.X; x < (int)area.End.X; x += 3)
                    {
                        if (x < 0 || y < 0 || x >= image.GetWidth() || y >= image.GetHeight() || hole is { } h && h.HasPoint(new Vector2(x, y))) continue;
                        var c = image.GetPixel(x, y); sum += .2126 * c.R + .7152 * c.G + .0722 * c.B; count++;
                    }
                return count == 0 ? 0 : (float)(sum / count);
            }
            result[entry["id"].AsInt64()] = (rect, Mean(rect.Grow(-4), null), Mean(rect.Grow(14), rect.Grow(2)));
        }
        return result;
    }

    private void CompareCardLight(Dictionary<long, (Rect2 Rect, float Inside, float Beside)> before, Dictionary<long, (Rect2 Rect, float Inside, float Beside)> after, string key)
    {
        var same = before.Keys.Where(id => after.TryGetValue(id, out var now) && now.Rect.Position.DistanceTo(before[id].Rect.Position) < 3).ToArray();
        if (same.Length == 0) { Check(false, $"worlds {key}: cards to compare before and after the World"); return; }
        var inside = same.Average(id => after[id].Inside - before[id].Inside);
        var contrastBefore = same.Average(id => before[id].Inside - before[id].Beside);
        var contrastAfter = same.Average(id => after[id].Inside - after[id].Beside);
        GD.Print($"VCARD_WORLD: light {key}: {same.Length} cards, inside {same.Average(id => before[id].Inside):0.000} -> {same.Average(id => after[id].Inside):0.000}, " +
                 $"beside {same.Average(id => before[id].Beside):0.000} -> {same.Average(id => after[id].Beside):0.000}, contrast {contrastBefore:0.000} -> {contrastAfter:0.000}");
        Check(Math.Abs(inside) < .03f, $"worlds {key}: the cards read as before (their own light moved by {inside:+0.000;-0.000})");
        var beside = same.Average(id => after[id].Beside - before[id].Beside);
        Check(Math.Abs(beside) < .05f, $"worlds {key}: the floor beside the cards stays calm (its light moved by {beside:+0.000;-0.000}, contrast {contrastBefore:0.000} -> {contrastAfter:0.000})");
    }


    /// <summary>
    /// Mean and 95th-percentile display luminance of the open deck in the frame now drawn: points of the floor projected
    /// through the real camera, away from every spot's frame and from the panels and the hand over the table.
    /// </summary>
    private (float Mean, float Peak, int Points) FloorLight()
    {
        var stage = World.VCardStage!;
        using var image = GetViewport().GetTexture().GetImage();
        var scale = image.GetWidth() / GetViewport().GetVisibleRect().Size.X;
        var arena = _screen.GetNode<Control>("Arena"); var port = _screen.GetNode<SubViewport>("Arena/Viewport");
        var stretch = arena.Size / new Vector2(port.Size.X, port.Size.Y);
        var covered = new[] { "Player", "Opponent", "Rail" }.Select(name => _screen.GetNodeOrNull<Control>(name)).OfType<Control>().Where(panel => panel.Visible)
            .Select(panel => panel.GetGlobalRect().Grow(6)).ToList();
        var hand = GetViewport().GetVisibleRect().Size.Y * .80f;
        var values = new List<float>();
        for (var x = -8.2f; x <= 8.2f; x += .3f)
            for (var z = -6.1f; z <= 6.1f; z += .3f)
            {
                if (Math.Abs(x) + Math.Abs(z) > 13.2f) continue;
                if (stage.Frames.Any(pair => stage.FrameSizes.TryGetValue(pair.Key, out var size)
                    && Math.Abs(pair.Value.Position.X - x) < size.X / 2 + .45f && Math.Abs(pair.Value.Position.Z - z) < size.Y / 2 + .45f)) continue;
                var world = new Vector3(x, 0, z);
                if (Camera.IsPositionBehind(world)) continue;
                var at = arena.GetGlobalRect().Position + Camera.UnprojectPosition(world) * stretch;
                if (at.Y > hand || covered.Any(rect => rect.HasPoint(at))) continue;
                var px = (int)(at.X * scale); var py = (int)(at.Y * scale);
                if (px < 0 || py < 0 || px >= image.GetWidth() || py >= image.GetHeight()) continue;
                var c = image.GetPixel(px, py); values.Add(.2126f * c.R + .7152f * c.G + .0722f * c.B);
            }
        if (values.Count == 0) return (0, 0, 0);
        values.Sort();
        return (values.Average(), values[(int)(values.Count * .95f)], values.Count);
    }

    /// <summary>The open floor stays clearly darker than the cards: its mean display luminance at most .3 (the bare stage has .19).</summary>
    private void CheckFloorLight(string key)
    {
        var (mean, peak, points) = FloorLight();
        GD.Print($"VCARD_WORLD: floor {key}: mean {mean:0.000} p95 {peak:0.000} ({points} points)");
        Check(points > 200 && mean <= .3f, $"worlds {key}: the open floor stays darker than the cards (mean {mean:0.000}, p95 {peak:0.000})");
    }

    // ------------------------------------------------------------------ changes

    /// <summary>The view with another World (or none) on the spot: the same card renamed, applied to the real screen.</summary>
    private static PlayerView WithWorld(PlayerView view, VCardWorldEntry? world)
    {
        var spot = view.Zones.First(zone => zone.Zone.Kind == ZoneKind.WorldZone);
        if (world is null) return Reshaped(view, view.Zones.Select(zone => zone == spot ? zone with { Cards = [], Count = 0 } : zone).ToArray());
        var ids = spot.Cards.Select(card => card.Id).ToHashSet();
        return Reshaped(view,
            view.Zones.Select(zone => zone == spot ? zone with { Cards = zone.Cards.Select(card => card with { Name = world.Name }).ToArray() } : zone).ToArray(),
            view.AllKnownCards.Select(card => ids.Contains(card.Id) ? card with { Name = world.Name, SetCode = world.Key[..2].ToUpperInvariant(), CollectorNumber = world.Key[3..] } : card).ToArray());
    }

    /// <summary>The view with other zones and known cards: a copy of every other field (PlayerView is a class with init-only members).</summary>
    private static PlayerView Reshaped(PlayerView view, IReadOnlyList<ZoneView> zones, IReadOnlyList<CardView>? known = null)
    {
        var copy = (PlayerView)typeof(object).GetMethod("MemberwiseClone", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.Invoke(view, null)!;
        typeof(PlayerView).GetProperty(nameof(PlayerView.Zones))!.SetValue(copy, zones);
        if (known is not null) typeof(PlayerView).GetProperty(nameof(PlayerView.AllKnownCards))!.SetValue(copy, known);
        return copy;
    }

    private async Task CheckWorldChanges(PlayerView view)
    {
        var stage = World.VCardStage!;
        var first = VCardWorldLooks.InPlay(view)!;
        // Discarded: over to no World; the stage is the stage of today again.
        var events = stage.WorldEvents;
        _screen.Apply(WithWorld(view, null));
        for (var wait = 0; wait < 400 && (stage.WorldBusy || stage.WorldEvents == events); wait++) await Frames(1);
        await Settle(10);
        Check(stage.WorldLookKey is null && stage.WorldSurroundings is null && stage.WorldScreenShows == "none" && stage.WorldEvents == events + 1,
            $"worlds: a World gone takes its look with it as an event ({stage.WorldLookKey}, {stage.WorldScreenShows})");
        await Shot("world-3-gone");

        // Replaced by another World.
        var next = VCardWorldLooks.All.First(world => world.Key == "aw-216");
        _screen.Apply(WithWorld(view, first));
        for (var wait = 0; wait < 400 && stage.WorldBusy; wait++) await Frames(1);
        _screen.Apply(WithWorld(view, next));
        for (var wait = 0; wait < 400 && stage.WorldBusy; wait++) await Frames(1);
        Check(stage.WorldLookKey == next.Key, $"worlds: a World replaced changes over to the next look ({stage.WorldLookKey})");

        // A fresh start (joining, reconnecting, a replay seek): the look stands at once.
        events = stage.WorldEvents;
        stage.ApplyWorld(WithWorld(view, first), instant: true);
        await Frames(3);
        Check(stage.WorldLookKey == first.Key && stage.WorldEvents == events && stage.WorldMoment.Done, "worlds: a fresh start shows the look at once, without the event");

        // Reduced motion: a plain fade, no wave, resting air.
        _screen.OnMotionToggled(true);
        await Frames(3);
        _screen.Apply(WithWorld(view, next));
        for (var wait = 0; wait < 120 && stage.WorldEvents == events; wait++) await Frames(1);
        await Frames(6);
        var plain = stage.WorldMoment;
        Check(float.IsPositiveInfinity(plain.Front) && plain.Dip == 0, $"worlds: with reduced motion the change is a plain fade ({plain})");
        for (var wait = 0; wait < 400 && stage.WorldBusy; wait++) await Frames(1);
        Check(stage.WorldAir.All(air => air.SpeedScale == 0), "worlds: with reduced motion the air rests");
        await Shot("world-4-reduced");
        _screen.OnMotionToggled(false);
        await Frames(3);

        // Ten changes in a row do not grow what the stage keeps.
        await Settle(30);
        var memory = Performance.GetMonitor(Performance.Monitor.MemoryStatic); var video = Performance.GetMonitor(Performance.Monitor.RenderVideoMemUsed);
        var nodes = Performance.GetMonitor(Performance.Monitor.ObjectNodeCount);
        var round = new[] { "fp-229", "fp-233", "fp-242", "aw-213", "dc-249", "aw-227", "fp-235", "aw-220", "dc-246", "aw-216" };
        foreach (var key in round)
        {
            _screen.Apply(WithWorld(view, VCardWorldLooks.All.First(world => world.Key == key)));
            for (var wait = 0; wait < 600 && stage.WorldBusy; wait++) await Frames(1);
        }
        for (var wait = 0; wait < 600 && stage.WorldBusy; wait++) await Frames(1);
        await Settle(60);
        var memoryAfter = Performance.GetMonitor(Performance.Monitor.MemoryStatic); var videoAfter = Performance.GetMonitor(Performance.Monitor.RenderVideoMemUsed);
        var nodesAfter = Performance.GetMonitor(Performance.Monitor.ObjectNodeCount);
        GD.Print($"VCARD_WORLD: ten changes: memory {memory / 1048576:0.0} -> {memoryAfter / 1048576:0.0} MiB, video {video / 1048576:0.0} -> {videoAfter / 1048576:0.0} MiB, nodes {nodes} -> {nodesAfter}, looks kept {stage.WorldLooksKept}");
        Check(stage.WorldLooksKept <= 3, $"worlds: the stage keeps only the looks it needs ({stage.WorldLooksKept})");
        Check(nodesAfter - nodes < 40, $"worlds: ten changes leave no nodes behind ({nodes} -> {nodesAfter})");
        Check(videoAfter - video < 24 * 1048576, $"worlds: ten changes do not grow video memory ({video / 1048576:0.0} -> {videoAfter / 1048576:0.0} MiB)");
    }

    // ------------------------------------------------------------------ cost

    private async Task MeasureWorlds(PlayerView view)
    {
        var stage = World.VCardStage!;
        var port = GetViewport().GetViewportRid();
        RenderingServer.ViewportSetMeasureRenderTime(port, true);
        var arena = _screen.GetNode<SubViewport>("Arena/Viewport");
        var inner = arena.GetViewportRid();
        RenderingServer.ViewportSetMeasureRenderTime(inner, true);
        foreach (var quality in new[] { 0, 1, 2 })
            foreach (var key in new string?[] { null, "fp-229", "fp-233", "fp-242" })
            {
                World.SetQuality(quality, false);
                _screen.Apply(WithWorld(view, key is null ? null : VCardWorldLooks.All.First(world => world.Key == key)));
                for (var wait = 0; wait < 600 && stage.WorldBusy; wait++) await Frames(1);
                await Settle(90);
                double gpu = 0, cpu = 0, frame = 0; const int samples = 120;
                var start = Time.GetTicksUsec();
                for (var i = 0; i < samples; i++)
                {
                    await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                    gpu += RenderingServer.ViewportGetMeasuredRenderTimeGpu(inner) + RenderingServer.ViewportGetMeasuredRenderTimeGpu(port);
                    cpu += RenderingServer.ViewportGetMeasuredRenderTimeCpu(inner) + RenderingServer.ViewportGetMeasuredRenderTimeCpu(port);
                }
                frame = (Time.GetTicksUsec() - start) / 1000.0 / samples;
                var video = Performance.GetMonitor(Performance.Monitor.RenderVideoMemUsed) / 1048576;
                var draws = Performance.GetMonitor(Performance.Monitor.RenderTotalDrawCallsInFrame);
                GD.Print($"VCARD_WORLD: measure quality {quality} look {key ?? "none"}: gpu {gpu / samples:0.00} ms, cpu {cpu / samples:0.00} ms, frame {frame:0.00} ms, video {video:0.0} MiB, draws {draws}");
                if (quality == 2 && key is "fp-229") await Shot("measure-q2-fp-229");
                if (quality == 0 && key is "fp-229") await Shot("measure-q0-fp-229");
            }
        World.SetQuality(2, false);
    }

    /// <summary>A real match whose first seat holds <paramref name="world"/> in its opening hand.</summary>
    private MatchEngine WorldMatch(string world)
    {
        var (mine, theirs) = VCardTableScenario.WorldDecks(world);
        var decks = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal) { ["looks-mine"] = mine, ["looks-theirs"] = theirs };
        var engine = new MatchEngine(new MatchConfig
        {
            Players = [new PlayerConfig { DisplayName = "Du", DeckListId = "looks-mine" }, new PlayerConfig { DisplayName = "Gegner", DeckListId = "looks-theirs" }],
            Options = new Dictionary<string, string>
            {
                ["format"] = VCardFormat.Standard.Name, [VCardRules.StackedLibraryKey] = "true", [VCardRules.StartingPlayerKey] = "0",
            },
        }, new VCardRules(VCardCatalog.Load(), decks), decks, seed: VCardTableScenario.Seed);
        ResyncHud(engine.ViewFor(engine.State.Players[0].Id));
        return engine;
    }
}
