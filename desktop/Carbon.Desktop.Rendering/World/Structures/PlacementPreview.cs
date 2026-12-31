// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Items.Inventory;
using Carbon.Desktop.Abstractions.World.Construction;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Maps.Props;

namespace Carbon.Desktop.Rendering.World.Structures;

/// <summary>
/// The tile the player aims at for building or tool use, when it is within reach: with a build tool active the reach
/// is <c>BuildReachTiles</c> (from the synced <c>structures.json</c>); otherwise a held placeable uses the same reach
/// and a held tool uses <see cref="ToolReach.Px"/>. Anything else aims at no tile. The renderer only draws it.
/// </summary>
/// <param name="HasTile">Whether a tile within reach is aimed at.</param>
/// <param name="TileX">The aimed tile column (<see cref="int.MinValue"/> when nothing is aimed at).</param>
/// <param name="TileY">The aimed tile row (<see cref="int.MinValue"/> when nothing is aimed at).</param>
public readonly record struct PlacementPreview(bool HasTile, int TileX, int TileY)
{
    /// <summary>Gets the preview with no aimed tile.</summary>
    public static PlacementPreview None => new(false, int.MinValue, int.MinValue);

    /// <summary>Resolves the aimed tile for this frame.</summary>
    /// <param name="inventory">The selected slot and the item rules.</param>
    /// <param name="construction">The build reach.</param>
    /// <param name="aimedWorldPosition">The cursor's world position, if any.</param>
    /// <param name="buildPalette">The build palette, if any.</param>
    /// <param name="playerPos">The local player's position.</param>
    /// <param name="tileSize">World units per tile.</param>
    /// <returns>The preview.</returns>
    public static PlacementPreview Resolve(
        IWorldInventoryView inventory,
        IWorldConstructionView construction,
        Vector2? aimedWorldPosition,
        BuildPaletteState? buildPalette,
        Vector2 playerPos,
        float tileSize)
    {
        ArgumentNullException.ThrowIfNull(inventory);
        ArgumentNullException.ThrowIfNull(construction);
        if (!aimedWorldPosition.HasValue)
        {
            return None;
        }

        float reachPx;
        if (buildPalette is { HasActiveTool: true })
        {
            reachPx = construction.BuildReachTiles * tileSize;
        }
        else
        {
            ItemSlot held = inventory.SelectedHotbarSlot < PlayerInventoryLayout.HotbarCount
                ? inventory.GetInventorySlot(inventory.SelectedHotbarSlot)
                : ItemSlot.Empty;
            if (held.IsEmpty || !inventory.Items.Rules.Items.TryGet(held.ItemId, out ItemArchetype? heldArchetype) ||
                heldArchetype.Category is not (ItemCategory.Placeable or ItemCategory.Tool))
            {
                return None;
            }

            reachPx = heldArchetype.Category == ItemCategory.Placeable ? construction.BuildReachTiles * tileSize : ToolReach.Px;
        }

        int tileX = (int)MathF.Floor(aimedWorldPosition.Value.X / tileSize);
        int tileY = (int)MathF.Floor(aimedWorldPosition.Value.Y / tileSize);
        Vector2 aimCenter = new((tileX + 0.5f) * tileSize, (tileY + 0.5f) * tileSize);
        return new PlacementPreview(Vector2.DistanceSquared(playerPos, aimCenter) <= (reachPx * reachPx), tileX, tileY);
    }
}
