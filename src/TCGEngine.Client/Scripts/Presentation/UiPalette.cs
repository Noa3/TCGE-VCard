// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

namespace TCGEngine.Client.Presentation;

/// <summary>
/// The colours of the menus, dialogs and match controls, by role: one record per look, chosen in <c>UiLook</c>.
/// </summary>
/// <remarks>
/// <para>
/// Hex strings and no Godot type, so the managed tests can measure contrast and compare the looks. Six digits are opaque
/// or get their strength from the caller; eight carry their own.
/// </para>
/// <para>
/// <see cref="Arena"/> holds the values the shared screens have always had. A game's own look (in its own file) is another:
/// navy to black, cyan leads, pink is what is held, on or focused. Gold stays with the World and with winning and is not
/// in here (the stage style's own colours). Two roles of one look never share a value unless they do in the other look as
/// well: <c>UiLook.Change</c> tells roles apart by their value.
/// </para>
/// </remarks>
public sealed partial record UiPalette
{
    public required string Id { get; init; }
    /// <summary>Folder of the drawn frames below <c>Assets/UI/Frame</c>, with its slash; empty for the folder itself.</summary>
    public required string Frames { get; init; }
    /// <summary>Folder below <c>Assets/UI/Menu</c> whose picture is taken when it has one of the asked name.</summary>
    public required string Pictures { get; init; }
    /// <summary>The menu picture of a table nobody has chosen a game for.</summary>
    public required string TablePicture { get; init; }
    /// <summary>The theme of what Godot draws itself (choice lists, tooltips, scroll bars); empty for the project's own.</summary>
    public required string ControlTheme { get; init; }
    /// <summary>How far the dark under a tile's words reaches before it thins out, as a share of the tile's width.</summary>
    public required float TileShadeReach { get; init; }
    /// <summary>What the brass of a card's metal plates is multiplied with: white, or the blue that makes it silver.</summary>
    public required (float R, float G, float B) CardMetal { get; init; }
    /// <summary>The letter-spaced mark over the match menu.</summary>
    public required string Brand { get; init; }
    /// <summary>The dark over a table behind the match menu; empty for the veil's own ink and line work.</summary>
    public required string ModalVeil { get; init; }
    /// <summary>The titles' typeface.</summary>
    public required string TitleFont { get; init; }
    /// <summary>Width of the line under a control that is under the pointer, and of one that is held or on: a sign besides colour.</summary>
    public required int HoverLine { get; init; }
    public required int PressedLine { get; init; }

    /// <summary>The ground behind a menu screen, and the words on a primary button.</summary>
    public required string Night { get; init; }
    /// <summary>Captions, glyphs and the edge under the pointer in the menus.</summary>
    public required string Lead { get; init; }
    /// <summary>The same, lit.</summary>
    public required string LeadBright { get; init; }
    /// <summary>Second-rank words in the menus.</summary>
    public required string Quiet { get; init; }
    /// <summary>A row or switch under the pointer.</summary>
    public required string Grove { get; init; }
    /// <summary>The edge of a field, a list, a panel.</summary>
    public required string Seam { get; init; }
    /// <summary>The sunken fill of a field or a list.</summary>
    public required string Recess { get; init; }
    /// <summary>The keyboard's ring and the edge of what is pressed or on.</summary>
    public required string Focus { get; init; }
    /// <summary>The thin line at a screen's foot.</summary>
    public required string Rule { get; init; }
    /// <summary>The mark in the middle of that line.</summary>
    public required string RuleMark { get; init; }
    /// <summary>Line work on a banner; six digits, the caller adds its strength.</summary>
    public required string Engraving { get; init; }
    /// <summary>Under the words on a strip of picture; six digits.</summary>
    public required string BannerShade { get; init; }
    /// <summary>Under the entry menu; six digits.</summary>
    public required string MenuShade { get; init; }
    /// <summary>Under the words on a tile and round a row's name; six digits.</summary>
    public required string TileShade { get; init; }
    /// <summary>Over the screen behind a dialog; six digits.</summary>
    public required string Veil { get; init; }
    /// <summary>A line of explanation on a picture.</summary>
    public required string Detail { get; init; }
    /// <summary>Words on a control that cannot be used now.</summary>
    public required string DisabledText { get; init; }
    /// <summary>The same on a control without a fill.</summary>
    public required string QuietDisabledText { get; init; }
    /// <summary>The same on a small step button.</summary>
    public required string StepDisabledText { get; init; }
    /// <summary>A choice under the pointer.</summary>
    public required string FieldHover { get; init; }
    /// <summary>A choice that cannot be used now.</summary>
    public required string FieldDisabled { get; init; }
    /// <summary>A chosen row, a switch that is on.</summary>
    public required string Selected { get; init; }
    /// <summary>The chosen row with the keyboard on it.</summary>
    public required string SelectedLit { get; init; }
    /// <summary>A switch that is on, under the pointer.</summary>
    public required string ToggleOnHover { get; init; }
    /// <summary>A tile or deck row under the pointer.</summary>
    public required string EntryHover { get; init; }
    /// <summary>The chosen tile or deck row.</summary>
    public required string EntryOn { get; init; }
    /// <summary>The same under the pointer.</summary>
    public required string EntryOnHover { get; init; }
    /// <summary>A small filter under the pointer; a quiet button too.</summary>
    public required string ChipHover { get; init; }
    /// <summary>A filter that is on.</summary>
    public required string ChipOn { get; init; }
    /// <summary>The same under the pointer.</summary>
    public required string ChipOnHover { get; init; }
    /// <summary>A quiet button held down.</summary>
    public required string QuietPressed { get; init; }
    /// <summary>A step button held down.</summary>
    public required string StepPressed { get; init; }
    /// <summary>The same under the pointer.</summary>
    public required string StepPressedHover { get; init; }
    /// <summary>A step button that cannot be used now.</summary>
    public required string StepDisabled { get; init; }
    /// <summary>A plain panel without a drawn frame.</summary>
    public required string PlainPanel { get; init; }
    /// <summary>Its edge.</summary>
    public required string PlainEdge { get; init; }
    /// <summary>Behind everything, before a screen has drawn.</summary>
    public required string Backdrop { get; init; }
    /// <summary>Dark words on a light fill; the darkest fill of the match.</summary>
    public required string Ink { get; init; }
    /// <summary>The match's panels and buttons.</summary>
    public required string Panel { get; init; }
    /// <summary>The match's lead colour: the main button, the edge under the pointer. Not the World's gold.</summary>
    public required string Gold { get; init; }
    /// <summary>Words.</summary>
    public required string Text { get; init; }
    /// <summary>Second-rank words.</summary>
    public required string Muted { get; init; }
    /// <summary>It is your turn, it is ready, it went well.</summary>
    public required string Mint { get; init; }
    /// <summary>The edge of a match control that is held, on, or has the keyboard.</summary>
    public required string Press { get; init; }
    /// <summary>It failed, it costs, it ends something.</summary>
    public required string Danger { get; init; }
    /// <summary>The edge of a match control.</summary>
    public required string Edge { get; init; }
    /// <summary>A match button under the pointer.</summary>
    public required string ButtonHover { get; init; }
    /// <summary>A match button held down or on.</summary>
    public required string ButtonPressed { get; init; }
    /// <summary>A match button that cannot be used now.</summary>
    public required string ButtonDisabled { get; init; }
    /// <summary>The fill of what floats over the table; six digits.</summary>
    public required string Plate { get; init; }
    /// <summary>A round button under the pointer.</summary>
    public required string DiscHover { get; init; }
    /// <summary>The edge of a round button.</summary>
    public required string DiscEdge { get; init; }
    /// <summary>The same when it cannot be used.</summary>
    public required string DiscDisabledEdge { get; init; }
    /// <summary>The caption of the action ring.</summary>
    public required string RingPlate { get; init; }
    /// <summary>A button of the action ring.</summary>
    public required string RingDisc { get; init; }
    /// <summary>The same when it cannot be used.</summary>
    public required string RingDisabled { get; init; }
    /// <summary>Its edge.</summary>
    public required string RingDisabledEdge { get; init; }
    /// <summary>Its glyph.</summary>
    public required string RingDisabledIcon { get; init; }
    /// <summary>A seat's panel.</summary>
    public required string HudPlate { get; init; }
    /// <summary>Its edge.</summary>
    public required string HudEdge { get; init; }
    /// <summary>The panel of the seat whose turn it is.</summary>
    public required string HudActive { get; init; }
    /// <summary>A badge on it.</summary>
    public required string HudBadge { get; init; }
    /// <summary>The zone count on it.</summary>
    public required string HudZones { get; init; }
    /// <summary>Round a number that stands on a picture.</summary>
    public required string HudOutline { get; init; }
    /// <summary>The match log.</summary>
    public required string HistoryPanel { get; init; }
    /// <summary>An entry of the log.</summary>
    public required string HistoryRow { get; init; }
    /// <summary>The chosen entry.</summary>
    public required string HistoryOn { get; init; }
    /// <summary>The same under the pointer.</summary>
    public required string HistoryOnHover { get; init; }
    /// <summary>The match menu.</summary>
    public required string MenuPanel { get; init; }
    /// <summary>A key cap in the controls guide.</summary>
    public required string MenuCap { get; init; }
    /// <summary>The notice that somebody is away.</summary>
    public required string PresencePanel { get; init; }
    /// <summary>The rail when the table runs under it.</summary>
    public required string RailOverlay { get; init; }
    /// <summary>The edge of a seat that is not on turn.</summary>
    public required string SeatEdge { get; init; }
    /// <summary>A seat that can be chosen.</summary>
    public required string Candidate { get; init; }
    /// <summary>A seat that is chosen.</summary>
    public required string Chosen { get; init; }
    /// <summary>The turn banner.</summary>
    public required string TurnPlate { get; init; }
    /// <summary>The turn splash.</summary>
    public required string SplashPlate { get; init; }
    /// <summary>The chat.</summary>
    public required string ChatPlate { get; init; }
    /// <summary>An entry of the effect list.</summary>
    public required string StackPlate { get; init; }
    /// <summary>Its number.</summary>
    public required string StackBadge { get; init; }
    /// <summary>The result.</summary>
    public required string ResultPlate { get; init; }
    /// <summary>A seat's row in it.</summary>
    public required string ResultRow { get; init; }
    /// <summary>Its edge.</summary>
    public required string ResultRowEdge { get; init; }
    /// <summary>The thin edge of a card's sleeve.</summary>
    public required string CardEdge { get; init; }
    /// <summary>The captions written in the match scene itself.</summary>
    public required string SceneCaption { get; init; }

    /// <summary>Green and brass: every shared screen and the other tables.</summary>
    public static UiPalette Arena { get; } = new()
    {
        Id = "arena", Frames = "", Pictures = "",
        TablePicture = "tile-decks",
        ControlTheme = "",
        Brand = "T C G E N G I N E", ModalVeil = "", TileShadeReach = .48f, CardMetal = (1, 1, 1),
        TitleFont = "res://Assets/UI/Fonts/Cinzel.ttf", HoverLine = 1, PressedLine = 1,
        Night = "091618", Lead = "dfbb78", LeadBright = "f6dea8", Quiet = "a5bfb6", Grove = "132925", Seam = "405950",
        Recess = "0d1e1e", Focus = "a8e1ca", Rule = "bc985133", RuleMark = "bc98515e", Engraving = "e4c387",
        BannerShade = "071311", MenuShade = "050f0e", TileShade = "06100f", Veil = "030b0c", Detail = "d5e3da",
        DisabledText = "8d9c94", QuietDisabledText = "6f7d76", StepDisabledText = "5f6f68", FieldHover = "244037",
        FieldDisabled = "182824", Selected = "25453b", SelectedLit = "305447", ToggleOnHover = "2c5246", EntryHover = "17302b",
        EntryOn = "21403a", EntryOnHover = "264a42", ChipHover = "1c3731", ChipOn = "3a5a3f", ChipOnHover = "456b4a",
        QuietPressed = "29473c", StepPressed = "31564a", StepPressedHover = "355f50", StepDisabled = "152522",
        PlainPanel = "102029f5", PlainEdge = "546064", Backdrop = "08151d", Ink = "101d28", Panel = "172733ee", Gold = "c4a46b",
        Text = "f2eadb", Muted = "a5b6ba", Mint = "80dfc7", Press = "80dfc7", Danger = "ed8b78", Edge = "344852",
        ButtonHover = "29404d", ButtonPressed = "42616a", ButtonDisabled = "15212b", Plate = "0b161f", DiscHover = "1d3340f5",
        DiscEdge = "4a5d66", DiscDisabledEdge = "2b3a42", RingPlate = "0a131bf7", RingDisc = "0d1a24f5",
        RingDisabled = "101b24d0", RingDisabledEdge = "44535c", RingDisabledIcon = "6f7d85", HudPlate = "09151bed",
        HudEdge = "635a43", HudActive = "102b2ced", HudBadge = "171c25fa", HudZones = "0c171de8", HudOutline = "07181c",
        HistoryPanel = "12222f", HistoryRow = "1b303b", HistoryOn = "24444b", HistoryOnHover = "31545a", MenuPanel = "11222b",
        MenuCap = "1a2f38", PresencePanel = "182329f5", RailOverlay = "08131c70", SeatEdge = "536571", Candidate = "17312fef",
        Chosen = "3c3527ef", TurnPlate = "0d1921ed", SplashPlate = "07131ae0", ChatPlate = "10202ce8", StackPlate = "0b1b24ee",
        StackBadge = "a8ebda", ResultPlate = "0c1623f7", ResultRow = "172331", ResultRowEdge = "34424c", CardEdge = "9d875f", SceneCaption = "ccb078",
    };

    /// <summary>A live show at night.</summary>
    public static UiPalette VCard { get; } = new()
    {
        Id = "vcard", Frames = "vcard/", Pictures = "vcard/", TablePicture = "vcard/tile-online",
        ControlTheme = "res://Assets/UI/client-theme-vcard.tres",
        Brand = "V C A R D   ·   L I V E", ModalVeil = "040a18", TileShadeReach = .62f, CardMetal = (.82f, 1.05f, 1.95f),
        TitleFont = "res://Assets/UI/Fonts/Oxanium.ttf", HoverLine = 2, PressedLine = 3,
        Night = "060a14", Lead = "6bdaff", LeadBright = "c6f1ff", Quiet = "aebfd8", Grove = "122440", Seam = "4d6c99",
        Recess = "0a1324", Focus = "ff8fc8", Rule = "5fd6ff33", RuleMark = "ff6fb58c", Engraving = "86e2ff",
        BannerShade = "060b18", MenuShade = "040814", TileShade = "050916", Veil = "02050d", Detail = "d7e3f6",
        DisabledText = "8595b0", QuietDisabledText = "6f7f9b", StepDisabledText = "5f6f8c", FieldHover = "19335a",
        FieldDisabled = "101a2c", Selected = "1d3c66", SelectedLit = "264d80", ToggleOnHover = "21446f", EntryHover = "132947",
        EntryOn = "1c3a63", EntryOnHover = "234675", ChipHover = "162f52", ChipOn = "47265a", ChipOnHover = "583071",
        QuietPressed = "3b2350", StepPressed = "442858", StepPressedHover = "4d2e63", StepDisabled = "0e1829",
        PlainPanel = "0d182bf5", PlainEdge = "4b6690", Backdrop = "050913", Ink = "08111f", Panel = "0f1b30ee", Gold = "5fd6ff",
        Text = "eef4ff", Muted = "a6b7cf", Mint = "7ff0cd", Press = "ff6fb5", Danger = "ff8d76", Edge = "46658f",
        ButtonHover = "183459", ButtonPressed = "43264f", ButtonDisabled = "0c1526", Plate = "070e1c", DiscHover = "162e4ff5",
        DiscEdge = "4f6e9b", DiscDisabledEdge = "2a3b57", RingPlate = "070d1af7", RingDisc = "0a1528f5",
        RingDisabled = "0c1629d0", RingDisabledEdge = "3b4f70", RingDisabledIcon = "6d7d99", HudPlate = "070e1ced",
        HudEdge = "456491", HudActive = "0f2a48ed", HudBadge = "131c30fa", HudZones = "0a1325e8", HudOutline = "050c18",
        HistoryPanel = "0c1730", HistoryRow = "132442", HistoryOn = "3e244c", HistoryOnHover = "4b2b5b", MenuPanel = "0b162d",
        MenuCap = "152746", PresencePanel = "0e1930f5", RailOverlay = "060c1870", SeatEdge = "4c6994", Candidate = "10314aef",
        Chosen = "3a2450ef", TurnPlate = "090f1eed", SplashPlate = "050b17e0", ChatPlate = "0d1930e8", StackPlate = "08142aee",
        StackBadge = "a9f5de", ResultPlate = "0b1426f7", ResultRow = "101d34", ResultRowEdge = "33507a", CardEdge = "6e8fb9", SceneCaption = "5fd5fe",
    };

    /// <summary>Every colour role with its value, in the order of declaration.</summary>
    public IReadOnlyList<(string Role, string Value)> Roles() =>
    [
        (nameof(Night), Night), (nameof(Lead), Lead), (nameof(LeadBright), LeadBright), (nameof(Quiet), Quiet),
        (nameof(Grove), Grove), (nameof(Seam), Seam), (nameof(Recess), Recess), (nameof(Focus), Focus), (nameof(Rule), Rule),
        (nameof(RuleMark), RuleMark), (nameof(Engraving), Engraving), (nameof(BannerShade), BannerShade),
        (nameof(MenuShade), MenuShade), (nameof(TileShade), TileShade), (nameof(Veil), Veil), (nameof(Detail), Detail),
        (nameof(DisabledText), DisabledText), (nameof(QuietDisabledText), QuietDisabledText),
        (nameof(StepDisabledText), StepDisabledText), (nameof(FieldHover), FieldHover), (nameof(FieldDisabled), FieldDisabled),
        (nameof(Selected), Selected), (nameof(SelectedLit), SelectedLit), (nameof(ToggleOnHover), ToggleOnHover),
        (nameof(EntryHover), EntryHover), (nameof(EntryOn), EntryOn), (nameof(EntryOnHover), EntryOnHover),
        (nameof(ChipHover), ChipHover), (nameof(ChipOn), ChipOn), (nameof(ChipOnHover), ChipOnHover),
        (nameof(QuietPressed), QuietPressed), (nameof(StepPressed), StepPressed), (nameof(StepPressedHover), StepPressedHover),
        (nameof(StepDisabled), StepDisabled), (nameof(PlainPanel), PlainPanel), (nameof(PlainEdge), PlainEdge),
        (nameof(Backdrop), Backdrop), (nameof(Ink), Ink), (nameof(Panel), Panel), (nameof(Gold), Gold), (nameof(Text), Text),
        (nameof(Muted), Muted), (nameof(Mint), Mint), (nameof(Press), Press), (nameof(Danger), Danger), (nameof(Edge), Edge),
        (nameof(ButtonHover), ButtonHover), (nameof(ButtonPressed), ButtonPressed), (nameof(ButtonDisabled), ButtonDisabled),
        (nameof(Plate), Plate), (nameof(DiscHover), DiscHover), (nameof(DiscEdge), DiscEdge),
        (nameof(DiscDisabledEdge), DiscDisabledEdge), (nameof(RingPlate), RingPlate), (nameof(RingDisc), RingDisc),
        (nameof(RingDisabled), RingDisabled), (nameof(RingDisabledEdge), RingDisabledEdge),
        (nameof(RingDisabledIcon), RingDisabledIcon), (nameof(HudPlate), HudPlate), (nameof(HudEdge), HudEdge),
        (nameof(HudActive), HudActive), (nameof(HudBadge), HudBadge), (nameof(HudZones), HudZones),
        (nameof(HudOutline), HudOutline), (nameof(HistoryPanel), HistoryPanel), (nameof(HistoryRow), HistoryRow),
        (nameof(HistoryOn), HistoryOn), (nameof(HistoryOnHover), HistoryOnHover), (nameof(MenuPanel), MenuPanel),
        (nameof(MenuCap), MenuCap), (nameof(PresencePanel), PresencePanel), (nameof(RailOverlay), RailOverlay),
        (nameof(SeatEdge), SeatEdge), (nameof(Candidate), Candidate), (nameof(Chosen), Chosen), (nameof(TurnPlate), TurnPlate),
        (nameof(SplashPlate), SplashPlate), (nameof(ChatPlate), ChatPlate), (nameof(StackPlate), StackPlate),
        (nameof(StackBadge), StackBadge), (nameof(ResultPlate), ResultPlate), (nameof(ResultRow), ResultRow),
        (nameof(ResultRowEdge), ResultRowEdge), (nameof(CardEdge), CardEdge), (nameof(SceneCaption), SceneCaption),
    ];
}
