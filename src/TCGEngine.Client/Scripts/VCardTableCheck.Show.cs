// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Presentation;
using TCGEngine.Core;

namespace TCGEngine.Client;

/// <summary>
/// The VCard table check's show half (<c>--vcard-stage-show=&lt;parts&gt;</c>): picture series of the floor's water, and
/// what the floor costs at every quality. The cost part reads only what every build of the stage has, so the same file
/// measures an older build against this one.
/// </summary>
public partial class VCardTableCheck
{
    private async Task StageShow(string parts)
    {
        var arguments = OS.GetCmdlineUserArgs();
        const string level = "--stage-quality=";
        var quality = int.TryParse(arguments.FirstOrDefault(argument => argument.StartsWith(level, StringComparison.Ordinal))?[level.Length..], out var asked) ? asked : 3;
        var reduced = arguments.Contains("--stage-reduced");
        var (engine, view) = await StageBeforeWorld("fp-229");
        _showEngine = engine;
        World.SetQuality(quality, reduced);
        _screen.OnMotionToggled(reduced);
        await Settle(30);
        foreach (var part in parts.Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            switch (part)
            {
                case "water": await WaterSeries(view, "water", worlds: false); break;
                case "worlds": await WaterSeries(view, "world", worlds: true); break;
                case "cost": await FloorCost(); break;
                default: await StageShowPart(part, engine, view); break;
            }
        }
    }

    private MatchEngine? _showEngine;


    /// <summary>A point of the screen for a point of the table.</summary>
    private Vector2 Over(float x, float z) => OnScreen(x, z);

    /// <summary>
    /// A shot, and with <c>--stage-water-pair</c> a second one in the very next frame without the water: their difference is
    /// what the water adds (the rest of the floor moves too slowly to show in one frame).
    /// </summary>
    private async Task WaterShot(string name)
    {
        await Shot(name);
        if (!OS.GetCmdlineUserArgs().Contains("--stage-water-pair") || World.VCardStage is not { } stage) return;
        stage.WaterHidden = true;
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        using (var image = GetViewport().GetTexture().GetImage()) image.SavePng(System.IO.Path.Combine(_shots!, name + "-dry.png"));
        stage.WaterHidden = false;
    }

    /// <summary>A stroke over the table along <paramref name="way"/>, one pointer event a frame, shots every <paramref name="every"/> frames.</summary>
    private async Task Stroke(IReadOnlyList<Vector2> way, int frames, string name, int every, int first = 0)
    {
        for (var frame = 0; frame <= frames; frame++)
        {
            var part = frame / (float)frames * (way.Count - 1);
            var index = Math.Min((int)part, way.Count - 2);
            var at = way[index].Lerp(way[index + 1], part - index);
            await Move(Over(at.X, at.Y));
            if (every > 0 && frame % every == 0) await WaterShot($"{name}-{first + frame / every:00}");
        }
    }

    private async Task WaterSeries(PlayerView view, string name, bool worlds)
    {
        var stage = World.VCardStage!;
        if (!worlds)
        {
            // A sweep from the far left over the middle line to the near right, then a rest, then a slow stroke along the line.
            await Move(new Vector2(6, 6)); await Frames(90);
            // Over open floor only: a card under the pointer opens its reading panel.
            await Stroke([new(-7.5f, 3.05f), new(7.2f, 3.05f)], 40, name, 5);
            for (var i = 0; i < 3; i++) { await Frames(10); await WaterShot($"{name}-{9 + i:00}"); }
            await Stroke([new(6.6f, -3.2f), new(6.6f, 3.0f)], 30, name, 5, 12);
            await Stroke([new(-4.4f, 0), new(3.6f, 0)], 50, name, 10, 19);
            for (var i = 0; i < 3; i++) { await Frames(20); await WaterShot($"{name}-{25 + i:00}"); }
            GD.Print($"STAGE_SHOW: water {stage.Water?.Width}x{stage.Water?.Height} peak {stage.Water?.MaxHeight:0.000} asleep {stage.Water?.Asleep}");
            var floorMesh = stage.GetNode<MeshInstance3D>("Floor");
            for (var i = 0; i < floorMesh.Mesh.GetSurfaceCount(); i++)
                if (floorMesh.GetSurfaceOverrideMaterial(i) is ShaderMaterial m)
                {
                    if (m.GetShaderParameter("water_map").As<Texture2D>() is { } map && _shots is not null) { using var pic = map.GetImage(); pic.SavePng(System.IO.Path.Combine(_shots, "water-map.png")); }
                    GD.Print($"STAGE_SHOW: surface {i} water {m.GetShaderParameter("water")} map {m.GetShaderParameter("water_map")} answering {m.GetShaderParameter("answering")} half {m.GetShaderParameter("water_half")} shader {m.Shader?.ResourcePath}");
                }
            await Move(new Vector2(6, 6)); await Frames(30); await Shot($"{name}-28");
            // A spot that answers the open question, under the pointer after a stroke: it stays clearly lit.
            var spot = stage.Frames.First(pair => pair.Key.Kind == ZoneKind.Backstage && pair.Value.Position.Z > 0).Key; var place = stage.Frames[spot].Position;
            var lights = stage.SpotLights;
            stage.SetSpotLights(new Dictionary<ZoneId, SpotLight> { [spot] = SpotLight.Target });
            await Stroke([new(place.X - 4, place.Z - 2.5f), new(place.X, place.Z)], 24, name, 0);
            await Frames(6); await Shot($"{name}-21-spot");
            stage.SetSpotLights(lights);
            for (var wait = 0; wait < 900 && stage.Water is { Asleep: false }; wait++) await Frames(1);
            Check(stage.Water is null or { Asleep: true }, $"show: the water sleeps once the pointer has left ({stage.Water?.MaxHeight})");
            return;
        }
        // A World on its spot first: the looks below take its place.
        var engine = _showEngine!;
        Check(PlayWorld(engine, engine.State.Players[0].Id), "show: the first seat played a World");
        var played = engine.ViewFor(engine.State.Players[0].Id);
        foreach (var key in new[] { "fp-229", "fp-233", "fp-242", "aw-216" })
        {
            _screen.Apply(WithWorld(played, VCardWorldLooks.All.First(world => world.Key == key)));
            for (var wait = 0; wait < 600 && stage.WorldBusy; wait++) await Frames(1);
            await Settle(150);
            Check(stage.WorldLookKey == key, $"show: the stage wears {key} ({stage.WorldLookKey})");
            await Move(new Vector2(6, 6)); await Frames(60);
            await Stroke([new(6.6f, -3.2f), new(6.6f, 3.0f)], 30, $"{name}-{key}", 10);
            await Stroke([new(-4.4f, 0), new(3.6f, 0)], 30, $"{name}-{key}", 10, 4);
        }
        _screen.Apply(view);
        for (var wait = 0; wait < 600 && stage.WorldBusy; wait++) await Frames(1);
    }

    /// <summary>
    /// GPU and CPU time of the table while the pointer strokes the floor, at every quality, in changing order; the minimum
    /// per quality is what counts (the GPU jumps between two speeds on this machine).
    /// </summary>
    private async Task FloorCost()
    {
        var stage = World.VCardStage!;
        var port = GetViewport().GetViewportRid(); var inner = _screen.GetNode<SubViewport>("Arena/Viewport").GetViewportRid();
        RenderingServer.ViewportSetMeasureRenderTime(port, true); RenderingServer.ViewportSetMeasureRenderTime(inner, true);
        var cost = stage.GetType().GetProperty("WaterCost");
        var upload = stage.GetType().GetProperty("WaterUploadMicroseconds");
        var best = new Dictionary<int, (double Gpu, double Cpu, double Step)>();
        foreach (var quality in new[] { 0, 1, 2, 3, 3, 2, 1, 0, 1, 3, 0, 2, 2, 0, 3, 1 })
        {
            World.SetQuality(quality, false);
            await Move(new Vector2(6, 6)); await Settle(45);
            var before = cost?.GetValue(stage) is ValueTuple<long, double> was ? was : (0L, 0d);
            var sent = upload?.GetValue(stage) is double began ? began : 0;
            double gpu = 0, cpu = 0; const int samples = 150;
            for (var i = 0; i < samples; i++)
            {
                var angle = i * .09f;
                await Move(Over(5.5f * Mathf.Cos(angle), 3.2f * Mathf.Sin(angle * 1.3f)));
                gpu += RenderingServer.ViewportGetMeasuredRenderTimeGpu(inner) + RenderingServer.ViewportGetMeasuredRenderTimeGpu(port);
                cpu += RenderingServer.ViewportGetMeasuredRenderTimeCpu(inner) + RenderingServer.ViewportGetMeasuredRenderTimeCpu(port);
            }
            var after = cost?.GetValue(stage) is ValueTuple<long, double> now ? now : (0L, 0d);
            var step = after.Item1 > before.Item1 ? (after.Item2 - before.Item2) / (after.Item1 - before.Item1) : 0;
            var sending = (upload?.GetValue(stage) is double ended ? ended : 0) - sent;
            GD.Print($"STAGE_COST: quality {quality} gpu {gpu / samples:0.000} ms render-cpu {cpu / samples:0.000} ms water {after.Item1 - before.Item1} steps {step:0.0} us/step, of it {sending / samples:0.0} us/frame for the picture");
            var mine = (gpu / samples, cpu / samples, step);
            best[quality] = best.TryGetValue(quality, out var old) ? (Math.Min(old.Gpu, mine.Item1), Math.Min(old.Cpu, mine.Item2), old.Step == 0 ? step : step == 0 ? old.Step : Math.Min(old.Step, step)) : mine;
        }
        foreach (var (quality, (gpu, cpu, step)) in best.OrderBy(pair => pair.Key))
            GD.Print($"STAGE_COST: min quality {quality} gpu {gpu:0.000} ms render-cpu {cpu:0.000} ms water {step:0.0} us/step");
        await Move(new Vector2(6, 6));
    }
}
