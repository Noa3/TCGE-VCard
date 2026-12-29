// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;
using TCGEngine.Core;
using TCGEngine.Games.VCard;

namespace TCGEngine.Client.Presentation;

/// <summary>
/// The workshop's deck completion for VCard: one button that fills an unfinished deck to a legal one around the cards
/// the player put in, or builds a new deck when there is none, and one undo that takes the whole addition back.
/// </summary>
/// <remarks>
/// <para>
/// <b>The module decides what is added</b> (<see cref="VCardDeckCompleter"/>); this part only puts the answer into the
/// draft, says in one line what happened and remembers it for the undo. The player's own cards are never touched: the
/// undo removes exactly the copies that were added, and is offered only while the deck is still the one the addition
/// made (any other edit makes the addition the player's own).
/// </para>
/// <para>
/// <b>Pressing again.</b> While the deck is still the one the last press made, the button offers another version: the
/// last addition is taken back and a different one is made, so the single undo still returns to what the player had.
/// </para>
/// </remarks>
public partial class DeckBuilderScreen
{
    private Button? _vcardComplete, _vcardUndo;
    private Label? _vcardCompleteNote;
    private Control? _vcardCompleteBlock;
    private Func<string>? _vcardNoteText;
    private bool _vcardNoteWarning;
    // The deck the line talks about: once the deck is another one the line is gone.
    private IReadOnlyList<(string Id, int Count)> _vcardNoteDeck = [];

    /// <summary>The last addition: what was added and the deck it made, so the undo is offered only while the deck is that deck.</summary>
    private sealed record VCardAddition(IReadOnlyList<(string Id, int Count)> Added, IReadOnlyList<(string Id, int Count)> Made, bool FromNothing);

    private VCardAddition? _vcardAddition;

    /// <summary>A seed for the next press; a check sets it to repeat a deck.</summary>
    internal int? VCardCompleteSeed { get; set; }

    private Control BuildVCardCompleteBlock()
    {
        var block = FrontendStyle.Column(4); block.Name = "DeckCompleteBlock";
        var row = new HFlowContainer { Name = "DeckCompleteRow" };
        row.AddThemeConstantOverride("h_separation", 6); row.AddThemeConstantOverride("v_separation", 6);
        _vcardComplete = FrontendStyle.Action("deck_vcard.complete.button", primary: true); _vcardComplete.Name = "DeckComplete";
        _vcardComplete.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _vcardComplete.AutoTranslateMode = AutoTranslateModeEnum.Disabled;
        UiActionGlyphs.Apply(_vcardComplete, UiActionGlyph.Cast);
        _vcardComplete.Pressed += () => { if (CanUseWorkshopFileButton(_vcardComplete) && CanEditDeck()) CompleteVCardDeck(); };
        row.AddChild(_vcardComplete);
        _vcardUndo = FrontendStyle.Action("deck_vcard.complete.undo"); _vcardUndo.Name = "DeckCompleteUndo";
        _vcardUndo.AutoTranslateMode = AutoTranslateModeEnum.Disabled;
        UiActionGlyphs.Apply(_vcardUndo, UiActionGlyph.Back);
        _vcardUndo.Pressed += () => { if (CanUseWorkshopFileButton(_vcardUndo) && CanEditDeck()) UndoVCardCompletion(); };
        row.AddChild(_vcardUndo);
        block.AddChild(row);
        _vcardCompleteNote = FrontendStyle.Text("", 14, MatchStyle.Muted, true); _vcardCompleteNote.Name = "DeckCompleteNote";
        _vcardCompleteNote.AutoTranslateMode = AutoTranslateModeEnum.Disabled;
        block.AddChild(_vcardCompleteNote);
        _vcardCompleteBlock = block;
        RefreshVCardComplete();
        return block;
    }

    /// <summary>The deck's cards and copies, one entry per card.</summary>
    private List<(string Id, int Count)> HeldCards() => _builder.Cards.Select(id => (id, _builder.CountOf(id))).ToList();

    private static bool SameCards(IEnumerable<(string Id, int Count)> a, IEnumerable<(string Id, int Count)> b)
    {
        var left = a.Where(e => e.Count > 0).OrderBy(e => e.Id, StringComparer.Ordinal).ToList();
        var right = b.Where(e => e.Count > 0).OrderBy(e => e.Id, StringComparer.Ordinal).ToList();
        return left.SequenceEqual(right);
    }

    /// <summary>True while the deck is exactly the one the last addition made.</summary>
    private bool AdditionStands => _vcardAddition is { } addition && SameCards(HeldCards(), addition.Made);

    /// <summary>The button's wording and the undo's visibility, from the deck as it is now.</summary>
    private void RefreshVCardComplete()
    {
        if (_vcardComplete is null || _vcardUndo is null || _vcardCompleteBlock is null) return;
        var vcard = VCardSource is not null;
        _vcardCompleteBlock.Visible = vcard;
        if (!vcard) return;
        if (_vcardAddition is not null && !AdditionStands) _vcardAddition = null;
        var again = _vcardAddition is not null;
        var nothing = again ? _vcardAddition!.FromNothing : _builder.Size == 0;
        _vcardComplete.Text = UiLocalization.Text(nothing
            ? again ? "deck_vcard.complete.button_random_again" : "deck_vcard.complete.button_random"
            : again ? "deck_vcard.complete.button_again" : "deck_vcard.complete.button");
        _vcardComplete.TooltipText = UiLocalization.Text(nothing ? "deck_vcard.complete.help_random" : "deck_vcard.complete.help",
            VCardSource!.Format.DeckSize);
        _vcardComplete.Disabled = !CanEditDeck();
        _vcardUndo.Text = UiLocalization.Text("deck_vcard.complete.undo");
        _vcardUndo.TooltipText = UiLocalization.Text("deck_vcard.complete.undo_help");
        _vcardUndo.Visible = again;
        _vcardUndo.Disabled = !CanEditDeck();
        if (_vcardNoteText is not null && !SameCards(HeldCards(), _vcardNoteDeck)) _vcardNoteText = null;
        if (_vcardCompleteNote is not null)
        {
            _vcardCompleteNote.Text = _vcardNoteText?.Invoke() ?? "";
            _vcardCompleteNote.Visible = _vcardCompleteNote.Text.Length > 0;
            _vcardCompleteNote.AddThemeColorOverride("font_color", _vcardNoteWarning ? MatchStyle.Danger : MatchStyle.Muted);
        }
    }

    private void SayCompletion(Func<string> text, bool warning = false)
    {
        _vcardNoteText = text; _vcardNoteWarning = warning; _vcardNoteDeck = HeldCards();
        RefreshVCardComplete();
    }

    private void CompleteVCardDeck()
    {
        if (VCardSource is not { } vcard) return;
        // Another version of the last press: its cards go first, then the same question is asked of what the player had.
        var tookBack = AdditionStands;
        if (tookBack) TakeBackAddition();
        var held = HeldCards();
        var completer = new VCardDeckCompleter(vcard.Catalogue, vcard.Format);
        var result = completer.Complete(held, VCardCompleteSeed ?? Random.Shared.Next());
        switch (result.Outcome)
        {
            case VCardCompletionOutcome.AlreadyComplete:
                SayCompletion(() => UiLocalization.Text("deck_vcard.complete.nothing_to_add", vcard.Format.DeckSize));
                if (tookBack) NeuZeichnen();
                return;
            case VCardCompletionOutcome.Refused:
                SayCompletion(() => RefusalText(vcard, result), warning: true);
                if (tookBack) NeuZeichnen();
                return;
        }

        var done = new List<(string Id, int Count)>();
        foreach (var (id, count) in result.Added)
        {
            var refusal = _builder.Add(id, count);
            if (refusal is not null)
            {
                // Whatever the builder took is given back: the deck stays as the player had it.
                foreach (var (taken, copies) in done) _builder.Remove(taken, copies);
                SayCompletion(() => UiLocalization.Text("deck_vcard.complete.failed", refusal), warning: true);
                NeuZeichnen();
                return;
            }
            done.Add((id, count));
        }

        _vcardAddition = new VCardAddition(result.Added, HeldCards(), result.FromNothing);
        SayCompletion(AddedLine(vcard, result));
        NeuZeichnen();
    }

    private void UndoVCardCompletion()
    {
        if (!AdditionStands) { _vcardAddition = null; RefreshVCardComplete(); return; }
        var copies = _vcardAddition!.Added.Sum(entry => entry.Count);
        TakeBackAddition();
        SayCompletion(() => UiLocalization.Text("deck_vcard.complete.undone", copies));
        NeuZeichnen();
    }

    private void TakeBackAddition()
    {
        if (_vcardAddition is not { } addition) return;
        foreach (var (id, count) in addition.Added) _builder.Remove(id, count);
        _vcardAddition = null;
    }

    /// <summary>The one line that says what was added; built from the result, in the language of the moment.</summary>
    private Func<string> AddedLine(VCardDeckSource vcard, VCardCompletion result)
    {
        int Copies(VCardCardKind kind) => result.Added.Where(e => vcard.Card(e.Id)?.Kind == kind).Sum(e => e.Count);
        var vt = Copies(VCardCardKind.Vt); var mascot = Copies(VCardCardKind.Mascot);
        var world = Copies(VCardCardKind.World); var support = Copies(VCardCardKind.Support);
        var elements = result.Elements ?? [];
        var total = result.AddedCopies;
        var fromNothing = result.FromNothing;
        return () =>
        {
            var named = elements.Count == 0 ? "–" : string.Join(UiLocalization.Text("deck_vcard.list_separator"),
                elements.Select(element => VCardWorkshopText.Element(element, Text)));
            return fromNothing
                ? UiLocalization.Text("deck_vcard.complete.built", named, vt, mascot, world, support)
                : UiLocalization.Text("deck_vcard.complete.added", total, vt, mascot, world, support);
        };
    }

    private string RefusalText(VCardDeckSource vcard, VCardCompletion result) => result.Refusal switch
    {
        VCardCompletionRefusal.TooManyCards => UiLocalization.Text("deck_vcard.complete.refused_cards", result.Number, result.Limit),
        VCardCompletionRefusal.TooManyCopies => UiLocalization.Text("deck_vcard.complete.refused_copies", result.CardName, result.Number, result.Limit),
        VCardCompletionRefusal.TooManyElements => UiLocalization.Text("deck_vcard.complete.refused_elements", result.Number, result.Limit,
            string.Join(UiLocalization.Text("deck_vcard.list_separator"), (result.Elements ?? []).Select(element => VCardWorkshopText.Element(element, Text)))),
        VCardCompletionRefusal.FullButIllegal => UiLocalization.Text("deck_vcard.complete.refused_full", result.Number),
        VCardCompletionRefusal.UnknownCard => UiLocalization.Text("deck_vcard.complete.refused_unknown", result.CardName),
        VCardCompletionRefusal.NotPlayable => UiLocalization.Text("deck_vcard.complete.refused_unplayable", result.CardName),
        _ => UiLocalization.Text("deck_vcard.complete.failed", result.Refusal.ToString()),
    };
}
