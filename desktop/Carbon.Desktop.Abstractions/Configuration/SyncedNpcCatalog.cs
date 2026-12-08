// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Threading;
using Carbon.Configuration.Catalog;
using Carbon.Items.Catalog;

namespace Carbon.Desktop.Abstractions.Configuration;

/// <summary>
/// Parses <c>npcs.json</c> from the server-synced config catalog (ADR-014, ADR-069)
/// and holds one session's active NPC catalog so modded friendly NPCs resolve seamlessly on clients.
/// </summary>
public sealed class SyncedNpcCatalog
{
    private NpcCatalog _current = NpcCatalog.Embedded;

    /// <summary>Gets the currently active NPC catalog (embedded default until server sync completes).</summary>
    public NpcCatalog Current => Volatile.Read(ref _current);

    /// <summary>Applies <c>npcs.json</c> from <paramref name="config"/> when present and valid.</summary>
    public bool Apply(ConfigCatalog config)
    {
        ArgumentNullException.ThrowIfNull(config);
        if (!config.TryGet(NpcCatalog.DocumentName, out ConfigCatalogEntry? entry))
        {
            return false;
        }

        try
        {
            Volatile.Write(ref _current, NpcCatalog.LoadFromJson(Encoding.UTF8.GetString(entry.Utf8.Span)));
            return true;
        }
        catch (Exception ex) when (ex is InvalidDataException or JsonException)
        {
            return false;
        }
    }

    /// <summary>Restores the embedded <c>npcs.json</c> default.</summary>
    public void ResetToEmbedded() => Volatile.Write(ref _current, NpcCatalog.Embedded);
}
