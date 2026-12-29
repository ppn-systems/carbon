// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading;

namespace Carbon.Application.World.Hosting.Composition;

/// <summary>
/// Builds one world, area by area, in the order its parts need each other (ADR-111). A new feature is one class in its
/// folder, one line that builds it and one property in an area here, one property in <see cref="WorldFeatures"/> and one
/// line in <see cref="WorldFeaturesAssembly"/>.
/// </summary>
internal static class WorldComposition
{
    /// <summary>Makes the parts of a world.</summary>
    /// <param name="dependencies">Configuration, persistence stores and collaborators of the world.</param>
    /// <param name="gate">The lock of the world.</param>
    public static WorldFeatures Compose(AuthoritativeWorldDependencies dependencies, Lock gate)
    {
        WorldBlueprint built = new() { Dependencies = dependencies, Gate = gate };
        built.Ground = new GroundParts(built);
        built.Creature = new CreatureParts(built);
        built.Character = new CharacterParts(built);
        built.Hand = new HandParts(built);
        built.Station = new StationParts(built);
        built.Treasure = new TreasureParts(built);
        built.Settlement = new SettlementParts(built);
        built.Environment = new EnvironmentParts(built);
        built.Field = new FieldParts(built);
        built.Outpost = new OutpostParts(built);
        built.Sea = new SeaPlaceParts(built);
        built.Building = new BuildingParts(built);
        built.Defence = new DefenceParts(built);
        built.Arena = new ArenaParts(built);
        built.Pet = new PetParts(built);
        built.Conflict = new ConflictParts(built);
        built.Command = new CommandParts(built);
        built.Action = new ActionParts(built);
        built.Lifecycle = new LifecycleParts(built);
        built.Entry = new EntryParts(built);
        built.Tick = new TickParts(built);
        built.Sleep = new SleepParts(built);
        built.Request = new RequestParts(built);
        return WorldFeaturesAssembly.From(built);
    }
}
