// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Reflection;
using System.Runtime.CompilerServices;
using TCGEngine.Core;

namespace TCGEngine.Client.Presentation;

/// <summary>Copies of a <see cref="PlayerView"/>; pure, so a test can hold it.</summary>
public static class LessonViews
{
    private static readonly FieldInfo[] Fields = typeof(PlayerView)
        .GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

    private static readonly PropertyInfo Offers = typeof(PlayerView).GetProperty(nameof(PlayerView.LegalActions))!;
    private static readonly PropertyInfo Decisions = typeof(PlayerView).GetProperty(nameof(PlayerView.PendingDecisions))!;

    /// <summary>
    /// The same view with other offers. Every field is copied (a shallow copy: the lists are shared, never
    /// mutated); only <see cref="PlayerView.LegalActions"/> differs. The offers must be instances of the
    /// original list, so a command built from them is still one the engine made.
    /// </summary>
    public static PlayerView WithOffers(PlayerView view, IReadOnlyList<LegalAction> offers) => WithView(view, offers, null);

    /// <summary>
    /// <see cref="WithOffers"/> and, when <paramref name="decisions"/> is given, narrowed questions too: each must be one of the
    /// view's own questions with a subset of its options (the lesson never invents an option).
    /// </summary>
    public static PlayerView WithView(PlayerView view, IReadOnlyList<LegalAction> offers, IReadOnlyList<DecisionView>? decisions)
    {
        ArgumentNullException.ThrowIfNull(view);
        ArgumentNullException.ThrowIfNull(offers);
        if (offers.Any(offer => !view.LegalActions.Any(original => ReferenceEquals(original, offer))))
            throw new ArgumentException("A lesson may only narrow the offers, never add one.", nameof(offers));
        var copy = (PlayerView)RuntimeHelpers.GetUninitializedObject(typeof(PlayerView));
        foreach (var field in Fields) field.SetValue(copy, field.GetValue(view));
        Offers.SetValue(copy, offers);
        if (decisions is not null)
        {
            if (decisions.Any(narrowed => !view.PendingDecisions.Any(original => original.Id == narrowed.Id
                    && narrowed.Options.All(option => original.Options.Contains(option)))))
                throw new ArgumentException("A lesson may only narrow the options of a question, never add one.", nameof(decisions));
            Decisions.SetValue(copy, decisions);
        }
        return copy;
    }
}
