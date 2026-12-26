// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

namespace TCGEngine.Client.Presentation;

/// <summary>
/// The look of one stand-alone edition: everything that makes the application that game's own rather than the shared
/// client in new colours.
/// </summary>
/// <remarks>
/// <para>
/// <b>Where a look plugs in.</b> A game adds one <c>EditionLook</c> in its own file (<c>EditionLook.&lt;Game&gt;.cs</c>) and lists it in <see cref="Known"/> through <c>AddKnown</c>; its edition's
/// <c>ClientEdition.ApplyLook</c> sets <see cref="UiLook.Edition"/> to it. Until a game has one, its edition wears the
/// shared look.
/// </para>
/// <para>
/// <see cref="Palette"/> carries the colours, the frame style and the folder of the menu pictures
/// (<c>Assets/UI/Menu/&lt;Pictures&gt;</c>); <see cref="ArtFolder"/> holds the name plate and the application icons;
/// <see cref="EntryMenu"/> names the entry menu the edition shows; <see cref="DefaultTable"/> the table a match of the
/// edition is laid on when a format names none.
/// </para>
/// </remarks>
/// <param name="Id">The edition's id: also the check switch <c>--&lt;id&gt;-look</c>.</param>
public sealed partial record EditionLook(string Id, UiPalette Palette, string ArtFolder)
{
    /// <summary>The entry menu this edition builds (see <c>LoginScreen</c>); null: the shared menu.</summary>
    public string? EntryMenu { get; init; }

    /// <summary>A scene of particles that falls in front of the entry menu's picture and behind its buttons (<see cref="MenuAmbience"/>); null shows none.</summary>
    public string? AmbienceScene { get; init; }

    /// <summary>The table profile a match of this edition falls back to; null: the profile of the format.</summary>
    public string? DefaultTable { get; init; }

    /// <summary>The table theme (<c>Assets/TableThemes/&lt;id&gt;.tres</c>) a fresh device file starts with; null: the shared default.</summary>
    public string? TableStyle { get; init; }

    private static readonly List<EditionLook> KnownLooks = [];

    /// <summary>Every edition look this build carries.</summary>
    public static IReadOnlyList<EditionLook> Known
    {
        get
        {
            if (KnownLooks.Count == 0) { AddKnown(KnownLooks); AddDuelLook(KnownLooks); AddSpellLook(KnownLooks); AddServerLook(KnownLooks); }
            return KnownLooks;
        }
    }

    static partial void AddKnown(List<EditionLook> looks);
    static partial void AddDuelLook(List<EditionLook> looks);
    static partial void AddSpellLook(List<EditionLook> looks);
    static partial void AddServerLook(List<EditionLook> looks);
}
