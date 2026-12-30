// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

namespace TCGEngine.Client.Presentation;

/// <summary>
/// What a player may set apart from the graphics level. Everything begins as <see cref="Auto"/>: the level decides, as if this page did
/// not exist, and goes on deciding when it is changed later.
/// </summary>
public sealed record GraphicsOptions
{
    /// <summary>As the graphics level has it.</summary>
    public const int Auto = -1;

    /// <summary>The smoothing of edges, in the order the page offers it.</summary>
    public const int AaOff = 0, AaFxaa = 1, AaSmaa = 2, AaMsaa2 = 3, AaMsaa4 = 4, AaMsaa8 = 5;

    public const int ShadowsOff = 0, ShadowsLow = 1, ShadowsHigh = 2, ShadowsUltra = 3;

    /// <summary>The table's resolutions to choose from, in percent of the window's own pixels.</summary>
    public static readonly IReadOnlyList<int> Scales = [50, 67, 75, 85, 100, 125, 150, 200];

    public int Antialiasing { get; init; } = Auto;
    /// <summary>One of <see cref="Scales"/>, or <see cref="Auto"/>.</summary>
    public int Scale { get; init; } = Auto;
    public int Shadows { get; init; } = Auto;
    /// <summary>The shine round lamps and lines: off (0) or on (1).</summary>
    public int Glow { get; init; } = Auto;
    /// <summary>The soft dark where things touch: off (0) or on (1).</summary>
    public int Occlusion { get; init; } = Auto;
    /// <summary>Mirrored light on smooth ground: off (0) or on (1).</summary>
    public int Reflections { get; init; } = Auto;

    public bool IsAuto => this == new GraphicsOptions();

    /// <summary>The same with every value nobody can have chosen taken as <see cref="Auto"/>, for a file edited by hand or by another version.</summary>
    public GraphicsOptions Checked() => new()
    {
        Antialiasing = Within(Antialiasing, AaMsaa8), Scale = Scales.Contains(Scale) ? Scale : Auto, Shadows = Within(Shadows, ShadowsUltra),
        Glow = Within(Glow, 1), Occlusion = Within(Occlusion, 1), Reflections = Within(Reflections, 1),
    };

    private static int Within(int value, int most) => value >= 0 && value <= most ? value : Auto;

    /// <summary>A switch's answer: the player's, or else what the level says.</summary>
    public static bool Choose(int option, bool level) => option == Auto ? level : option > 0;
}
