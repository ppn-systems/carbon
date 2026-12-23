// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Text;
using Carbon.Configuration.Catalog;
using Carbon.Maps.Farming;

namespace Carbon.Desktop.Abstractions.Configuration.Synced;

/// <summary>The server's crop rules (<c>farming.json</c>, ADR-103), read from the synced config (ADR-014).</summary>
public sealed class SyncedFarmingRules
{
    private volatile FarmingRules? _current;

    /// <summary>Gets the rules from the last synced document, or <see langword="null"/> before any sync.</summary>
    public FarmingRules? Current => _current;

    /// <summary>Reads <c>farming.json</c> from a verified catalog.</summary>
    /// <returns><c>true</c> when the document was present and valid.</returns>
    public bool Apply(ConfigCatalog config)
    {
        ArgumentNullException.ThrowIfNull(config);
        if (!config.TryGet(FarmingRules.DocumentName, out ConfigCatalogEntry? entry))
        {
            return false;
        }

        try
        {
            _current = FarmingRules.LoadFromJson(Encoding.UTF8.GetString(entry.Utf8.Span));
            return true;
        }
        catch (InvalidDataException)
        {
            return false;
        }
    }
}
