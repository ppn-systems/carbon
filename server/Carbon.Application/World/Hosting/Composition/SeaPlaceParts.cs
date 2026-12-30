// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.SeaPlaces;
using Carbon.Contracts.Common.Worlds;

namespace Carbon.Application.World.Hosting.Composition;

/// <summary>Makes the guards and chests of the sea of one world (ADR-211); only the open land has a sea with places.</summary>
internal sealed class SeaPlaceParts
{
    public SeaPlaceParts(WorldBlueprint built)
    {
        if (built.Dependencies.WorldKind != WorldKind.Overworld)
        {
            return;
        }

        float tileSize = built.Dependencies.TileSize;
        SeaGuardRaising raising = new(
            built.Ground.Simulation, built.Creature.Creatures, built.Creature.CreatureCatalog, built.Ground.Entropy,
            built.Ground.Clock, tileSize);
        SeaChestFill fill = new(
            new SeaChestRoll(built.Ground.Entropy, built.Ground.Tables, built.Creature.Creatures),
            new SeaGoldBurst(built.Character.Throws, built.Ground.Players, built.Ground.Simulation, tileSize),
            built.Station.ChestContents, built.Ground.DirtyChunks, built.Ground.Clock, built.Ground.Time, tileSize);
        SeaKnownPlaces known = new(
            built.Ground.ChunkWorld, built.Ground.Players, built.Ground.Simulation, built.Station.SeaLock, tileSize);
        this.Watches = new SeaWatches(
            known, built.Ground.Simulation, built.Ground.Tables, raising, fill, built.Ground.Clock, built.Dependencies.TickRate);
    }

    internal SeaWatches? Watches { get; }
}
