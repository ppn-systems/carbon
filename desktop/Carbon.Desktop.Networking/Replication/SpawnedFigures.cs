// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Entities.Presence.S2C;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Networking.Core.Entities;

namespace Carbon.Desktop.Networking.Replication;

/// <summary>Makes the figure of a spawn, with the key its name is looked up by in the player's language.</summary>
internal sealed class SpawnedFigures
{
    private readonly EntityNameKeys _names;
    private readonly SyncedNpcCatalog _npcs;

    /// <summary>Initializes a maker of figures.</summary>
    /// <param name="names">The keys of the names by kind.</param>
    /// <param name="npcs">The synced NPCs, whose names have keys of their own.</param>
    public SpawnedFigures(EntityNameKeys names, SyncedNpcCatalog npcs)
    {
        _names = names ?? throw new ArgumentNullException(nameof(names));
        _npcs = npcs ?? throw new ArgumentNullException(nameof(npcs));
    }

    /// <summary>Gets the figure of one spawn.</summary>
    public RemoteEntityState From(EntityEnteredViewEvent pkt)
    {
        string? npcName = pkt.Kind == EntityKind.Npc ? _npcs.Current.GetSpec(pkt.ArchetypeId).Name : null;
        // ADR-205: a leader of an outpost has a name of its own, sent as its key.
        string? nameKey = pkt.Kind == EntityKind.Monster && pkt.Name.StartsWith("outpost.", StringComparison.Ordinal)
            ? pkt.Name
            : _names.Resolve(pkt.Kind, pkt.ArchetypeId, pkt.LootCurrency, npcName);
        return RemoteEntityState.FromSpawn(pkt, nameKey);
    }
}
