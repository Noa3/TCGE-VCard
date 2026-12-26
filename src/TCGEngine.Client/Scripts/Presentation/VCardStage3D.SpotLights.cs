// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>How a spot's frame answers an open question: not at all, as a spot that can be chosen, or as the chosen one.</summary>
public enum SpotLight { None, Target, Chosen }

/// <summary>
/// The VCard stage's spot lights: a frame glows mint while the open question can be answered with its spot (a Burn
/// or Fracture for "any VT spot", 8.2.7) and gold once the player chose it, like a card that is a target.
/// </summary>
/// <remarks>
/// The light is a picture of the question the view carries, set by <see cref="MatchScreen"/> on every highlight
/// update; the frame itself decides nothing. A frame rebuilt for another card size takes its light again from the
/// last state (<see cref="ApplySpotLights"/>).
/// </remarks>
public partial class VCardStage3D
{
    private readonly Dictionary<ZoneId, Vector2> _frameSizes = new();
    private IReadOnlyDictionary<ZoneId, SpotLight> _spotLights = new Dictionary<ZoneId, SpotLight>();

    /// <summary>The outer size of each framed spot on the floor, in table units.</summary>
    public IReadOnlyDictionary<ZoneId, Vector2> FrameSizes => _frameSizes;

    /// <summary>The light each spot shows now, for checks.</summary>
    public IReadOnlyDictionary<ZoneId, SpotLight> SpotLights => _spotLights;

    public void SetSpotLights(IReadOnlyDictionary<ZoneId, SpotLight> lights)
    {
        if (_spotLights.Count == lights.Count && lights.All(pair => _spotLights.TryGetValue(pair.Key, out var old) && old == pair.Value)) return;
        _spotLights = lights;
        ApplySpotLights();
    }

    private void ApplySpotLights()
    {
        foreach (var (id, frame) in _frames)
        {
            var light = _spotLights.TryGetValue(id, out var value) ? value : SpotLight.None;
            var role = light switch { SpotLight.Target => "target", SpotLight.Chosen => "chosen", _ => null };
            var near = frame.Position.Z >= 0;
            if (frame.GetNodeOrNull<MeshInstance3D>("Glow") is { } glow) glow.MaterialOverride = MaterialFor(id.Kind, near, role ?? "glow");
            if (frame.GetNodeOrNull<MeshInstance3D>("Plate") is { } plate) plate.MaterialOverride = MaterialFor(id.Kind, near, role is null ? "plate" : role + "-plate");
        }
    }

    private static Color SpotLightColor(string role) => role.StartsWith("chosen", StringComparison.Ordinal) ? new Color("ffd36b") : new Color("7dffd8");
}
