// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Runtime.CompilerServices;
using Godot;
using TCGEngine.Client.Localization;
using TCGEngine.Core;
using TCGEngine.Games.VCard;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// VCard in the deck workshop: the filters a VCard player looks for, the open points of a deck as the module's
/// validator states them, the per-card copy caps, and the four starter decks as examples to start from.
/// </summary>
/// <remarks>
/// <para>
/// <b>The module decides.</b> Whether a deck is legal is <see cref="VCardDeckValidator"/>'s answer, asked rule by
/// rule through <see cref="VCardDeckCheck"/>; how many copies a card takes is <see cref="VCardFormat.MaxCopiesFor"/>.
/// Nothing here counts Elements or Power Levels to judge a deck - the summary line beside the heading only shows
/// what the deck holds.
/// </para>
/// <para>
/// <b>Every card is one identity.</b> The catalogue lists each of the 972 cards as its own entry, never one entry
/// per name (an evolution line shares its name), and every line of a VCard deck text names set and number.
/// </para>
/// </remarks>
public partial class DeckBuilderScreen
{
    private OptionButton? _elementFilter, _powerFilter;

    /// <summary>The VCard problem behind an open point the workshop shows, so its sentence follows the language.</summary>
    private static readonly ConditionalWeakTable<DeckValidationIssue, VCardDeckProblem> VCardIssues = new();

    private VCardDeckSource? VCardSource => _source as VCardDeckSource;

    private static string Text(string key, object[] args) => UiLocalization.Text(key, args);

    // ---------------------------------------------------------------- one card in space

    private Button? _viewCard;
    private VCardViewer? _viewer;

    /// <summary>The way into <see cref="VCardViewer"/>: a button under the shown card, and a click on the card itself.</summary>
    private Button BuildCardViewButton()
    {
        var button = _viewCard = FrontendStyle.Action("deck_workshop.inspect.view3d"); button.Name = "InspectorView3D";
        button.CustomMinimumSize = new Vector2(0, 36); button.AddThemeFontSizeOverride("font_size", 15);
        button.Pressed += () => { if (CanUseWorkshopFileButton(button)) OpenCardView(); };
        var holder = (Control)_cataloguePreview.GetParent();
        _cataloguePreview.MouseFilter = MouseFilterEnum.Ignore;
        // On release and only where it was pressed: a finger that scrolls the column often starts on the picture.
        Vector2? pressed = null;
        holder.GuiInput += input =>
        {
            if (input is not InputEventMouseButton { ButtonIndex: MouseButton.Left } press) return;
            if (press.Pressed) { pressed = press.GlobalPosition; return; }
            var tapped = pressed is { } at && at.DistanceTo(press.GlobalPosition) < 12; pressed = null;
            if (tapped && CanUseWorkshopFileButton(button)) { holder.AcceptEvent(); OpenCardView(); }
        };
        return button;
    }

    private void RefreshCardViewButton()
    {
        if (_viewCard is null) return;
        _viewCard.Visible = VCardSource is not null;
        _viewCard.Disabled = _catalogueInspectedDefinition is null;
        ((Control)_cataloguePreview.GetParent()).MouseDefaultCursorShape = _viewCard.Visible && !_viewCard.Disabled ? CursorShape.PointingHand : CursorShape.Arrow;
    }

    internal VCardViewer? CardView3D => GodotObject.IsInstanceValid(_viewer) ? _viewer : null;

    private void OpenCardView()
    {
        if (CardView3D is not null || VCardSource is null || _catalogueInspectedDefinition is not { } card || _cataloguePreview.Card is not { } shown) return;
        if (VCardViewer.For(shown, new CardImageKey(card.Name, card.SetCode, card.CollectorNumber)) is not { } viewer) return;
        _viewer = viewer; AddChild(viewer);
        // The workshop rests while the card is looked at: nothing behind it is drawn or takes the keyboard.
        var hidden = GetChildren().OfType<Control>().Where(child => child != viewer && child.Visible).ToArray();
        foreach (var child in hidden) child.Visible = false;
        viewer.Closed += () =>
        {
            _viewer = null;
            foreach (var child in hidden) if (GodotObject.IsInstanceValid(child)) child.Visible = true;
            if (_viewCard is { } back && back.IsVisibleInTree()) back.GrabFocus(true);
        };
    }

    // ---------------------------------------------------------------- open points

    /// <summary>
    /// Every open point of a draft: the builder's own, and for VCard the rules of the module's validator. The
    /// builder's size line is left out for VCard, where the validator's rule 5.1.0.1 says the same.
    /// </summary>
    private static IReadOnlyList<DeckValidationIssue> DraftIssues(IDeckSource source, DeckBuilder builder)
    {
        var issues = builder.ValidateIssues();
        if (source is not VCardDeckSource vcard) return issues;
        var kept = issues.Where(issue => issue.Code is not (DeckValidationCode.MinimumSize or DeckValidationCode.MaximumSize)).ToList();
        foreach (var problem in VCardDeckCheck.Check(vcard.Format, vcard.Catalogue, builder.Cards.Select(id => (id, builder.CountOf(id)))))
        {
            var issue = new DeckValidationIssue(DeckValidationCode.Source, problem.Message, FormatName: vcard.DisplayName,
                CardName: problem.CardName, Limit: problem.Limit, Count: problem.Count);
            VCardIssues.AddOrUpdate(issue, problem);
            kept.Add(issue);
        }
        return kept;
    }

    /// <summary>
    /// The open points as the sentences a refusal lists: the rules' own sentences for the other games, as before,
    /// and for VCard the ones in the player's language.
    /// </summary>
    private IReadOnlyList<string> DraftReasons() => _source is VCardDeckSource
        ? DraftIssues(_source, _builder).Select(ValidationIssueText).ToArray()
        : _builder.Validate();

    /// <summary>The VCard sentence of an open point, or null for one that is not VCard's.</summary>
    private static string? VCardIssueText(DeckValidationIssue issue) =>
        VCardIssues.TryGetValue(issue, out var problem) ? VCardWorkshopText.Problem(problem, Text) : null;

    // ---------------------------------------------------------------- copies

    /// <summary>
    /// Why one more copy of a card is not taken, where VCard caps copies per card: three of a VTuber, Support or
    /// World (5.1.1.3), two of a Mascot (5.1.1.4). Null when the copy is taken, and for every other game.
    /// </summary>
    private string? VCardAddRefusal(string id)
    {
        if (VCardSource is not { } vcard || vcard.Card(id) is not { } card) return null;
        var cap = vcard.Format.MaxCopiesFor(card.Kind);
        if (_builder.CountOf(card.Id) < cap) return null;
        return UiLocalization.Text(card.Kind == VCardCardKind.Mascot ? "deck_vcard.add.cap_mascot" : "deck_vcard.add.cap", card.Name, cap);
    }

    // ---------------------------------------------------------------- filters

    private void BuildVCardFilters(GridContainer grid)
    {
        _elementFilter = FrontendStyle.Choice("CatalogueElement");
        _powerFilter = FrontendStyle.Choice("CataloguePowerLevel");
        foreach (var option in new[] { _elementFilter, _powerFilter })
        {
            option.CustomMinimumSize = new Vector2(150, 34);
            option.Visible = false;
            grid.AddChild(option);
            option.ItemSelected += _ => { if (!_resettingFilters) SucheZeichnen(); };
        }
    }

    /// <summary>Kind, Element and Power Level for VCard; hidden for every other game. Part of the filter reset.</summary>
    private void ResetVCardFilters()
    {
        if (_elementFilter is null || _powerFilter is null) return;
        var vcard = VCardSource is not null;
        _elementFilter.Clear(); _powerFilter.Clear();
        AddFilterOption(_elementFilter, UiLocalization.Text("deck_vcard.filter.any_element"), "");
        AddFilterOption(_powerFilter, UiLocalization.Text("deck_vcard.filter.any_power_level"), "");
        if (vcard)
        {
            // The kinds replace the raw type tokens, which mix kinds and Elements.
            _typeFilter.Clear(); AddFilterOption(_typeFilter, UiLocalization.Text("deck_filters.any_type"), "");
            foreach (var kind in VCardWorkshopText.Kinds)
                AddFilterOption(_typeFilter, UiLocalization.Text(VCardWorkshopText.KindKey(kind)!), kind);
            foreach (var element in _source.All.Select(VCardWorkshopText.ElementOf).OfType<string>()
                         .Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(element => element, StringComparer.Ordinal))
                AddFilterOption(_elementFilter, VCardWorkshopText.Element(element, Text), element);
            foreach (var level in VCardWorkshopText.PowerLevels)
                AddFilterOption(_powerFilter, UiLocalization.Text("deck_vcard.filter.power_level", level), level.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }
        _elementFilter.Select(0); _powerFilter.Select(0);
        _elementFilter.Visible = vcard; _powerFilter.Visible = vcard;
        _elementFilter.TooltipText = "deck_vcard.filter.element_help";
        _powerFilter.TooltipText = "deck_vcard.filter.power_level_help";
        // Each VCard card is its own entry: there are no printings of one card to fold into a name.
        if (_printingsFilter is not null) _printingsFilter.Visible = !vcard;
    }

    /// <summary>The labels of the VCard filter items in the language that was just chosen; selections stay.</summary>
    private void RefreshVCardFiltersLanguage()
    {
        if (VCardSource is null || _elementFilter is null || _powerFilter is null) return;
        for (var i = 1; i < _typeFilter.ItemCount; i++)
            if (VCardWorkshopText.KindKey(_typeFilter.GetItemMetadata(i).AsString()) is { } kind) _typeFilter.SetItemText(i, UiLocalization.Text(kind));
        _elementFilter.SetItemText(0, UiLocalization.Text("deck_vcard.filter.any_element"));
        for (var i = 1; i < _elementFilter.ItemCount; i++)
            _elementFilter.SetItemText(i, VCardWorkshopText.Element(_elementFilter.GetItemMetadata(i).AsString(), Text));
        _powerFilter.SetItemText(0, UiLocalization.Text("deck_vcard.filter.any_power_level"));
        for (var i = 1; i < _powerFilter.ItemCount; i++)
            _powerFilter.SetItemText(i, UiLocalization.Text("deck_vcard.filter.power_level", _powerFilter.GetItemMetadata(i).AsString()));
        _typeFilter.TooltipText = UiLocalization.Text("deck_vcard.filter.kind_help");
    }

    private string CurrentElementFilter() => _elementFilter is { Visible: true } element ? element.GetSelectedMetadata().AsString() : "";

    private int? CurrentPowerLevelFilter() =>
        _powerFilter is { Visible: true } power && int.TryParse(power.GetSelectedMetadata().AsString(), out var level) ? level : null;

    /// <summary>Quick filters for VCard: the four kinds and the Elements, each only setting its filter.</summary>
    private void AddVCardChips()
    {
        foreach (var (kind, section) in new[] { ("Vt", ""), ("Mascot", DeckSections.VCardMascots), ("Support", DeckSections.VCardSupports), ("World", DeckSections.VCardWorlds) })
            AddChip(_typeFilter, kind, null, UiLocalization.Text(section.Length == 0 ? VCardWorkshopText.KindKey(kind)! : DeckSections.TitleKey(section)));
        if (_elementFilter is null) return;
        for (var i = 1; i < _elementFilter.ItemCount; i++)
            AddChip(_elementFilter, _elementFilter.GetItemMetadata(i).AsString(), null);
    }

    // ---------------------------------------------------------------- starter decks

    /// <summary>The module's four starter decks; the two first lists stay loadable by id but are not offered.</summary>
    private static readonly (string DeckId, string NameKey)[] VCardStarters =
        [.. VCardStarterDecks.Starters.Select(id => (id, VCardDeckLabels.Key(id)!))];

    private Button? _vcardStarterButton;
    private PopupMenu? _vcardStarterMenu;

    /// <summary>The module's four starter decks, offered as examples to start a VCard deck from.</summary>
    private Control BuildVCardStarterButton()
    {
        var button = MatchStyle.Button("deck_examples.open"); button.Name = "DeckLoadVCardStarter";
        button.TooltipText = "deck_vcard.examples_help"; _vcardStarterButton = button;
        var menu = new PopupMenu { Name = "VCardStarterDecks" };
        for (var i = 0; i < VCardStarters.Length; i++) menu.AddItem(VCardStarters[i].NameKey, i);
        button.AddChild(menu); _vcardStarterMenu = menu;
        button.Pressed += () => { if (CanUseWorkshopFileButton(button) && CanEditDeck()) menu.PopupCentered(new Vector2I(380, 0)); };
        menu.IdPressed += id => LoadVCardStarter((int)id);
        RefreshVCardStarterButton();
        return button;
    }

    private void RefreshVCardStarterButton()
    {
        if (_vcardStarterButton is null) return;
        _vcardStarterButton.Visible = VCardSource is not null;
        _vcardStarterButton.Disabled = !CanEditDeck();
        if (!_vcardStarterButton.Visible || _vcardStarterButton.Disabled) _vcardStarterMenu?.Hide();
    }

    /// <summary>The first example deck, for the packaged game's own check.</summary>
    internal void LoadStarterForCheck() => LoadVCardStarter(0);

    private void LoadVCardStarter(int index)
    {
        if (!CanEditDeck() || VCardSource is not { } vcard || index < 0 || index >= VCardStarters.Length) return;
        var (deckId, nameKey) = VCardStarters[index];
        // The deck is named in the player's language once; from then on it is the player's own name, as typed.
        var text = vcard.StarterDeckText(deckId, UiLocalization.Text(nameKey));
        if (text is null) { SetzeStatus(UiLocalization.Text("deck_examples.invalid"), true); return; }
        _deckFileLoad?.Cancel();
        LoadDeckCandidate(text, "", markAsSaved: false, draftStatusKey: "deck_vcard.example_loaded", invalidStatusKey: "deck_examples.invalid");
    }

    // ---------------------------------------------------------------- what a load refuses

    /// <summary>
    /// The refusal of a VCard deck text in the player's language where a line names a card by its name alone; the
    /// reader's own sentence otherwise.
    /// </summary>
    private string? VCardLoadRefusal(string text)
    {
        if (VCardSource is not { } vcard) return null;
        var parsed = DeckList.ParseText(text);
        foreach (var entry in parsed.Cards)
            if (entry.SetCode is null && entry.CollectorNumber is null && vcard.Find(entry.Name) is null
                && VCardWorkshopText.AmbiguousName(vcard, entry.Name, Text) is { } refusal)
                return refusal;
        return null;
    }

    // ---------------------------------------------------------------- deck heading

    /// <summary>What a VCard deck holds that its rules count, for the heading of the deck column.</summary>
    private void RefreshVCardSummary()
    {
        if (_deckCount is null || VCardSource is null) return;
        _deckCount.Text = VCardWorkshopText.Summary(_deckEntries.Select(entry => (entry.Card, entry.Count)), Text);
        _deckCount.TooltipText = UiLocalization.Text("deck_vcard.rules_summary", VCardSource.Format.DeckSize,
            VCardSource.Format.MinimumPowerLevel8Count, VCardSource.Format.MaxElementsPerDeck, VCardSource.Format.MaxCopies,
            VCardSource.Format.MaxMascotCopies);
    }

    /// <summary>The rule summary under the target in the earlier arrangement, read from the format's numbers.</summary>
    private string VCardRulesLine() => VCardSource is { } vcard
        ? "\n" + UiLocalization.Text("deck_vcard.rules_summary", vcard.Format.DeckSize, vcard.Format.MinimumPowerLevel8Count,
            vcard.Format.MaxElementsPerDeck, vcard.Format.MaxCopies, vcard.Format.MaxMascotCopies)
        : "";
}
