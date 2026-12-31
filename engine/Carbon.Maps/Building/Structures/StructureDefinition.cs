// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.ObjectModel;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Data;

namespace Carbon.Maps.Building.Structures;

/// <summary>
/// Data-driven definition of a constructible structure, loaded from <c>resources/config/structures.json</c>.
/// </summary>
public sealed class StructureDefinition
{
    /// <summary>Gets the stable string id (e.g. <c>wood_wall</c>).</summary>
    public required string Id { get; init; }

    /// <summary>Gets the structure type stored on the grid and sent over the wire.</summary>
    public required StructureKind Type { get; init; }

    /// <summary>Gets the physical role (wall, door, floor, station, furniture, pillar).</summary>
    public required StructureCategory Category { get; init; }

    /// <summary>Gets the material composition.</summary>
    public required StructureMaterial Material { get; init; }

    /// <summary>Gets the materials consumed to build the structure.</summary>
    public required ReadOnlyCollection<MaterialCost> Cost { get; init; }

    /// <summary>Gets the construction work points required once all materials are delivered.</summary>
    public required float WorkAmount { get; init; }

    /// <summary>Gets the maximum hit points of the completed structure.</summary>
    public required float HitPoints { get; init; }

    /// <summary>Gets the minimum tool tier a builder must hold to construct it; also its harvest tier when damaged by tools.</summary>
    public required byte ToolTier { get; init; }

    /// <summary>Gets the minimum terrain affordance of every footprint tile.</summary>
    public required TerrainAffordance Affordance { get; init; }

    /// <summary>Gets the unrotated footprint width in tiles.</summary>
    public required int Width { get; init; }

    /// <summary>Gets the unrotated footprint height in tiles.</summary>
    public required int Height { get; init; }

    /// <summary>Gets a value indicating whether the structure may be placed with a non-default rotation.</summary>
    public bool Rotatable { get; init; }

    /// <summary>Gets a value indicating whether every footprint tile must already carry a completed floor.</summary>
    public bool RequiresFloor { get; init; }

    /// <summary>Gets a value indicating whether the structure must sit between two opposite walls (doors).</summary>
    public bool RequiresWallsOnSides { get; init; }

    /// <summary>Gets the movement speed multiplier granted while walking over it (floors only).</summary>
    public float MoveSpeedMultiplier { get; init; }

    /// <summary>Gets a value indicating whether the workstation defines an interaction stand tile relative to its anchor.</summary>
    public bool HasInteractionCell { get; init; }

    /// <summary>Gets the unrotated tile X offset of the interaction cell from the structure anchor.</summary>
    public int InteractionOffsetX { get; init; }

    /// <summary>Gets the unrotated tile Y offset of the interaction cell from the structure anchor.</summary>
    public int InteractionOffsetY { get; init; }

    /// <summary>Gets the optional roof-support preview radius in tiles (e.g. 6 for roof pillars).</summary>
    public int SupportOverlayRadius { get; init; }

    /// <summary>Gets the optional replacement group (e.g. <c>wall</c>, <c>floor</c>, <c>door</c>) permitting replace-in-place upgrades.</summary>
    public string? ReplaceGroup { get; init; }

    /// <summary>Gets a value indicating whether blueprints of this structure may be placed directly over existing walls (doors).</summary>
    public bool CanPlaceOverWall { get; init; }

    /// <summary>Gets a value indicating whether a completed structure can be uninstalled back into its kit item.</summary>
    public bool Minifiable { get; init; }

    /// <summary>Gets the ticks required to swing this door open manually or automatically.</summary>
    public int DoorOpenTicks { get; init; } = 15;

    /// <summary>Gets the traversal passability rule for completed tiles of this structure.</summary>
    public StructurePassability Passability { get; init; } = StructurePassability.Impassable;

    /// <summary>Gets the tactical ranged/combat cover fraction provided by this structure (0..1).</summary>
    public float CoverFraction { get; init; }

    /// <summary>Gets the damage dealt when a hostile actor triggers this structure trap (0 when not a trap).</summary>
    public float TrapDamage { get; init; }

    /// <summary>Gets a value indicating whether this structure may be built on shallow water as a bridge.</summary>
    public bool IsBridge { get; init; }

    /// <summary>Gets a value indicating whether players are allowed to place blueprints for this structure.</summary>
    public bool Buildable { get; init; } = true;

    /// <summary>Gets the cosiness points one piece adds to a closed room (ADR-092, 0 = not decoration).</summary>
    public int Cosiness { get; init; }

    /// <summary>
    /// Gets how many tiles the structure's light reaches (0 = no light). Monsters do not appear in it (ADR-118 D4). A
    /// furnace gives it only while it burns.
    /// </summary>
    public int LightRadiusTiles { get; init; }

    /// <summary>Gets a value indicating whether the completed structure blocks movement.</summary>
    public bool IsSolid =>
        this.Passability == StructurePassability.Impassable &&
        this.Category is not StructureCategory.Floor and not StructureCategory.None;

    /// <summary>
    /// Resolves the footprint size after applying <paramref name="rotation"/>.
    /// </summary>
    /// <param name="rotation">The placement rotation.</param>
    /// <returns>The rotated width and height in tiles.</returns>
    public (int Width, int Height) GetFootprint(StructureRotation rotation) =>
        rotation is StructureRotation.East or StructureRotation.West
            ? (this.Height, this.Width)
            : (this.Width, this.Height);

    /// <summary>
    /// Resolves the world tile coordinates of this structure's interaction cell after rotation.
    /// </summary>
    /// <param name="anchorX">Structure anchor world tile X.</param>
    /// <param name="anchorY">Structure anchor world tile Y.</param>
    /// <param name="rotation">Placement rotation.</param>
    /// <returns>World tile coordinate of the interaction spot.</returns>
    public (int TileX, int TileY) GetRotatedInteractionCell(int anchorX, int anchorY, StructureRotation rotation)
    {
        int dx = this.InteractionOffsetX;
        int dy = this.InteractionOffsetY;
        return rotation switch
        {
            StructureRotation.East => (anchorX + this.Height - 1 - dy, anchorY + dx),
            StructureRotation.South => (anchorX + this.Width - 1 - dx, anchorY + this.Height - 1 - dy),
            StructureRotation.West => (anchorX + dy, anchorY + this.Width - 1 - dx),
            StructureRotation.North or _ => (anchorX + dx, anchorY + dy),
        };
    }

    /// <summary>
    /// Creates the grid tile of a freshly completed structure of this definition.
    /// </summary>
    /// <returns>The structure tile at full hit points.</returns>
    public StructureTile CreateTile() => this.Category switch
    {
        StructureCategory.Wall => StructureTile.CreateWall(this.Type, this.Material, this.HitPoints, this.ToolTier) with { Passability = this.Passability },
        StructureCategory.Door => StructureTile.CreateDoor(this.Type, this.Material, this.HitPoints, this.ToolTier) with { Passability = this.Passability },
        StructureCategory.Floor => StructureTile.CreateFloor(this.Type, this.Material, this.MoveSpeedMultiplier, this.Passability) with
        {
            Destructibility = PropDestructibility.Create(this.HitPoints, this.ToolTier)
        },
        StructureCategory.Pillar => StructureTile.CreatePillar(this.Material, this.HitPoints) with { Passability = this.Passability },
        StructureCategory.Station => StructureTile.CreateStation(this.Type, this.Material, this.HitPoints, this.ToolTier) with { Passability = this.Passability },
        StructureCategory.Furniture => StructureTile.CreateFurniture(this.Type, this.Material, this.HitPoints, this.ToolTier, this.MoveSpeedMultiplier, this.Passability),
        StructureCategory.None => StructureTile.Empty,
        _ => throw new InvalidOperationException($"Unsupported structure category {this.Category}.")
    };

    /// <summary>
    /// Rebuilds the tile of a stored or replicated structure: what can change comes from the caller, what the structure
    /// is comes from this definition. Durability above the maximum of this definition is lowered to it.
    /// </summary>
    /// <param name="currentDurability">The hit points left.</param>
    /// <param name="destroyed">Whether it lies in rubble.</param>
    /// <param name="doorState">Its door (or furnace) state.</param>
    /// <param name="connectivity">The walls it joins.</param>
    /// <returns>The structure tile.</returns>
    public StructureTile RestoreTile(float currentDurability, bool destroyed, DoorState doorState, WallConnectivityMask connectivity)
    {
        StructureTile tile = this.CreateTile();
        return tile with
        {
            Destructibility = tile.Destructibility with
            {
                CurrentDurability = destroyed ? 0f : MathF.Min(currentDurability, tile.MaxDurability),
                IsDestroyed = destroyed
            },
            DoorState = doorState,
            Connectivity = connectivity
        };
    }

    /// <summary>Gets whether building it takes the item.</summary>
    public bool Costs(string itemId)
    {
        for (int i = 0; i < this.Cost.Count; i++)
        {
            if (string.Equals(this.Cost[i].ItemId, itemId, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }
}
