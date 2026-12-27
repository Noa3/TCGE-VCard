// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;
using TCGEngine.Client.Net;
using TCGEngine.Client.Presentation;
using TCGEngine.Games.VCard;

namespace TCGEngine.Client;

/// <summary>
/// The decks "VCard against the bot" offers for either side: the four starters, then the player's own from the workshop.
/// </summary>
/// <remarks>
/// <b>An own deck that is not legal is listed and says why.</b> It can be chosen, its line names what is missing, and the
/// start button waits: a deck that silently is not in the list looks like a lost one.
/// </remarks>
public partial class App
{
    /// <summary>One line of the list; a starter deck, one of the player's own, or (both null) the heading between them.</summary>
    private sealed record QuickVCardDeck(int Starter = -1, VCardOwnDeck? Own = null)
    {
        public bool Chosen => Starter >= 0 || Own is not null;

        public string Picture => Own is { } own ? VCardDeckShelf.Picture(own) : VCardDeckLabels.Picture(VCardStarterChoices[Math.Max(0, Starter)].Deck);

        /// <summary>What a match gets: a starter by its id, an own deck as text under the match's format.</summary>
        public VCardQuickMatch.Deck For(VCardFormat format) => Own is { } own
            ? new VCardQuickMatch.Deck("", own.Name, VCardDeckShelf.ForFormat(own.Text, format.Name))
            : new VCardQuickMatch.Deck(VCardStarterChoices[Starter].Deck);
    }

    private static IReadOnlyList<QuickVCardDeck> QuickVCardDecks()
    {
        var decks = Enumerable.Range(0, VCardStarterChoices.Length).Select(index => new QuickVCardDeck(index)).ToList();
        var own = VCardDeckShelf.Own(WorkshopLibrary(), PictureCatalogue);
        if (own.Count == 0) return decks;
        decks.Add(new QuickVCardDeck());
        decks.AddRange(own.Select(deck => new QuickVCardDeck(Own: deck)));
        return decks;
    }

    /// <summary>A list of the decks, opened on the one remembered: an own deck by its file, else a starter by its place.</summary>
    private static OptionButton VCardDeckChoice(string name, IReadOnlyList<QuickVCardDeck> decks, string ownFile, int starter)
    {
        var choice = FrontendStyle.Choice(name);
        for (var index = 0; index < decks.Count; index++)
        {
            var deck = decks[index];
            if (!deck.Chosen) { choice.AddSeparator(UiLocalization.Text("quick_vcard.own_decks")); continue; }
            choice.AddItem(deck.Own is { } own ? own.Name : VCardStarterChoices[deck.Starter].Key);
            // The player named an own deck; it is shown as written, never looked up as a text key.
            if (deck.Own is not null) choice.SetItemAutoTranslateMode(index, Node.AutoTranslateModeEnum.Disabled);
        }
        var remembered = ownFile.Length == 0 ? -1 : decks.ToList().FindIndex(deck => deck.Own is { } own && string.Equals(own.File, ownFile, StringComparison.Ordinal));
        choice.Select(remembered >= 0 ? remembered : starter);
        return choice;
    }

    /// <summary>
    /// The deck folder of a quick match's own server, emptied before each match. A guest is a new owner in every match, so
    /// in the shared folder each match with an own deck would leave a copy nobody can reach again.
    /// </summary>
    private static string QuickMatchDeckFolder()
    {
        var folder = Path.Combine(ProjectSettings.GlobalizePath("user://quick-match-decks"), System.Environment.ProcessId.ToString(System.Globalization.CultureInfo.InvariantCulture));
        try
        {
            // Folders of earlier runs go too, except one another running client may still be using.
            var parent = Path.GetDirectoryName(folder)!;
            if (Directory.Exists(parent))
                foreach (var old in Directory.GetDirectories(parent))
                    if (old == folder || Directory.GetLastWriteTimeUtc(old) < DateTime.UtcNow.AddDays(-1)) Directory.Delete(old, recursive: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            GD.PushWarning("Old quick-match decks were not removed: " + ex.GetType().Name);
        }
        return folder;
    }
}
