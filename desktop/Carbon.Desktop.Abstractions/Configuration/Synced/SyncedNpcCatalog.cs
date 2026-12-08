// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Configuration.Catalog;
using Carbon.Items.Catalog.Actors;

namespace Carbon.Desktop.Abstractions.Configuration.Synced;

/// <summary>
/// Parses <c>npcs.json</c> from the server-synced config catalog (ADR-014, ADR-069)
/// and holds one session's active NPC catalog so modded friendly NPCs resolve seamlessly on clients.
/// </summary>
public sealed class SyncedNpcCatalog
{
    private readonly SyncedConfigDocument<NpcCatalog> _document = new(
        NpcCatalog.DocumentName,
        NpcCatalog.Embedded,
        NpcCatalog.LoadFromJson);

    /// <summary>Gets the currently active NPC catalog (embedded default until server sync completes).</summary>
    public NpcCatalog Current => _document.Current;

    /// <summary>Applies <c>npcs.json</c> from <paramref name="config"/> when present and valid.</summary>
    public bool Apply(ConfigCatalog config) => _document.Apply(config);
}
