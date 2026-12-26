// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// Loads a scene and its resources on the loader's threads (<see cref="ResourceLoader.LoadThreadedRequest"/>) and keeps the result, so the
/// instantiation that follows on the main thread finds everything in the cache. Call from the main thread only.
/// </summary>
public static class ScenePreload
{
    private static readonly Dictionary<string, PackedScene> Kept = [];
    private static readonly HashSet<string> Asked = [];

    /// <summary>The scene is loaded and kept.</summary>
    public static bool IsReady(string path) => Kept.ContainsKey(path);

    /// <summary>Loads the scene; <paramref name="progress"/> gets 0..1 on every frame. Returns null when the scene cannot be loaded.</summary>
    public static async Task<PackedScene?> LoadAsync(Node host, string path, Action<float>? progress = null)
    {
        if (Kept.TryGetValue(path, out var kept)) { progress?.Invoke(1); return kept; }
        if (!Asked.Contains(path))
        {
            if (ResourceLoader.LoadThreadedRequest(path) != Error.Ok) return Keep(path, GD.Load<PackedScene>(path));
            Asked.Add(path);
        }
        var state = new Godot.Collections.Array();
        while (true)
        {
            var status = ResourceLoader.LoadThreadedGetStatus(path, state);
            if (status == ResourceLoader.ThreadLoadStatus.InProgress)
            {
                if (state.Count > 0) progress?.Invoke((float)state[0].AsDouble());
                if (!GodotObject.IsInstanceValid(host) || !host.IsInsideTree()) return null;
                await host.ToSignal(host.GetTree(), SceneTree.SignalName.ProcessFrame);
                continue;
            }
            Asked.Remove(path);
            progress?.Invoke(1);
            return status == ResourceLoader.ThreadLoadStatus.Loaded ? Keep(path, (PackedScene)ResourceLoader.LoadThreadedGet(path)) : null;
        }
    }

    /// <summary>Starts the load quietly in the background; nothing waits for it.</summary>
    public static void Warm(Node host, string path)
    {
        if (!Kept.ContainsKey(path) && !Asked.Contains(path)) _ = LoadAsync(host, path);
    }

    private static PackedScene? Keep(string path, PackedScene? scene)
    {
        if (scene is not null) Kept[path] = scene;
        return scene;
    }
}
