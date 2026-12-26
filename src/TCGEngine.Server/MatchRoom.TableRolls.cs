// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Security.Cryptography;

namespace TCGEngine.Server;

public sealed partial class MatchRoom
{
    // One quota per SEAT, not per session: a seat that disconnects and rejoins keeps the throws it
    // has already spent, and a session id that changes on reconnect must not hand the same seat a
    // fresh bucket. Capacity and refill are the lead's reused-ChatQuota decision (3 throws, one per
    // 2 seconds) - a dedicated bucket, not the session's general chat-send quota, so a run of plain
    // chat messages cannot exhaust a player's throws and a run of throws cannot exhaust their chat.
    private readonly Dictionary<int, ChatQuota> _tableRollQuotas = new();

    private ChatQuota TableRollQuotaFor(int seatIndex)
    {
        if (!_tableRollQuotas.TryGetValue(seatIndex, out var quota))
            _tableRollQuotas[seatIndex] = quota = new ChatQuota(capacity: 3, refillSeconds: 2);
        return quota;
    }

    /// <summary>
    /// Draws a free throw's result from the cryptographic RNG and renders the one English sentence
    /// every chat member reads - never from the match's own seeded stream, so a throw can neither
    /// change nor predict any shuffle or draw the match makes.
    /// </summary>
    /// <remarks>
    /// Whole sentences per case, no helper picking a word into an interpolated hole beyond the
    /// name, the numbers and the fixed nouns - see the game-module-integration skill's standing rule
    /// on server text: the client's scanner reads each call site as one template.
    /// </remarks>
    internal static string TableRollSentence(string rollerName, TableRollKind kind, int sides, int count)
    {
        var faces = kind == TableRollKind.Coin ? 2 : sides;
        var results = new int[count];
        for (var i = 0; i < count; i++)
            results[i] = RandomNumberGenerator.GetInt32(1, faces + 1);
        return TableRollSentenceFor(rollerName, kind, sides, results);
    }

    /// <summary>The sentence for already-drawn results, split out so a test can pin the wording to fixed results.</summary>
    internal static string TableRollSentenceFor(string rollerName, TableRollKind kind, int sides, IReadOnlyList<int> results)
    {
        if (kind == TableRollKind.Coin)
        {
            // Coin result 1 = heads, 2 = tails. Each face is a literal word in its own sentence, never a word
            // put into a hole: the client translates server sentences by template, and an English word inside a
            // hole would stay English in every other language.
            if (results.Count == 1)
                return results[0] == 1 ? $"{rollerName} flipped a coin: heads." : $"{rollerName} flipped a coin: tails.";
            var heads = results.Count(r => r == 1);
            return $"{rollerName} flipped {results.Count} coins: {heads} × heads, {results.Count - heads} × tails.";
        }

        return results.Count == 1
            ? $"{rollerName} rolled a d{sides}: {results[0]}."
            : $"{rollerName} rolled {results.Count}d{sides}: {string.Join(" + ", results)} = {results.Sum()}.";
    }
}
