// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using Carbon.Abstractions.Permissions;
using Carbon.Application.Permissions;
using Carbon.Configuration;
using Carbon.Configuration.Catalog;
using Carbon.Infrastructure.Config;

namespace Carbon.Host.Configuration;

/// <summary>
/// Builds the role catalog from the <c>roles</c> document of the config snapshot, at start and at every reload that
/// changes it (ADR-065). The document is the operator's own: no mod overlays it.
/// </summary>
public static class RoleCatalogLoader
{
    private const string DocumentName = "roles";
    private const string FileName = DocumentName + ".json";

    /// <summary>Compiles the roles of <paramref name="catalog"/>, or the built-in ones when there is no <c>roles.json</c>.</summary>
    /// <exception cref="InvalidDataException">Thrown when <c>roles.json</c> does not compile.</exception>
    public static RoleCatalog Load(ConfigCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        if (!catalog.TryGet(DocumentName, out ConfigCatalogEntry? entry))
        {
            return RoleCatalog.CreateDefault();
        }

        try
        {
            return RoleCatalogCompiler.CompileFromJson(Encoding.UTF8.GetString(entry.Utf8.Span));
        }
        catch (Exception ex) when (ex is InvalidDataException or JsonException or ArgumentException or InvalidOperationException)
        {
            throw RefusedConfigFile.Because(FileName, $"{FileName} is invalid: {ex.Message}", ex);
        }
    }

    /// <summary>Registers the reload step that swaps the roles and applies them to everyone signed in.</summary>
    internal static void BindHotReload(GameConfigStore config, RoleCommandAuthorization authorization, IConnectionRoleTracker tracker)
    {
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(authorization);
        ArgumentNullException.ThrowIfNull(tracker);
        config.AddReloadStep((result, next) =>
        {
            if (!result.Changed.Concat(result.Removed).Contains(DocumentName, StringComparer.Ordinal))
            {
                return static () => { };
            }

            RoleCatalog roles = Load(next);
            return () =>
            {
                authorization.UpdateCatalog(roles);
                tracker.RefreshAllConnectionLevels();
            };
        });
    }
}
