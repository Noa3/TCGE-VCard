// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Loader;

namespace TCGEngine.Client.Net;

/// <summary>
/// Godot 4.7 editor hosts do not probe the project's extra shared frameworks (#120843).
/// This scoped resolver only supplies signed ASP.NET framework assemblies from the active .NET installation.
/// Export builds use Godot's normal published dependencies instead.
/// </summary>
public static class AspNetCoreDebugRuntime
{
    public static IDisposable Attach(AssemblyLoadContext context)
    {
        var runtime = Path.GetFullPath(RuntimeEnvironment.GetRuntimeDirectory());
        var shared = Directory.GetParent(runtime.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar))?.Parent;
        var framework = shared is not null ? Path.Combine(shared.FullName, "Microsoft.AspNetCore.App") : null;
        Assembly? Resolve(AssemblyLoadContext _, AssemblyName requested)
        {
            var path = FindAssembly(framework, requested);
            if (path is null) return null;
            // Share the framework in Default rather than creating a second framework in Godot's collectible context.
            var existing = AssemblyLoadContext.Default.Assemblies.FirstOrDefault(assembly =>
            {
                var identity = assembly.GetName();
                return identity.Name == requested.Name && identity.Version >= requested.Version
                    && identity.GetPublicKeyToken() is { } token && token.SequenceEqual(requested.GetPublicKeyToken()!);
            });
            return existing ?? AssemblyLoadContext.Default.LoadFromAssemblyPath(path);
        }
        context.Resolving += Resolve;
        if (context != AssemblyLoadContext.Default) AssemblyLoadContext.Default.Resolving += Resolve;
        return new Registration(context, Resolve);
    }

    public static string? FindAssembly(string? framework, AssemblyName requested)
    {
        var name = requested.Name;
        if (framework is null || !Directory.Exists(framework) || string.IsNullOrWhiteSpace(name)
            || name.IndexOfAny(new[] { '/', '\\', ':' }) >= 0 || requested.Version is null
            || requested.GetPublicKeyToken() is not { Length: > 0 }) return null;
        foreach (var candidate in Directory.EnumerateDirectories(framework)
            .Select(path => (Path: path, Version: Version.TryParse(Path.GetFileName(path), out var version) ? version : null))
            // The framework the server was built for, else the oldest newer one: an SDK folder holds only the runtime it
            // ships with, and a .NET 8 server runs on the ASP.NET Core of the .NET 10 runtime Godot started.
            .Where(item => item.Version is not null && item.Version.Major >= requested.Version.Major)
            .OrderBy(item => item.Version!.Major).ThenByDescending(item => item.Version))
        {
            var path = Path.Combine(candidate.Path, name + ".dll");
            if (!File.Exists(path)) continue;
            var identity = AssemblyName.GetAssemblyName(path);
            if (identity.Name == name && identity.Version is not null && identity.Version >= requested.Version
                && identity.GetPublicKeyToken() is { } token && token.SequenceEqual(requested.GetPublicKeyToken()!)) return path;
        }
        return null;
    }

    private sealed class Registration(AssemblyLoadContext context, Func<AssemblyLoadContext, AssemblyName, Assembly?> handler) : IDisposable
    {
        private bool _disposed;
        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            context.Resolving -= handler;
            if (context != AssemblyLoadContext.Default) AssemblyLoadContext.Default.Resolving -= handler;
        }
    }
}
