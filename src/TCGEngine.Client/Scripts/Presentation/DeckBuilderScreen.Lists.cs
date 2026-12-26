// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// A player's own card list in the workshop: which one a draft is built by, and putting a card on it.
/// </summary>
/// <remarks>
/// <para>
/// <b>A list is a second deck source, not a second set of rules.</b> Choosing a list asks
/// <see cref="ListSourceFactory"/> for the deck source of the same game and format with the list handed to the
/// game's own format object. Everything the workshop shows afterwards - limits on tiles, refused additions,
/// the open points - is read from that source exactly as it is without a list.
/// </para>
/// <para>
/// <b>What is shown is what was handed over.</b> The list a draft is built by is kept as it was given to the
/// rules, with every entry resolved to the card name this catalogue prints, which is the form both rules
/// modules match. The selector, the level of the shown card and the reason on a refused card read that list,
/// never the file, so they cannot describe rules that are not in force. Whenever the folder is read again, a
/// list that changed there is applied anew and a list that is gone is dropped, and the status says so.
/// </para>
/// <para>
/// <b>The draft is carried over, not edited.</b> The cards of the draft are read into a builder over the new
/// source through the same policy a file load uses, and the change is dropped when that builder would not
/// write the same deck text. Copies the list no longer allows stay in the draft and are reported. A change to
/// a list that a draft is built by is written to its file only after the draft has taken it.
/// </para>
/// <para>
/// <b>Only this workshop knows the list.</b> A room's server validates an uploaded deck by its format alone,
/// and the texts on the selector say so.
/// </para>
/// </remarks>
public partial class DeckBuilderScreen
{
    /// <summary>
    /// Builds the deck source of a game and format under a player's list; <c>null</c> for the list means the
    /// format alone. Returns <c>null</c> when the format does not take a list.
    /// </summary>
    public Func<string, string, DeckCardList?, IDeckSource?>? ListSourceFactory { get; init; }

    /// <summary>Where the player's lists are kept. Without it the arrangement offers none.</summary>
    public DeckCardListStore? ListStore { get; init; }

    /// <summary>Which list each draft was built by on the last visit.</summary>
    public DeckWorkshopMemory? Memory { get; init; }

    /// <summary>A list as a draft is built by it.</summary>
    /// <param name="Path">The file it was read from.</param>
    /// <param name="Json">What that file held then, to tell when it changes.</param>
    /// <param name="List">The list as it was handed to the rules: every entry under the printed card name.</param>
    private sealed record AppliedList(string Path, string Json, DeckCardList List);

    private OptionButton? _listChoice, _inspectorLevel, _legalityFilter;
    private Button? _listManage;
    private Label? _inspectorLevelTitle;
    private Control? _inspectorLevelRow;
    private IReadOnlyList<DeckCardListStore.Entry> _lists = Array.Empty<DeckCardListStore.Entry>();
    private readonly Dictionary<string, AppliedList> _appliedLists = new(StringComparer.Ordinal);
    private bool _syncingLists;

    private string GameKey => ArtworkGameId ?? DefaultGame;
    // Where no offered game applies a player's own list there is nothing to choose, so the field is not there either.
    private bool ListsOffered => Modern && ListStore is not null && ListSourceFactory is not null
        && (DeckCardList.LevelsFor(GameKey).Count > 0 || AvailableFormats.Any(format => DeckCardList.LevelsFor(format.GameId).Count > 0));
    private IReadOnlyList<int> ListLevels => ListsOffered ? DeckCardList.LevelsFor(GameKey) : Array.Empty<int>();

    /// <summary>The list the current draft is built by, as the rules were given it.</summary>
    private DeckCardListStore.Entry? ActiveList => _appliedLists.TryGetValue(ContextKey, out var applied)
        ? new DeckCardListStore.Entry(GameKey, applied.Path, applied.List, null) : null;

    /// <summary>A list with every entry under the name this game's catalogue prints, the form its rules match.</summary>
    private DeckCardList Resolved(DeckCardList list) => list.Canonical(key => _source.Find(key)).List;

    // ---------------------------------------------------------------- controls

    private Control BuildListField()
    {
        var choice = _listChoice = FrontendStyle.Choice("DeckList");
        choice.CustomMinimumSize = new Vector2(200, 42);
        // A list carries the name its author gave it; it is never looked up as a caption.
        choice.AutoTranslateMode = AutoTranslateModeEnum.Disabled;
        choice.ItemSelected += index =>
        {
            if (!_syncingLists) ChooseList(index <= 0 ? null : choice.GetItemMetadata((int)index).AsString());
        };
        var manage = _listManage = FrontendStyle.Action("deck_lists.manage");
        manage.Name = "DeckListManage";
        FrontendStyle.StyleQuiet(manage);
        manage.CustomMinimumSize = new Vector2(0, 42);
        manage.TooltipText = "deck_lists.manage_help";
        manage.Pressed += () => { if (CanUseWorkshopFileButton(manage) && CanEditDeck()) ShowListDialog(); };
        var row = FrontendStyle.Row(6); row.AddChild(choice); row.AddChild(manage);
        var field = FrontendStyle.Field("deck_lists.field", row); field.Name = "DeckListField";
        return field;
    }

    private Control BuildInspectorLevel()
    {
        var column = FrontendStyle.Column(4); column.Name = "InspectorList"; column.Visible = false;
        _inspectorLevelRow = column;
        _inspectorLevelTitle = FrontendStyle.Text("", 13, MatchStyle.Muted);
        _inspectorLevelTitle.Name = "InspectorListTitle";
        _inspectorLevelTitle.AutoTranslateMode = AutoTranslateModeEnum.Disabled;
        _inspectorLevelTitle.ClipText = true; _inspectorLevelTitle.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        column.AddChild(_inspectorLevelTitle);
        var level = _inspectorLevel = FrontendStyle.Choice("InspectorListLevel");
        level.CustomMinimumSize = new Vector2(0, 36);
        level.AutoTranslateMode = AutoTranslateModeEnum.Disabled;
        level.ItemSelected += index =>
        {
            if (_syncingLists) return;
            var copies = level.GetItemMetadata((int)index).AsInt32();
            SetListLevel(copies < 0 ? null : copies);
        };
        column.AddChild(level);
        return column;
    }

    private OptionButton BuildLegalityFilter()
    {
        var filter = _legalityFilter = FrontendStyle.Choice("CatalogueLegality");
        filter.CustomMinimumSize = new Vector2(150, 34);
        filter.AddItem("deck_filters.legality.any");
        filter.AddItem("deck_filters.legality.allowed");
        filter.AddItem("deck_filters.legality.held_back");
        filter.TooltipText = "deck_filters.legality_help";
        filter.ItemSelected += _ => { if (!_resettingFilters) SucheZeichnen(); };
        return filter;
    }

    private DeckCatalogueLegality CurrentLegality() => _legalityFilter?.Selected switch
    {
        1 => DeckCatalogueLegality.Allowed,
        2 => DeckCatalogueLegality.HeldBack,
        _ => DeckCatalogueLegality.Any,
    };

    // ---------------------------------------------------------------- which list

    /// <summary>What the status said when the folder of the lists could not be read, until it can be read again.</summary>
    private string? _listFolderProblem;

    /// <summary>Reads this game's lists from the folder. <c>false</c> when it could not be read; the status says why.</summary>
    private bool ReloadLists()
    {
        _lists = Array.Empty<DeckCardListStore.Entry>();
        if (ListLevels.Count == 0) return true;
        try
        {
            _lists = ListStore!.Lists(GameKey);
            if (_listFolderProblem is { } said)
            {
                // Readable again: the line that said otherwise does not stay.
                _listFolderProblem = null;
                if (_status.Text == said) SetzeStatus(string.Empty);
            }
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            _listFolderProblem = UiLocalization.Text("deck_lists.problem", ex.Message);
            SetzeStatus(_listFolderProblem, true);
            return false;
        }
    }

    private void SyncListChoice()
    {
        if (_listChoice is null) return;
        _syncingLists = true;
        _listChoice.Clear();
        _listChoice.AddItem(UiLocalization.Text("deck_lists.none"));
        var active = ActiveList;
        var shown = false;
        foreach (var entry in _lists.Where(entry => entry.List is not null))
        {
            _listChoice.AddItem(entry.Name);
            _listChoice.SetItemMetadata(_listChoice.ItemCount - 1, entry.Path);
            if (active is null || entry.Path != active.Path) continue;
            _listChoice.Select(_listChoice.ItemCount - 1);
            shown = true;
        }
        if (active is not null && !shown)
        {
            // In force although the folder no longer offers it: the selector still names what the rules judge by.
            _listChoice.AddItem(active.Name);
            _listChoice.SetItemMetadata(_listChoice.ItemCount - 1, active.Path);
            _listChoice.Select(_listChoice.ItemCount - 1);
        }
        if (active is null) _listChoice.Select(0);
        var offered = ListLevels.Count > 0;
        _listChoice.Disabled = !offered;
        _listChoice.TooltipText = UiLocalization.Text(offered ? "deck_lists.choice_help" : "deck_lists.unavailable");
        if (_listManage is not null) _listManage.Disabled = !offered;
        _syncingLists = false;
        RefreshListLevel();
    }

    private void ChooseList(string? path)
    {
        var entry = path is null ? null : _lists.FirstOrDefault(candidate => candidate.Path == path && candidate.List is not null);
        if (!CanEditDeck() || !ListsOffered || (path is not null && entry is null)) { SyncListChoice(); return; }
        if (ApplyList(entry))
        {
            Memory?.SetList(ContextKey, entry is null ? null : Path.GetFileName(entry.Path));
            SetzeStatus(entry is null ? UiLocalization.Text("deck_lists.cleared") : UiLocalization.Text("deck_lists.applied", entry.Name));
        }
        SyncListChoice();
    }

    /// <summary>
    /// The current draft as it would stand under a list, or under the format alone for <c>null</c>: the game's
    /// deck source judged by that list, and the same deck read into it. Nothing is changed. When the format
    /// takes no list or the deck would not come out the same, the answer is <c>null</c> and the status says why.
    /// </summary>
    private (IDeckSource Source, DeckBuilder Builder)? PrepareList(DeckCardList? list)
    {
        if (!ListsOffered || !CanAcceptDeckFileCallback()) return null;
        var source = ListSourceFactory!(GameKey, _source.FormatName, list);
        if (source is null)
        {
            SetzeStatus(UiLocalization.Text("deck_lists.not_applicable"), true);
            return null;
        }
        try
        {
            var text = _builder.ToDeckFile();
            // A deck text without cards does not read back; an empty draft is a fresh builder.
            var replacement = _builder.Size == 0 && _builder.Leader is null ? new DeckBuilder(source) : DeckFileLoadPolicy.Read(source, text);
            // The name is the player's own line. A file read trims it, and no list has a say in it.
            replacement.Name = _builder.Name;
            // The text and the cards are both compared. The editor writes a printing a player picks, so the two
            // agree for every deck built here; a deck that does not come back as itself is still not installed.
            if (!string.Equals(replacement.ToDeckFile(), text, StringComparison.Ordinal) || !DeckDrafts.HoldTheSameCards(replacement, _builder))
            {
                // Which cards to look for: a row does not show that its printing is not the usual one.
                var cards = DeckDrafts.NamesHeldDifferently(_builder, replacement);
                var which = cards.Count == 0 ? string.Empty : " " + UiLocalization.Text("deck_lists.draft_would_change_cards",
                    string.Join(", ", cards.Take(3)) + (cards.Count > 3 ? ", …" : string.Empty));
                throw new InvalidDataException(UiLocalization.Text("deck_lists.draft_would_change") + which);
            }
            return (source, replacement);
        }
        catch (Exception ex) when (ex is InvalidDataException or InvalidOperationException or ArgumentException or OverflowException)
        {
            SetzeStatus(UiLocalization.Text("deck_lists.apply_failed", ex.Message), true);
            return null;
        }
    }

    /// <summary>Makes a prepared draft the working one, built by <paramref name="applied"/> or by the format alone.</summary>
    private void InstallList((IDeckSource Source, DeckBuilder Builder) prepared, AppliedList? applied)
    {
        // What the room says to an upload is said about this deck, whichever builder object holds it.
        if (ReferenceEquals(_roomUploadOwner, _builder)) _roomUploadOwner = prepared.Builder;
        _source = prepared.Source; _builder = prepared.Builder;
        if (applied is not null) _appliedLists[ContextKey] = applied; else _appliedLists.Remove(ContextKey);
        NeuZeichnen();
    }

    /// <summary>
    /// Builds the current draft by a list of the folder, or by the format alone for <c>null</c>. On refusal
    /// nothing changes and the status says why.
    /// </summary>
    private bool ApplyList(DeckCardListStore.Entry? entry)
    {
        var list = entry?.List is { } read ? Resolved(read) : null;
        if (PrepareList(list) is not { } prepared) return false;
        InstallList(prepared, list is null ? null : new AppliedList(entry!.Path, entry.List!.ToJson(), list));
        return true;
    }

    /// <summary>
    /// Reads the folder and brings the open draft in line with it: the list it is built by is applied anew when
    /// its file changed and dropped when the file is gone; a draft without a list gets the one remembered for
    /// it from the last visit.
    /// </summary>
    private void RestoreListForContext()
    {
        if (!ListsOffered) return;
        // A folder that cannot be read says nothing about its lists: what is in force stays, and stays remembered.
        if (!ReloadLists()) { SyncListChoice(); return; }
        var had = _appliedLists.TryGetValue(ContextKey, out var applied);
        DeckCardListStore.Entry? wanted;
        if (had) wanted = _lists.FirstOrDefault(entry => entry.Path == applied!.Path && entry.List is not null);
        else
        {
            var remembered = Memory?.ListFor(ContextKey);
            wanted = remembered is null ? null
                : _lists.FirstOrDefault(entry => entry.List is not null && Path.GetFileName(entry.Path) == remembered);
            if (remembered is not null && wanted is null) Memory?.SetList(ContextKey, null);
        }
        if (!string.Equals(wanted?.List?.ToJson(), had ? applied!.Json : null, StringComparison.Ordinal))
        {
            if (ApplyList(wanted))
            {
                if (had && wanted is null)
                {
                    Memory?.SetList(ContextKey, null);
                    SetzeStatus(UiLocalization.Text("deck_lists.gone", applied!.List.Name), true);
                }
                else if (had) SetzeStatus(UiLocalization.Text("deck_lists.changed", wanted!.Name));
            }
            // A remembered list this draft does not take is not tried on every visit. A list in force stays
            // in force, and remembered, when its new text could not be applied.
            else if (!had) Memory?.SetList(ContextKey, null);
        }
        SyncListChoice();
    }

    // ---------------------------------------------------------------- one card on the list

    private static string LevelText(int copies) => copies switch
    {
        0 => UiLocalization.Text("deck_lists.level.0"),
        1 => UiLocalization.Text("deck_lists.level.1"),
        2 => UiLocalization.Text("deck_lists.level.2"),
        _ => UiLocalization.Text("deck_lists.level.n", copies),
    };

    private void RefreshListLevel()
    {
        if (_inspectorLevelRow is null || _inspectorLevel is null || _inspectorLevelTitle is null) return;
        var entry = ActiveList;
        var card = _catalogueInspectedDefinition;
        _inspectorLevelRow.Visible = entry is not null && card is not null && ListLevels.Count > 0;
        if (entry?.List is not { } list || card is null || ListLevels.Count == 0) return;
        var levels = list.LevelsIn(GameKey, DeckCardLimits.BaseCap(_source));
        // Only a game that applies a list's number for unnamed cards has something to say about them.
        var fallback = list.IgnoredBy(GameKey).Default ? null : list.DefaultLimit;
        _syncingLists = true;
        _inspectorLevelTitle.Text = UiLocalization.Text("deck_lists.level.title", entry.Name);
        _inspectorLevel.TooltipText = UiLocalization.Text("deck_lists.level.help");
        var current = list.EntryFor(card);
        _inspectorLevel.Clear();
        void Add(int copies, string text)
        {
            _inspectorLevel.AddItem(text);
            _inspectorLevel.SetItemMetadata(_inspectorLevel.ItemCount - 1, copies);
            if (copies == (current ?? -1)) _inspectorLevel.Select(_inspectorLevel.ItemCount - 1);
        }
        Add(-1, fallback is { } unnamed ? UiLocalization.Text("deck_lists.level.free_default", LevelText(unnamed))
            : UiLocalization.Text("deck_lists.level.free"));
        foreach (var level in levels) Add(level, LevelText(level));
        // A number this game's rules have no use for still shows as what the file says, and as without effect.
        if (current is { } own && !levels.Contains(own))
            Add(own, ListLevels.Contains(1) ? LevelText(own) : UiLocalization.Text("deck_lists.level.ignored", LevelText(own)));
        _syncingLists = false;
    }

    /// <summary>Puts the inspected card on the list in force with this many copies, or takes it off for <c>null</c>.</summary>
    private void SetListLevel(int? copies)
    {
        if (!CanEditDeck() || ActiveList is not { List: { } list } entry || _catalogueInspectedDefinition is not { } card
            || list.EntryFor(card) == copies) { RefreshListLevel(); return; }
        if (SaveList(entry, list.With(card, copies)))
            SetzeStatus(copies is { } allowed ? UiLocalization.Text("deck_lists.level.set", card.Name, LevelText(allowed))
                : UiLocalization.Text("deck_lists.level.removed", card.Name));
        SyncListChoice();
    }

    /// <summary>
    /// Writes a changed list to its file. When the open draft is built by that list, the draft has to take the
    /// change first; if it does not, the file is left as it is and the status says why.
    /// </summary>
    private bool SaveList(DeckCardListStore.Entry entry, DeckCardList list)
    {
        if (ListStore is null) return false;
        var inForce = _appliedLists.TryGetValue(ContextKey, out var applied) && applied.Path == entry.Path;
        var resolved = inForce ? Resolved(list) : null;
        (IDeckSource Source, DeckBuilder Builder)? prepared = null;
        if (inForce && (prepared = PrepareList(resolved)) is null) return false;
        try { ListStore.Save(entry.GameId, list, entry.Path); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            SetzeStatus(UiLocalization.Text("deck_lists.save_failed", ex.Message), true);
            return false;
        }
        ReloadLists();
        if (prepared is { } ready) InstallList(ready, new AppliedList(entry.Path, list.ToJson(), resolved!));
        return true;
    }

    /// <summary>
    /// Why no copy of a card is taken: the list in force when it forbids the card, otherwise the sentence the
    /// rules give, as it comes.
    /// </summary>
    private string NotAllowedText(CardDefinition card) => ActiveList is { List: { } list } entry && list.EntryFor(card) == 0
        ? UiLocalization.Text("deck_lists.inspect.forbidden", entry.Name)
        : RulesText(DeckCardLimits.Refusal(_source, card)) ?? UiLocalization.Text("deck_workshop.inspect.not_allowed");
}
