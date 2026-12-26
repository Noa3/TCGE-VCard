// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

namespace TCGEngine.Core;

/// <summary>One required living player, kept separate from physical-card and stack targets.</summary>
public sealed class PlayerTargetSpec : ITargetSpec
{
    public PlayerTargetSpec() : this(false) { }

    public PlayerTargetSpec(bool opponentsOnly) => OpponentsOnly = opponentsOnly;

    public bool OpponentsOnly { get; }

    public IReadOnlyList<PlayerId> GetLegalPlayerTargets(MatchState state, PlayerId chooser) =>
        GetLegalPlayerTargets(state, chooser, null);

    /// <summary>Use the match's actual teams when resolving an opponent-only domain.</summary>
    public IReadOnlyList<PlayerId> GetLegalPlayerTargets(MatchState state, PlayerId chooser,
        IEnumerable<IReadOnlyList<PlayerId>>? teams) =>
        (OpponentsOnly ? state.OpponentsOf(chooser, teams) : state.Players)
            .Where(player => player.Id.IsValid && !player.HasLost).Select(player => player.Id).ToArray();

    public IReadOnlyList<CardInstanceId> GetLegalTargets(MatchState state, PlayerId chooser) => [];

    public string Describe() => OpponentsOnly ? "target opponent" : "target player";
}
