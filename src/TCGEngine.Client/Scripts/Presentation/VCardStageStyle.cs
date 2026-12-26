// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// The VCard stage's colours, taken from the cards themselves: navy surround, silver frames, an
/// element colour per card and the frame colours the printed Supports (indigo) and Worlds (gold) carry.
/// </summary>
/// <remarks>
/// Presentation only. An element colour says which element a disclosed card prints; it never decides a
/// strength, a weakness or a bonus - the rules module does that and the board shows its result.
/// </remarks>
public static class VCardStageStyle
{
    public static readonly Color Navy = new("071a2b");
    public static readonly Color Silver = new("d6dfe9");
    public static readonly Color Live = new("ff5f93");
    public static readonly Color Backstage = new("5fd6ff");
    public static readonly Color Mascot = new("7cf0cf");
    public static readonly Color World = new("e8c46c");
    public static readonly Color Support = new("a294ff");

    /// <summary>The house around the set: the venue's dark, the colour the floor fades into at its edge.</summary>
    public static readonly Color House = new("040c16");

    /// <summary>The warm light of a Backstage slot's dressing-room lamp.</summary>
    public static readonly Color DressingLamp = new("ffb35c");

    /// <summary>The caption colour of a stage spot.</summary>
    public static Color CaptionColor(ZoneKind kind) => kind switch
    {
        ZoneKind.ActiveSpot => Live,
        ZoneKind.MascotSlot => Mascot,
        ZoneKind.WorldZone => World,
        ZoneKind.AttachedSupport => Support,
        _ => Backstage,
    };

    /// <summary>The glow colour of a stage spot's frame.</summary>
    public static Color FrameColor(ZoneKind kind) => CaptionColor(kind);

    /// <summary>The glow colour of a printed element, or null for a card without one (<see cref="VCardElements"/>).</summary>
    public static Color? ElementColor(string? element) =>
        VCardElements.Of(element) is { } colours ? new Color(colours.Glow) : null;
}
