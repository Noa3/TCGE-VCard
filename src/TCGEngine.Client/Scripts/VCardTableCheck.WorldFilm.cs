// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;

namespace TCGEngine.Client;

/// <summary>
/// The takes of the Worlds for the presentation film: <c>--vcard-world-film=&lt;folder&gt;</c> with <c>--vcard-worlds=</c>. Every
/// World is played on a real match and filmed by three cameras of its own in the table's 3D world, from shortly before the
/// change until the new look has stood a while (folders <c>&lt;world&gt;-wide</c>, <c>-side</c>, <c>-high</c>). Run it with
/// <c>--fixed-fps 30</c>, so that a slow computer only takes longer.
/// </summary>
public partial class VCardTableCheck
{
    private const int FilmFrames = 150;

    // Eye from and to, look from and to, field of view.
    private static readonly (string Name, Vector3 EyeFrom, Vector3 EyeTo, Vector3 LookFrom, Vector3 LookTo, float Fov)[] FilmMoves =
    [
        ("wide", new(-4.2f, 10.6f, 11.6f), new(2.6f, 9.0f, 10.8f), new(-1.2f, 0, .3f), new(.4f, 0, .2f), 45),
        ("side", new(10.6f, 7.6f, 7.6f), new(7.2f, 6.4f, 9.0f), new(-1.0f, 0, -.2f), new(-1.4f, 0, 0), 45),
        ("high", new(-1.4f, 12.6f, 5.4f), new(1.2f, 10.6f, 5.9f), new(0, 0, .3f), new(0, 0, .2f), 47),
    ];

    private async Task FilmWorlds(string folder, IReadOnlyList<string> keys)
    {
        World.SetQuality(3, false); // a film shows the best the game can do
        GD.Print($"LOOK: graphics level {World.GraphicsPreset}, {RenderingServer.GetCurrentRenderingMethod()}");
        _screen.OnMotionToggled(false);
        foreach (var key in keys)
        {
            var (engine, _) = await StageBeforeWorld(key);
            if (World.VCardStage is not { } stage) { Check(false, "world film: the match has no VCard stage"); return; }
            var cameras = FilmMoves.Select(move =>
            {
                var view = new SubViewport { Size = new Vector2I(1600, 900), World3D = _screen.GetNode<SubViewport>("Arena/Viewport").FindWorld3D(),
                    RenderTargetUpdateMode = SubViewport.UpdateMode.Always, Msaa3D = Viewport.Msaa.Msaa4X, Scaling3DScale = 1.4f, HandleInputLocally = false };
                AddChild(view);
                var camera = new Camera3D { Fov = move.Fov, Near = .05f, Far = 160 };
                view.AddChild(camera); camera.Current = true;
                System.IO.Directory.CreateDirectory(System.IO.Path.Combine(folder, key + "-" + move.Name));
                return (Move: move, View: view, Camera: camera);
            }).ToArray();
            var me = engine.State.Players[0].Id; var events = stage.WorldEvents; var saving = new List<Task>(); var started = -1;
            for (var frame = 0; frame < FilmFrames + 240 && (started < 0 || frame < started + FilmFrames); frame++)
            {
                if (frame == 0) { Check(PlayWorld(engine, me), $"world film {key}: the World is played"); _screen.Apply(engine.ViewFor(me)); }
                if (started < 0 && stage.WorldEvents > events) started = frame;
                var way = Math.Clamp((started < 0 ? 0 : frame - started) / (float)FilmFrames, 0, 1);
                foreach (var (move, _, camera) in cameras)
                    camera.LookAtFromPosition(move.EyeFrom.Lerp(move.EyeTo, way), move.LookFrom.Lerp(move.LookTo, way), Vector3.Up);
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                if (started < 0) continue;
                foreach (var (move, view, _) in cameras)
                {
                    var image = view.GetTexture().GetImage(); var file = System.IO.Path.Combine(folder, key + "-" + move.Name, $"{frame - started:000000}.jpg");
                    saving.Add(Task.Run(() => { image.SaveJpg(file, .94f); image.Dispose(); }));
                }
                if (saving.Count > 40) { await Task.WhenAll(saving); saving.Clear(); }
            }
            await Task.WhenAll(saving);
            Check(started >= 0 && stage.WorldLookKey == key, $"world film {key}: its look was filmed");
            foreach (var (_, view, _) in cameras) view.QueueFree();
            await Frames(3);
        }
    }
}
