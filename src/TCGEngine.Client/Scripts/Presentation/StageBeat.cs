// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

namespace TCGEngine.Client.Presentation;

/// <summary>How far the party has come. Derived from public match facts only: points, the phase, a running combat, the result.</summary>
public enum PartyLevel { Warmup, Groove, Show, Combat, MatchPoint, Finale }

/// <summary>What the stage has to know about the music at this moment.</summary>
/// <param name="Position">Beats since the music began, with the fraction of the running beat; never runs backwards.</param>
/// <param name="Tempo">Beats per minute; 0 while no clock runs, then the stage keeps its own calm motion.</param>
/// <param name="Bass">Strength of the bass drum and the bass now, 0 to 1.</param>
/// <param name="Energy">Loudness of everything that plays now, 0 to 1.</param>
/// <remarks>The clock also runs with the music muted, so the show does not stop for a player who listens to something else.</remarks>
public readonly record struct StageBeat(double Position, float Tempo, float Bass, float Energy, PartyLevel Level)
{
    /// <summary>0 on the beat, rising towards 1 just before the next one.</summary>
    public float Phase => (float)(Position - Math.Floor(Position));
}
