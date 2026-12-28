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
        this.Garrisons = new OutpostGarrisons(
            built.Ground.Simulation, built.Ground.ChunkWorld, built.Ground.Players, raising, settings, built.Ground.Clock,
            built.Dependencies.TickRate, tileSize);
        this.Spoils = new OutpostSpoils(
            built.Ground.Entropy, built.Ground.Clock, built.Ground.Time, built.Ground.Tables, built.Character.Throws, built.Creature.Creatures,
            built.Ground.ChunkWorld, built.Station.ChestContents, built.Ground.Players, tileSize);
        OutpostFall fall = new(
            this.Garrisons, raising, this.Spoils, settings, built.Ground.ChunkWorld, built.Ground.Flusher, built.Ground.Simulation,
            built.Ground.Players, built.Character.Chat, built.Character.PlayerDeeds, built.Ground.Clock, built.Dependencies.TickRate,
            tileSize);
        this.Banners = new OutpostBanners(
            this.Garrisons, fall, built.Ground.ChunkWorld, built.Character.Chat, built.Ground.Clock, built.Dependencies.TickRate);
    }

    internal OutpostBanners? Banners { get; }

    internal OutpostGarrisons? Garrisons { get; }

    internal OutpostSpoils? Spoils { get; }
}
