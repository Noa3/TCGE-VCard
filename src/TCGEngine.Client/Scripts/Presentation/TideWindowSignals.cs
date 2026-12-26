// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>Read only the caller's currently disclosed battlefield projection. No retained identities.</summary>
/// <remarks>Whether a seat's cards call for the sunken city and the swimmers is the table's game's reading (ReadGame).</remarks>
public static partial class TideWindowSignals
{
    static partial void ReadGame(IReadOnlyList<CardView> publicCards, PlayerId id, ref bool city, ref bool swimmers);

    public static (bool City, bool Swimmers) Read(IReadOnlyList<CardView> publicCards, PlayerId id)
    {
        bool city = false, swimmers = false;
        ReadGame(publicCards, id, ref city, ref swimmers);
        return (city, swimmers);
    }
}
