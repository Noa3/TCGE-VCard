// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

namespace TCGEngine.Core;

/// <summary>
/// Asks several providers in order and takes the first answer that is not "not offered".
/// </summary>
/// <remarks>
/// <para>
/// <b>Why the chain, and why not a menu.</b> A repository can hold more than one game, and the games
/// do not agree on where a card comes from. Published sets are printed: they
/// carry a set code and a collector number, and a public service has a picture of each one. The
/// set written for a project is - no set code, no collector number, no printing -
/// and no service is going to have a picture of "Granite Titan".
///
/// </para>
/// <para>
/// <b>A setting per game would have been the wrong answer.</b> It asks the player to know something
/// they cannot: which of several services happens to carry this deck. And it is wrong the moment a
/// repository gains a second set that is published and a second that is not. The card already says
/// which world it belongs to, so the card decides.
/// </para>
/// <para>
/// <b>"Not offered" is passed through, and a failure is not.</b> A provider that has no answer for a
/// card is the expected case and the next one gets the question. A provider that <i>fails</i> - the
/// network is down, the folder is unreadable - is a real error, and swallowing it would let a
/// healthy second provider paper over a broken first one and report success. So a failure propagates
/// and only an honest "no" moves the question along.
/// </para>
/// </remarks>
public sealed class FallbackCardImageProvider : ICardImageProvider
{
    private readonly ICardImageProvider[] _provider;

    /// <summary>Creates a chain. The order is the order of asking.</summary>
    /// <param name="providers">
    /// At least one. The first is the preferred source and the one the dialog names, because a
    /// player agreeing to a download deserves to know which one it will actually try first.
    /// </param>
    public FallbackCardImageProvider(params ICardImageProvider[] providers)
    {
        ArgumentNullException.ThrowIfNull(providers);

        if (providers.Length == 0)
            throw new ArgumentException("A chain needs at least one provider.", nameof(providers));

        if (providers.Any(p => p is null))
            throw new ArgumentException("A chain does not accept a missing provider.", nameof(providers));

        _provider = providers;
    }

    /// <summary>The chain, in the order it will be asked.</summary>
    public IReadOnlyList<ICardImageProvider> Providers => _provider;

    /// <inheritdoc/>
    public string Name => string.Join(" then ", _provider.Select(p => p.Name));

    /// <inheritdoc/>
    public async Task<CardImageFetch?> FetchAsync(
        CardImageKey key, CancellationToken cancellation = default)
    {
        ArgumentNullException.ThrowIfNull(key);

        foreach (var provider in _provider)
        {
            cancellation.ThrowIfCancellationRequested();

            var fetch = await provider.FetchAsync(key, cancellation).ConfigureAwait(false);

            if (fetch is not null)
                return fetch;
        }

        return null;
    }
}