// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Codex;
using Carbon.Application.World.Core;
using Carbon.Creatures.Definitions;
using Carbon.Maps.Streaming;

namespace Carbon.Application.World.Hosting;

/// <summary>The part of a reload that changes the land and what the codex says of it. Call under the world lock.</summary>
internal sealed class LandReload(ChunkWorld2D chunkWorld, WorldTables tables, CodexCatalogMetadata codex, MonsterCatalog monsters)
{
    public void ApplyLocked(WorldCatalogSnapshot snapshot)
    {
        if (snapshot.Water is not null)
        {
            chunkWorld.Water.Rules = snapshot.Water;
        }

        if (snapshot.PropRegrowth is not null)
        {
            tables.SwapPropRegrowth(snapshot.PropRegrowth);
        }

        if (snapshot.PropHarvest is not null)
        {
            tables.SwapPropHarvest(snapshot.PropHarvest);
        }

        codex.Rebuild(monsters, tables.Loot, tables.Items);
    }
}
