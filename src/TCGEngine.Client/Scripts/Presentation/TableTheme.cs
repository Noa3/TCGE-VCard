// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;

namespace TCGEngine.Client.Presentation;

/// <summary>Cosmetic resources only. IDs are file stems, never paths read from the device file.</summary>
[GlobalClass]
public partial class TableTheme : Resource
{
    [Export] public string Caption { get; set; } = "";
    [Export] public PackedScene? Lantern { get; set; }
    [Export] public Texture2D? Inlay { get; set; }
    [Export] public Color Felt { get; set; } = new("162437");
    [Export] public Color Metal { get; set; } = new("d8a765");
    [Export] public Color Accent { get; set; } = new("ffc579");
    [Export] public Color Key { get; set; } = new("fff0cf");
    [Export] public Color Fill { get; set; } = new("91aecd");
    [Export] public Color Rail { get; set; } = new("63301c");
    [Export] public float LampEnergy { get; set; } = 3f;
    [Export] public float Saturation { get; set; } = 1f;
    [Export] public float Sparkle { get; set; } = .25f;
    [Export] public int Motes { get; set; } = 18;
    [Export] public string SoundBank { get; set; } = "";

    private const string Folder = "res://Assets/TableThemes/";
    public const string DefaultId = "forest";
    private static readonly string[] Files = ResourceLoader.ListDirectory(Folder)
        .Where(file => file.EndsWith(".tres", StringComparison.Ordinal))
        .Order(StringComparer.Ordinal).ToArray();
    public static IReadOnlyList<string> Ids { get; } = Files.Select(file => file[..^5]).ToArray();
    public static string Resolve(string id) => Ids.Contains(id) ? id : DefaultId;
    /// <summary>An edition that plays on a stage of its own carries no table designs: its table wears nothing.</summary>
    /// <remarks>A design that cannot be loaded leaves the table plain; it never keeps a match from opening.</remarks>
    public static TableTheme Read(string id) => Ids.Count == 0 ? new TableTheme() : GD.Load<TableTheme>(Folder + Resolve(id) + ".tres") ?? new TableTheme();
}