// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Configuration.Catalog;
using Carbon.Maps.Worlds;

namespace Carbon.Hosting.Configuration;

/// <summary>Reads the world templates from the <c>worlds</c> document of the config snapshot, mod overlays included.</summary>
public static class WorldTemplateCatalogLoader
{
    private const string DocumentName = "worlds";

    /// <summary>Parses the worlds of <paramref name="catalog"/>, or the built-in ones when there is no <c>worlds.json</c>.</summary>
    public static WorldTemplateCatalog Load(ConfigCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        return catalog.TryGet(DocumentName, out ConfigCatalogEntry? entry)
            ? ConfigDocuments.Read(DocumentName + ".json", () => WorldTemplateCatalog.LoadFromJson(entry.Utf8.Span))
            : WorldTemplateCatalog.LoadEmbedded();
    }
}
