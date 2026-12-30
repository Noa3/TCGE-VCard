// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

namespace TCGEngine.Client.Presentation;

/// <summary>
/// The linked effect presentation names its history captions with this type; the browser edition has no history drawer, so
/// the type only carries the key and its arguments.
/// </summary>
public sealed class MatchHistoryText
{
    public string? Key { get; }
    public object[] Arguments { get; }
    private MatchHistoryText(string? key, object[] arguments) => (Key, Arguments) = (key, arguments);
    public static MatchHistoryText Of(string key, params object[] arguments) => new(key, arguments);
    public static MatchHistoryText Supplied(string text) => new(null, [text]);
}
