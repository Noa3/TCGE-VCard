// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

namespace TCGEngine.Client.Presentation;

public partial class DeckBuilderScreen
{
    /// <summary>Consent applies to the captured draft, not just a reusable mutable builder.</summary>
    private Func<bool> CaptureDraftConsent(bool includeInactiveDrafts)
    {
        var builder = _builder;
        var source = _source;
        var context = ContextKey;
        var text = builder.ToDeckFile();
        var visibleName = _name.Text;
        var inactive = includeInactiveDrafts
            ? _drafts.Select(entry => (entry.Key, Draft: entry.Value, Text: entry.Value.Builder.ToDeckFile())).ToArray()
            : null;
        return () => ReferenceEquals(_builder, builder) && ReferenceEquals(_source, source)
            && ContextKey == context && _name.Text == visibleName
            && string.Equals(builder.ToDeckFile(), text, StringComparison.Ordinal)
            && (inactive is null || _drafts.Count == inactive.Length && inactive.All(entry =>
                _drafts.TryGetValue(entry.Key, out var current) && ReferenceEquals(current, entry.Draft)
                && string.Equals(current.Builder.ToDeckFile(), entry.Text, StringComparison.Ordinal)));
    }
}
