// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Games.VCard;

namespace TCGEngine.Client.Presentation;

/// <summary>The device's choice for the light on VCard versions, and the materials that draw it.</summary>
internal static class VCardHoloSettings
{
    /// <summary><see cref="VCardHoloLooks.Off"/>, <see cref="VCardHoloLooks.Subtle"/> or <see cref="VCardHoloLooks.Full"/>.</summary>
    internal static int Level { get; private set; } = VCardHoloLooks.Subtle;

    /// <summary>The graphics preset; at 0 no card has a light.</summary>
    internal static int Quality { get; private set; } = 1;

    internal static void Apply(int level, int quality) { Level = level; Quality = quality; }

    internal static bool Still => CardFoilSettings.ReducedMotion;

    /// <summary>A phone gets a light that wanders on its own; the switch shows it to a check on a desktop.</summary>
    internal static readonly bool Phone = OS.HasFeature("mobile") || OS.GetCmdlineUserArgs().Contains("--vcard-holo-phone");

    /// <summary>A light of its own for one card; null when a file of it is missing, and the card then stays an ordinary one.</summary>
    internal static ShaderMaterial? Material(VCardHoloLook look, bool table)
    {
        const string pattern = "res://Assets/VCardHolo/shards.png";
        var path = table ? "res://Shaders/vcard-holo-table.gdshader" : "res://Shaders/vcard-holo.gdshader";
        if (!ResourceLoader.Exists(path)) return null;
        var material = new ShaderMaterial { Shader = GD.Load<Shader>(path) };
        if (!ResourceLoader.Exists(pattern)) { material.Dispose(); return null; }
        material.SetShaderParameter("shards", GD.Load<Texture2D>(pattern));
        material.SetShaderParameter("look", (int)look);
        return material;
    }

    private static ShaderMaterial? _print;

    /// <summary>What a face with a stored print is drawn with, shared by all of them; null when its file is missing.</summary>
    internal static ShaderMaterial? Print
    {
        get
        {
            const string path = "res://Shaders/vcard-print.gdshader";
            if (_print is not null && GodotObject.IsInstanceValid(_print)) return _print;
            return _print = ResourceLoader.Exists(path) ? new ShaderMaterial { Shader = GD.Load<Shader>(path) } : null;
        }
    }

    // ---------------------------------------------------------------- pictures of versions that are not stored

    private static readonly HashSet<(string Name, string Set, string Number)> Missing = new();
    private static bool _listening;

    /// <summary>
    /// Whether a version's own picture was looked for and is not stored: its card then shows the usual picture. Forgotten
    /// when a print arrives.
    /// </summary>
    internal static bool IsMissing(TCGEngine.Core.CardImageKey key) => Missing.Contains((key.CardName, key.SetCode, key.CollectorNumber));

    internal static void NoteMissing(TCGEngine.Core.CardImageKey key)
    {
        if (!_listening) { _listening = true; CardArtworkCache.PrintsChanged += game => { if (game == "vcard") Missing.Clear(); }; }
        Missing.Add((key.CardName, key.SetCode, key.CollectorNumber));
    }
}
