// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading;

namespace Carbon.Application.World.Hosting.Composition;

/// <summary>
/// What a world is made from, and the areas already made. An area reads an earlier one while it is built; a later one only
/// inside what runs after the world is built. Nobody outside the composition sees this.
/// </summary>
internal sealed class WorldBlueprint
{
    public required AuthoritativeWorldDependencies Dependencies { get; init; }

    public required Lock Gate { get; init; }

    public GroundParts Ground { get; set; } = null!;

    public CreatureParts Creature { get; set; } = null!;

    public CharacterParts Character { get; set; } = null!;

    public HandParts Hand { get; set; } = null!;

    public StationParts Station { get; set; } = null!;

    public TreasureParts Treasure { get; set; } = null!;

    public SettlementParts Settlement { get; set; } = null!;

    public EnvironmentParts Environment { get; set; } = null!;

    public FieldParts Field { get; set; } = null!;

    public OutpostParts Outpost { get; set; } = null!;

    public SeaPlaceParts Sea { get; set; } = null!;

    /// <summary>Gets what is built and who builds it.</summary>
    public BuildingParts Building { get; set; } = null!;

    public DefenceParts Defence { get; set; } = null!;

    public ArenaParts Arena { get; set; } = null!;

    public PetParts Pet { get; set; } = null!;

    public ConflictParts Conflict { get; set; } = null!;

    /// <summary>Gets what runs the commands of the players.</summary>
    public CommandParts Command { get; set; } = null!;

    public ActionParts Action { get; set; } = null!;

    public LifecycleParts Lifecycle { get; set; } = null!;

    public EntryParts Entry { get; set; } = null!;

    public TickParts Tick { get; set; } = null!;

    public SleepParts Sleep { get; set; } = null!;

    public RequestParts Request { get; set; } = null!;
}
