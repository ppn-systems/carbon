// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Outposts;
using Carbon.Contracts.Common.Worlds;

namespace Carbon.Application.World.Hosting.Composition;

/// <summary>Makes the outposts of one world (ADR-205); only the open land has them.</summary>
internal sealed class OutpostParts
{
    public OutpostParts(WorldBlueprint built)
    {
        if (built.Dependencies.WorldKind != WorldKind.Overworld || built.Dependencies.Outposts is not { } settings)
        {
            return;
        }

        float tileSize = built.Dependencies.TileSize;
        OutpostRaising raising = new(
            built.Ground.Simulation, built.Creature.Creatures, built.Creature.CreatureCatalog, built.Ground.Entropy,
            built.Ground.ActorsByNetworkId, settings, tileSize);
        this.Places = new OutpostPlaces(
            built.Ground.ChunkWorld, built.Ground.Players, built.Ground.Simulation, raising, settings, built.Ground.Ticks, tileSize);
        OutpostCrowd crowd = new(built.Ground.Players, built.Ground.Simulation, tileSize);
        this.Garrisons = new OutpostGarrisons(built.Ground.Simulation, this.Places, crowd, raising, settings, built.Ground.Ticks);
        this.Spoils = new OutpostSpoils(
            new OutpostChestRoll(built.Ground.Entropy, built.Ground.Clock, built.Ground.Tables, built.Creature.Creatures),
            new OutpostGoldShare(built.Character.Throws, built.Ground.Players), built.Ground.ChunkWorld, built.Station.ChestContents,
            built.Ground.Time, tileSize);
        OutpostFreedNews news = new(
            built.Ground.Players, built.Ground.Simulation, built.Character.PlayerDeeds, built.Character.Chat, settings, tileSize);
        OutpostFall fall = new(this.Garrisons, crowd, this.Spoils, built.Ground.ChunkWorld, built.Ground.DirtyChunks, news);
        this.Banners = new OutpostBanners(
            this.Places, fall, built.Ground.ChunkWorld, built.Character.Chat, built.Ground.Ticks);
    }

    internal OutpostBanners? Banners { get; }

    internal OutpostGarrisons? Garrisons { get; }

    internal OutpostPlaces? Places { get; }

    internal OutpostSpoils? Spoils { get; }
}
