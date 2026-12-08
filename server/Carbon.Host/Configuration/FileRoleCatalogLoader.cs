// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.IO;
using Carbon.Application.Permissions;

namespace Carbon.Host.Configuration;

/// <summary>
/// Loads and compiles <c>resources/config/roles.json</c> from the file system (ADR-065).
/// </summary>
public static class FileRoleCatalogLoader
{
    /// <summary>Loads <c>roles.json</c> from <paramref name="path"/> if present, otherwise returns <see cref="RoleCatalog.CreateDefault"/>.</summary>
    public static RoleCatalog LoadFromFileOrDefault(string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            return RoleCatalog.CreateDefault();
        }

        return RoleCatalogCompiler.CompileFromJson(File.ReadAllText(path));
    }
}
