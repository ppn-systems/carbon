// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Entities.Presence;
using Carbon.Desktop.Abstractions.World.Economy.Trading;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Progression.Actors;

namespace Carbon.Desktop.Gameplay.Trade;

/// <summary>Finds the village traders (ADR-025) a click or a screenshot means; the server validates every request.</summary>
/// <param name="terrain">Who stands near.</param>
/// <param name="npcs">What an NPC does.</param>
/// <param name="trading">The trader session.</param>
internal sealed class TraderSearch(IWorldTerrainView terrain, INpcCapabilityLookup npcs, ITraderSession trading)
{
    /// <summary>UI: a click on an NPC within this many world pixels of it talks to it.</summary>
    private const float ClickRadius = 24f;

    /// <summary>Opens the trader under the cursor.</summary>
    public bool TryClick(Vector2 aimWorld) => this.TryFindClicked(aimWorld, out ulong trader) && trading.TryOpen(trader);

    /// <summary>Finds the trader a click at <paramref name="aimWorld"/> is on.</summary>
    public bool TryFindClicked(Vector2 aimWorld, out ulong networkId) => this.TryFindNearest(aimWorld, ClickRadius, out networkId);

    /// <summary>Finds the trader nearest to <paramref name="position"/> within <paramref name="reach"/> world pixels.</summary>
    public bool TryFindNearest(Vector2 position, float reach, out ulong networkId)
    {
        networkId = 0UL;
        float best = reach * reach;
        IReadOnlyList<RemoteEntityView> remotes = terrain.RemoteEntities;
        for (int i = 0; i < remotes.Count; i++)
        {
            RemoteEntityView entity = remotes[i];
            float d = Vector2.DistanceSquared(position, entity.Position);
            if (d <= best && entity.Kind == EntityKind.Npc && (npcs.GetNpcCapabilities(entity.ArchetypeId) & NpcCapabilities.Trader) != 0)
            {
                best = d;
                networkId = entity.NetworkId;
            }
        }

        return networkId != 0UL;
    }
}
