// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

// Local dressing, not a deck classifier, mana-payment estimate or substitute for rules state.
// What a seat's disclosed cards say about its district is read by the table's game (ReadGame); without one the
// district stays plain.
internal readonly partial record struct DistrictSignals(int Kind, float Mix, float Snow, bool Night, bool Slivers)
{
    // A resource piece may style the older resource district; only a land cuts quartz into the court.
    public int ColourlessLands { get; init; }

    static partial void ReadGame(IReadOnlyList<CardView> cards, PlayerId seat, EnvironmentWeights colours, bool night, ref DistrictSignals district);
    static partial void GameNight(IReadOnlyList<CardView> cards, ref bool night);

    // Without an authoritative global clock, show the light of a disclosed day/night face.
    // Never change lighting from a wall clock, a turn number, private casts or a guessed transform.
    public static bool DisclosedNight(IReadOnlyList<CardView> cards)
    {
        var night = false;
        GameNight(cards, ref night);
        return night;
    }

    public static DistrictSignals Read(IReadOnlyList<CardView> cards, PlayerId seat, EnvironmentWeights colours, bool night)
    {
        var district = new DistrictSignals(0, 0, 0, false, false);
        ReadGame(cards, seat, colours, night, ref district);
        return district;
    }
}
