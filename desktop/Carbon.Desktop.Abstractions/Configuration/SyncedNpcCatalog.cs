// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Text;
using Carbon.Configuration.Catalog;
using Carbon.Items.Catalog;

namespace Carbon.Desktop.Abstractions.Configuration;

/// <summary>
/// The client's view of the server's <c>npcs.json</c> (ADR-014). Falls back to the shipped defaults embedded
/// in <c>Carbon.Items</c> until the first verified sync completes; replaced atomically on sync.
/// </summary>
public sealed class SyncedNpcCatalog
{
    private volatile NpcRules _current = NpcRules.LoadShippedDefaults();

    /// <summary>Gets the active town NPC rules.</summary>
    public NpcRules Current => _current;

    /// <summary>Rebuilds the NPC rules from a verified config sync.</summary>
    /// <param name="config">Verified server config.</param>
    /// <returns><see langword="true"/> when <c>npcs.json</c> was present and valid.</returns>
    public bool Apply(ConfigCatalog config)
    {
        ArgumentNullException.ThrowIfNull(config);
        if (!config.TryGet(NpcRules.DocumentName, out ConfigCatalogEntry? entry))
        {
            return false;
        }

        try
        {
            _current = NpcRules.LoadFromJson(Encoding.UTF8.GetString(entry.Utf8.Span));
            return true;
        }
        catch (InvalidDataException)
        {
            return false;
        }
    }
}
