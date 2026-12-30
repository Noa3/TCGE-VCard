// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

namespace TCGEngine.Client;

/// <summary>
/// Replaces a small file as a whole: written beside it first, then moved over it. A phone ends an app without asking, also in the
/// middle of a write, and half a settings file reads as none.
/// </summary>
internal static partial class WholeFile
{
    /// <summary>Lets <paramref name="write"/> fill a temporary file and puts it in the place of <paramref name="path"/> when that said it worked.</summary>
    /// <returns>Whether the file was replaced; otherwise it is what it was.</returns>
    /// <exception cref="IOException">The folder cannot be written.</exception>
    public static bool Replace(string path, Func<string, bool> write)
    {
        var temporary = path + ".writing-" + Guid.NewGuid().ToString("N");
        try
        {
            if (!write(temporary)) return false;
            File.Move(temporary, path, overwrite: true);
            return true;
        }
        finally
        {
            try { if (File.Exists(temporary)) File.Delete(temporary); }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) { /* What the write said remains the answer. */ }
        }
    }

    public static void Write(string path, string text) => Replace(path, temporary => { File.WriteAllText(temporary, text); return true; });
}
