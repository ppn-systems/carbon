// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.ComponentModel.DataAnnotations;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using Carbon.Abstractions.Permissions;
using Carbon.Configuration;
using Carbon.Configuration.Catalog;
using Nalix.Rbac.Roles;

namespace Carbon.Runtime.Configuration;

/// <summary>
/// Builds the role catalog from the <c>roles</c> document of the config snapshot, at start and at every reload that
/// changes it (ADR-065, ADR-219). The document is the operator's own: no mod overlays it.
/// </summary>
public static class RoleCatalogLoader
{
    private const string DocumentName = "roles";
    private const string FileName = DocumentName + ".json";

    /// <summary>Compiles the roles of <paramref name="catalog"/>, or the built-in ones when there is no <c>roles.json</c>.</summary>
    /// <exception cref="InvalidDataException">Thrown when <c>roles.json</c> does not compile.</exception>
    public static RbacCatalog Load(ConfigCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        if (!catalog.TryGet(DocumentName, out ConfigCatalogEntry? entry))
        {
            return CarbonRoles.CreateDefault();
        }

        try
        {
            RbacCatalog compiled = RbacCatalog.CompileFromJson(Encoding.UTF8.GetString(entry.Utf8.Span));
            if (compiled.Roles.Count == 0 || !compiled.TryGetRole(compiled.DefaultRoleSlug(), out _))
            {
                throw new InvalidDataException($"defaultRole '{compiled.DefaultRoleSlug()}' does not exist in {FileName}.");
            }

            return compiled;
        }
        catch (Exception ex) when (ex is InvalidDataException or JsonException or ArgumentException or InvalidOperationException or FormatException or ValidationException)
        {
            throw RefusedConfigFile.Because(FileName, $"{FileName} is invalid: {ex.Message}", ex);
        }
    }

    /// <summary>Registers the reload step that swaps the roles and applies them to everyone signed in.</summary>
    internal static void BindHotReload(GameConfigStore config, IConnectionRoleTracker tracker)
    {
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(tracker);
        config.AddReloadStep((result, next) =>
        {
            if (!result.Changed.Concat(result.Removed).Contains(DocumentName, StringComparer.Ordinal))
            {
                return static () => { };
            }

            RbacCatalog roles = Load(next);
            return () => tracker.UpdateCatalog(roles);
        });
    }
}
