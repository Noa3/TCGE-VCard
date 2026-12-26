// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using Godot;
using TCGEngine.Client.Localization;
using TCGEngine.Core;
using TCGEngine.Games.VCard;

namespace TCGEngine.Client.Presentation;

public partial class DeckBuilderScreen
{
    /// <summary>Public draft data only; opening consent is not an upload or download start.</summary>
    public event Action<string, IReadOnlyList<CardImageKey>>? PicturesRequested;
    private Button? _downloadImages;

    private Button BuildImageDownloadButton()
    {
        _downloadImages = MatchStyle.Button("deck_workshop.download_images");
        _downloadImages.Name = "DeckDownloadImages";
        UiActionGlyphs.Apply(_downloadImages, UiActionGlyph.Artwork);
        _downloadImages.TooltipText = "deck_workshop.download_images_help";
        _downloadImages.Pressed += RequestDeckPictures;
        RefreshImageDownloadAvailability();
        return _downloadImages;
    }

    // A game's pictures come from the addresses its catalogue records.
    private bool PicturesOffered =>
        ArtworkGameId is "vcard" ||
        false;

    private bool CanRequestDeckPictures => PicturesOffered
        && (_builder.Size > 0 || _builder.Leader is not null);

    private void RefreshImageDownloadAvailability()
    {
        if (_downloadImages is null) return;
        _downloadImages.Disabled = !CanRequestDeckPictures;
        _downloadImages.TooltipText = "deck_vcard.download_images_help";
    }

    private void RequestDeckPictures()
    {
        if (!CanAcceptDeckFileCallback() || !CanRequestDeckPictures
            || _loadConfirmation is not null || _closeConfirmation is not null) return;
        var ids = _builder.Cards.ToList();
        if (_builder.Leader is { } leader && !ids.Contains(leader.Id, StringComparer.OrdinalIgnoreCase))
            ids.Add(leader.Id);
        // Resolve only requested IDs in one catalogue pass. Keep multiplicity: even identical duplicates are ambiguous.
        var selected = ids.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var definitions = new Dictionary<string, (CardDefinition Card, int Count)>(StringComparer.OrdinalIgnoreCase);
        foreach (var definition in _source.All)
        {
            if (!selected.Contains(definition.Id)) continue;
            definitions[definition.Id] = definitions.TryGetValue(definition.Id, out var previous)
                ? (previous.Card, previous.Count + 1) : (definition, 1);
        }
        var keys = new List<CardImageKey>();
        foreach (var id in ids)
        {
            // Resolve exact selected IDs. A name fallback could silently replace the chosen printing.
            definitions.TryGetValue(id, out var match);
            if (match.Count != 1)
            {
                SetzeStatus(UiLocalization.Text("deck_workshop.images_identity_error", id, match.Count), true);
                return;
            }
            var card = match.Card;
            keys.Add(new CardImageKey(card.Name, card.SetCode, card.CollectorNumber));
            // A VCard version with a picture of its own is fetched beside the usual one.
            if (VCardSource?.Card(card.Id) is { } versioned)
                keys.AddRange(_builder.FinishCopies(card.Id).Select(copy => VCardVersions.OwnPicture(versioned, copy.Finish)).OfType<CardImageKey>());
        }
        var wanted = CardImageLibrary.NeededFor(keys);
        if (wanted.Count == 0) return;
        PicturesRequested?.Invoke(ArtworkGameId!, Array.AsReadOnly(wanted.ToArray()));
    }
}
