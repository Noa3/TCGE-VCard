// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Runtime.InteropServices;
using System.Text;

namespace TCGEngine.Client.Net;

/// <summary>Opt-in Windows Credential Manager storage, scoped to the exact server and account.</summary>
internal static class RememberedAccountSecret
{
    internal static bool Supported => OperatingSystem.IsWindows();
    private static string Target(string address, string name) => "TCGEngine/account/" + Convert.ToHexString(
        System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(address + "\n" + name)));

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct Credential
    {
        public uint Flags, Type;
        public string TargetName;
        public string? Comment;
        public long LastWritten;
        public uint BlobSize;
        public IntPtr Blob;
        public uint Persist, AttributeCount;
        public IntPtr Attributes;
        public string? TargetAlias, UserName;
    }
    [DllImport("advapi32.dll", EntryPoint = "CredWriteW", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool Write(ref Credential credential, uint flags);
    [DllImport("advapi32.dll", EntryPoint = "CredReadW", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool Read(string target, uint type, uint flags, out IntPtr credential);
    [DllImport("advapi32.dll", EntryPoint = "CredDeleteW", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool Delete(string target, uint type, uint flags);
    [DllImport("advapi32.dll")]
    private static extern void CredFree(IntPtr credential);

    internal static bool Save(string address, string name, string password)
    {
        if (!Supported) return false;
        var bytes = Encoding.Unicode.GetBytes(password);
        if (bytes.Length == 0 || bytes.Length > 2560) return false;
        var blob = Marshal.AllocHGlobal(bytes.Length);
        try
        {
            Marshal.Copy(bytes, 0, blob, bytes.Length);
            var credential = new Credential { Type = 1, TargetName = Target(address, name), UserName = name,
                BlobSize = (uint)bytes.Length, Blob = blob, Persist = 2 };
            return Write(ref credential, 0);
        }
        finally
        {
            Array.Clear(bytes); Marshal.Copy(bytes, 0, blob, bytes.Length); Marshal.FreeHGlobal(blob);
        }
    }
    internal static string? Load(string address, string name)
    {
        if (!Supported || !Read(Target(address, name), 1, 0, out var pointer)) return null;
        try
        {
            var credential = Marshal.PtrToStructure<Credential>(pointer);
            if (credential.BlobSize is 0 or > 2560 || credential.BlobSize % 2 != 0) return null;
            return Marshal.PtrToStringUni(credential.Blob, (int)credential.BlobSize / 2);
        }
        finally { CredFree(pointer); }
    }
    internal static bool Forget(string address, string name)
    {
        if (!Supported) return true; // This platform cannot have created a Windows credential.
        if (Delete(Target(address, name), 1, 0)) return true;
        return Marshal.GetLastWin32Error() == 1168; // ERROR_NOT_FOUND: already removed is success.
    }
}
