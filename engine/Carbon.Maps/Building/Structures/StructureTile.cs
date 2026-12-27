// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Runtime.InteropServices;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Props;

namespace Carbon.Maps.Building.Structures;

/// <summary>
/// Unmanaged value object representing a constructed building unit positioned on a world tile.
/// Integrates destructibility, autotiling connectivity, collision, and 3-layer architecture.
/// Zero heap allocations.
/// </summary>
[StructLayout(LayoutKind.Auto)]
public readonly record struct StructureTile(
    StructureKind Type,
    StructureMaterial Material,
    StructureCategory Category,
    PropDestructibility Destructibility,
    DoorState DoorState,
    WallConnectivityMask Connectivity,
    bool HasRoof,
    float MoveSpeedMultiplier,
    StructurePassability Passability = StructurePassability.Impassable)
{
    /// <summary>
    /// Gets an empty structure tile.
    /// </summary>
    public static StructureTile Empty => default;

    /// <summary>
    /// Gets a value indicating whether this tile currently contains an active constructed structure.
    /// </summary>
    public bool IsOccupied => this.Type != StructureKind.None;

    /// <summary>
    /// Gets a value indicating whether this structure acts as an impassable physical collision obstacle on Layer 2.
    /// </summary>
    public bool IsSolid =>
        this.Passability == StructurePassability.Impassable &&
        this.Category switch
        {
            StructureCategory.Wall => !this.Destructibility.IsDestroyed,
            StructureCategory.Door => this.DoorState is DoorState.Closed && !this.Destructibility.IsDestroyed,
            StructureCategory.Pillar => !this.Destructibility.IsDestroyed,
            StructureCategory.Station => !this.Destructibility.IsDestroyed,
            StructureCategory.Furniture => !this.Destructibility.IsDestroyed,
            StructureCategory.Floor => false,
            StructureCategory.None => false,
            _ => false
        };

    /// <summary>
    /// Gets a value indicating whether this structure can support overhead roof tiles within its support span.
    /// </summary>
    public bool SupportsRoof => (this.Category is StructureCategory.Wall or StructureCategory.Pillar) && !this.Destructibility.IsDestroyed;

    /// <summary>Gets whether this structure closes a room: a wall or a door that still stands.</summary>
    public bool ClosesRoom() => (this.Category is StructureCategory.Wall or StructureCategory.Door) && !this.Destructibility.IsDestroyed;

    /// <summary>
    /// Gets a value indicating whether this structure has been reduced to rubble or destroyed.
    /// </summary>
    public bool IsDestroyed => this.Destructibility.IsDestroyed;

    /// <summary>
    /// Gets the current durability health points remaining.
    /// </summary>
    public float CurrentDurability => this.Destructibility.CurrentDurability;

    /// <summary>
    /// Gets the maximum durability health points of this structure.
    /// </summary>
    public float MaxDurability => this.Destructibility.MaxDurability;

    /// <summary>
    /// Inflicts durability damage upon this structure, potentially destroying it into rubble.
    /// </summary>
    /// <param name="damage">Damage amount inflicted.</param>
    /// <returns>A new <see cref="StructureTile"/> instance with updated health.</returns>
    public StructureTile ApplyDamage(float damage) =>
        new(this.Type, this.Material, this.Category, this.Destructibility.ApplyDamage(damage), this.DoorState, this.Connectivity, this.HasRoof, this.MoveSpeedMultiplier, this.Passability);

    /// <summary>Restores durability on a piece that stands and lacks some.</summary>
    /// <param name="amount">The durability to restore.</param>
    /// <param name="repaired">The piece after the repair; the piece as it is when there is nothing to repair.</param>
    /// <returns><see langword="false"/> when it is destroyed or whole.</returns>
    public bool TryRepair(float amount, out StructureTile repaired)
    {
        if (this.IsDestroyed || this.CurrentDurability >= this.MaxDurability)
        {
            repaired = this;
            return false;
        }

        float restored = MathF.Min(this.MaxDurability, this.CurrentDurability + amount);
        repaired = this with { Destructibility = this.Destructibility with { CurrentDurability = restored } };
        return true;
    }

    /// <summary>Puts a piece that stands into another open or closed state.</summary>
    /// <param name="state">The state asked for.</param>
    /// <param name="swung">The piece in that state; the piece as it is when nothing changes.</param>
    /// <returns><see langword="false"/> when it is destroyed or already in that state.</returns>
    public bool TrySwing(DoorState state, out StructureTile swung)
    {
        if (this.IsDestroyed || this.DoorState == state)
        {
            swung = this;
            return false;
        }

        swung = this.WithDoorState(state);
        return true;
    }

    /// <summary>
    /// Produces a copy with updated cardinal connectivity flags.
    /// </summary>
    public StructureTile WithConnectivity(WallConnectivityMask connectivity) =>
        new(this.Type, this.Material, this.Category, this.Destructibility, this.DoorState, connectivity, this.HasRoof, this.MoveSpeedMultiplier, this.Passability);

    /// <summary>
    /// Produces a copy with toggled door operational state (Open/Closed).
    /// </summary>
    public StructureTile WithDoorState(DoorState state) =>
        new(this.Type, this.Material, this.Category, this.Destructibility, state, this.Connectivity, this.HasRoof, this.MoveSpeedMultiplier, this.Passability);

    /// <summary>
    /// Creates a constructible wall blueprint instance.
    /// </summary>
    public static StructureTile CreateWall(StructureKind type, StructureMaterial material, float durability = 150f, byte harvestTier = 1) =>
        new(type, material, StructureCategory.Wall, PropDestructibility.Create(durability, harvestTier), DoorState.Closed, WallConnectivityMask.None, false, 0f);

    /// <summary>
    /// Creates a constructible door passage blueprint instance.
    /// </summary>
    public static StructureTile CreateDoor(StructureKind type, StructureMaterial material, float durability = 100f, byte harvestTier = 1) =>
        new(type, material, StructureCategory.Door, PropDestructibility.Create(durability, harvestTier), DoorState.Closed, WallConnectivityMask.None, false, 0.9f);

    /// <summary>
    /// Creates a constructible floor planking / tiling instance.
    /// </summary>
    public static StructureTile CreateFloor(StructureKind type, StructureMaterial material, float moveSpeedMultiplier = 1.15f, StructurePassability passability = StructurePassability.Impassable) =>
        new(type, material, StructureCategory.Floor, PropDestructibility.Create(50f, 0), DoorState.Closed, WallConnectivityMask.None, false, moveSpeedMultiplier, passability);

    /// <summary>
    /// Creates a constructible roof pillar support column instance.
    /// </summary>
    public static StructureTile CreatePillar(StructureMaterial material, float durability = 300f) =>
        new(StructureKind.RoofPillar, material, StructureCategory.Pillar, PropDestructibility.Create(durability, 1), DoorState.Closed, WallConnectivityMask.None, true, 0f);

    /// <summary>
    /// Creates an interactive workstation tile instance (e.g. blacksmith forge anvil).
    /// </summary>
    public static StructureTile CreateStation(StructureKind type, StructureMaterial material, float durability = 350f, byte harvestTier = 2) =>
        new(type, material, StructureCategory.Station, PropDestructibility.Create(durability, harvestTier), DoorState.Closed, WallConnectivityMask.None, false, 0f);

    /// <summary>
    /// Creates a furniture or defense tile instance (e.g. chest, bed, barricade, spike trap).
    /// </summary>
    public static StructureTile CreateFurniture(StructureKind type, StructureMaterial material, float durability = 80f, byte harvestTier = 1, float moveSpeedMultiplier = 0f, StructurePassability passability = StructurePassability.Impassable) =>
        new(type, material, StructureCategory.Furniture, PropDestructibility.Create(durability, harvestTier), DoorState.Closed, WallConnectivityMask.None, false, moveSpeedMultiplier, passability);
}
