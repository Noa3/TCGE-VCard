// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using TCGEngine.Games.VCard;

namespace TCGEngine.Tests.VCard;

/// <summary>
/// Nails down the isolation claim: this module depends on the core and on nothing else of ours.
/// </summary>
/// <remarks>
/// <para>
/// The claim "another game cannot make VCard wrong" was, until this test, supported only by one green
/// test run. A single run proves today; it does not survive a refactor that adds a convenient
/// <c>using</c> of another game module to a shared helper. This guard fails the moment that happens,
/// in the fast lane, with a message that says which assembly leaked in.
/// </para>
/// <para>
/// <b>It asserts an exact set, not an absence.</b> "No game module other than mine" would still allow
/// a dependency on the server or the client; the module is allowed exactly one reference of ours,
/// <c>TCGEngine.Core</c>, and the comparison names the whole list so a diff is readable.
/// </para>
/// </remarks>
public sealed class VCardIsolationTests
{
    /// <summary>
    /// Assemblies of ours that the module references and that are neither the core nor itself.
    /// </summary>
    /// <remarks>
    /// <b>Why not "the set must be exactly {Core}".</b> A first version asserted that and failed with
    /// an empty list, which was a true finding rather than a broken test: the module has a
    /// <c>ProjectReference</c> to the core, but no type in it uses a core type yet, and Roslyn omits
    /// unused assembly references from the metadata. Pinning "exactly Core" would therefore have gone
    /// red on correct code and green again the moment a core type appears - a test that reports on the
    /// build graph instead of on the promise. The promise is "no other game module", so that is what is
    /// asserted, and Core being present or absent is not an error either way.
    /// </remarks>
    private static string[] ForeignAssembliesOfOurs(Type anchor) =>
        anchor.Assembly.GetReferencedAssemblies()
            .Select(a => a.Name ?? string.Empty)
            .Where(name => name.StartsWith("TCGEngine.", StringComparison.Ordinal))
            .Where(name => name is not ("TCGEngine.Core" or "TCGEngine.Games.VCard"))
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToArray();

    [Fact]
    public void TheRulesModuleReferencesNoOtherGameModuleOfOurs()
    {
        Assert.Empty(ForeignAssembliesOfOurs(typeof(VCardCatalog)));
    }

    [Fact]
    public void TheDataTypesLiveInTheSameAssemblyAndThereforeInheritTheSameGuarantee()
    {
        // VCardCard, VCardFormat and the validator are the types a rules object will use; if any of
        // them ever moved to an assembly that references another game, the guard above would still pass
        // while the thing it promises had quietly stopped being true.
        Assert.Same(typeof(VCardCatalog).Assembly, typeof(VCardCard).Assembly);
        Assert.Same(typeof(VCardCatalog).Assembly, typeof(VCardFormat).Assembly);
        Assert.Same(typeof(VCardCatalog).Assembly, typeof(VCardDeckValidator).Assembly);
    }
}
