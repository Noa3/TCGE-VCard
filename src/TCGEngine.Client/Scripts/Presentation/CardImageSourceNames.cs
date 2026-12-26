// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>A picture source the dialog names from the catalogue; fetching stays the wrapped provider's.</summary>
/// <remarks>
/// <see cref="Name"/> keeps the wrapped provider's own (English, diagnostic) name; what a player reads is
/// <see cref="NameKey"/> with <see cref="NameArguments"/>, put into words by <see cref="CardImageSourceNames"/>.
/// </remarks>
public sealed class NamedCardImageSource : ICardImageProvider
{
    private readonly ICardImageProvider _inner;
    private readonly object[] _arguments;

    public NamedCardImageSource(ICardImageProvider inner, string nameKey, params object[] nameArguments)
    {
        ArgumentNullException.ThrowIfNull(inner);
        ArgumentException.ThrowIfNullOrWhiteSpace(nameKey);
        _inner = inner;
        NameKey = nameKey;
        _arguments = nameArguments;
    }

    public ICardImageProvider Inner => _inner;
    public string NameKey { get; }
    public IReadOnlyList<object> NameArguments => _arguments;
    public string Name => _inner.Name;

    public Task<CardImageFetch?> FetchAsync(CardImageKey key, CancellationToken cancellation = default) =>
        _inner.FetchAsync(key, cancellation);
}

/// <summary>The "source" line of the picture dialog, in the player's language.</summary>
/// <remarks>
/// <para>
/// <b>The chain is read, not its joined name.</b> <see cref="FallbackCardImageProvider.Name"/> joins English names with
/// "then", and a game's and a deck's own-card folder both read "Local folder (own-cards)". The dialog walks the chain
/// instead: a named source gets its catalogue wording, any other local folder a localized "local folder" with its
/// folder name, and the order of asking is shown with arrows.
/// </para>
/// <para>
/// <b>A remote service keeps the name it gives itself</b> (its own name): that is a proper name, not a caption.
/// </para>
/// </remarks>
public static class CardImageSourceNames
{
    public const string GameOwnCards = "images.source.game_own_cards";
    public const string DeckOwnCards = "images.source.deck_own_cards";
    public const string DeckCache = "images.source.deck_cache";

    /// <summary>Wraps <paramref name="provider"/> so the dialog names it with <paramref name="nameKey"/>.</summary>
    public static ICardImageProvider Named(ICardImageProvider provider, string nameKey, params object[] nameArguments) =>
        new NamedCardImageSource(provider, nameKey, nameArguments);

    /// <summary>The sources in the order they are asked, worded by <paramref name="text"/> (key, arguments).</summary>
    public static string Describe(ICardImageProvider provider, Func<string, object[], string> text)
    {
        ArgumentNullException.ThrowIfNull(provider);
        ArgumentNullException.ThrowIfNull(text);
        return provider switch
        {
            FallbackCardImageProvider chain => chain.Providers.Select(source => Describe(source, text))
                .Aggregate((asked, next) => text("images.source.chain", [asked, next])),
            NamedCardImageSource named => text(named.NameKey, named.NameArguments.ToArray()),
            LocalCardImageProvider local => text("images.source.local_folder",
                [Path.GetFileName(local.Root.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar))]),
            _ => provider.Name,
        };
    }
}
