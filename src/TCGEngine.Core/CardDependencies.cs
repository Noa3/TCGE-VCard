// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Collections.Generic;

namespace TCGEngine.Core;

/// <summary>
/// An effect that can put a named card definition into the game.
/// </summary>
/// <remarks>
/// <para>
/// <b>Why an interface rather than a text search.</b> A bedeck's cards are not everything a match can
/// reach: an effect that creates a token, fetches a card or reveals one from outside the deck pulls in
/// a definition no seat named. A pre-match audit that only reads the deck lists is therefore certifying
/// less than the game can execute, and the first sign of it is an exception in the middle of a paid
/// resolution - after the mana is spent and the earlier effects of the same spell have already run.
/// </para>
/// <para>
/// An effect that can do that says which definitions it names, and the audit follows the references
/// transitively before the first card is dealt. An opaque effect that does not implement this is not
/// certified as dependency-free; it is simply not one of the effects the walk can follow, which is a
/// limit of the audit rather than a claim.
/// </para>
/// </remarks>
public interface IDeclaresCardDependency
{
    /// <summary>The definition ids this effect can bring into the game.</summary>
    IEnumerable<string> DefinitionIds { get; }
}
