// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Globalization;

namespace TCGEngine.Client.Presentation;

/// <summary>Measured compact labels only; authoritative counter data remains unchanged.</summary>
public static class CardCounterLabels
{
    public const float MaximumWidth = 190;
    private const string Separator = " · ";
    private const string More = " · …";

    public static string Compact(IReadOnlyList<(string Type, int Amount)> counters, Func<string, float> measure)
    {
        ArgumentNullException.ThrowIfNull(counters);
        ArgumentNullException.ThrowIfNull(measure);
        if (counters.Count == 0) return "";
        bool Fits(string text) => measure(text) is var width && float.IsFinite(width) && width >= 0 && width <= MaximumWidth;
        var labels = counters.Select(counter => $"{counter.Type} ×{counter.Amount.ToString(CultureInfo.InvariantCulture)}").ToArray();
        var complete = string.Join(Separator, labels);
        if (Fits(complete)) return complete;

        var selected = "";
        for (var index = 0; index < labels.Length; index++)
        {
            var candidate = selected.Length == 0 ? labels[index] : selected + Separator + labels[index];
            if (!Fits(candidate + (index + 1 < labels.Length ? More : ""))) break;
            selected = candidate;
        }
        if (selected.Length > 0) return selected + More;

        // Never clip the first quantity to make room for a long type. Elide only
        // whole Unicode text elements, and explicitly mark additional list entries.
        var name = counters[0].Type ?? "";
        var tail = " ×" + counters[0].Amount.ToString(CultureInfo.InvariantCulture) + (counters.Count > 1 ? More : "");
        if (!Fits("…" + tail)) return Fits("…") ? "…" : "";
        var starts = StringInfo.ParseCombiningCharacters(name);
        var low = 0; var high = starts.Length; var result = "…" + tail;
        while (low < high)
        {
            var middle = (low + high + 1) / 2;
            var end = middle == starts.Length ? name.Length : starts[middle];
            var candidate = name[..end] + "…" + tail;
            if (Fits(candidate)) { low = middle; result = candidate; }
            else high = middle - 1;
        }
        return result;
    }
}
