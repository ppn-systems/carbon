// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Text;
using Carbon.Configuration.Catalog;
using Carbon.Creatures.Definitions;

namespace Carbon.Desktop.Abstractions.Configuration.Synced;

/// <summary>
/// Parses monster definitions (<c>monsters.json</c>) from the server-synced config catalog (ADR-014, ADR-079).
/// </summary>
public sealed class SyncedMonsterCatalog
{
    private volatile MonsterCatalog _current = MonsterCatalog.Empty;

    /// <summary>Gets the active server-synced monster catalog.</summary>
    public MonsterCatalog Current => _current;

    /// <summary>Applies <paramref name="config"/> if it contains a valid <c>monsters</c> document.</summary>
    public bool Apply(ConfigCatalog config)
    {
        ArgumentNullException.ThrowIfNull(config);
        if (!config.TryGet("monsters", out ConfigCatalogEntry? entry))
        {
            return false;
        }

        try
        {
            _current = MonsterCompiler.LoadFromJson(Encoding.UTF8.GetString(entry.Utf8.Span));
            return true;
        }
        catch (InvalidDataException)
        {
            return false;
        }
    }
}
