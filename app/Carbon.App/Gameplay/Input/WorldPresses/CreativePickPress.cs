// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Hud.Composition;
using Carbon.Contracts.Items.Inventory;
using Carbon.Contracts.Maps.Building;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Maps.Caverns.Hidden;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;

namespace Carbon.App.Gameplay.Input.WorldPresses;

/// <summary>
/// A middle click in Creative Mode takes what stands under the cursor into the selected slot (ADR-078); on the HUD it
/// picks nothing.
/// </summary>
internal sealed class CreativePickPress(
    IBagRequests bag,
    IWorldTerrainView terrain,
    IWorldCombatView combat,
    IWorldInventoryView inventory,
    HudOverlay hud, PointerOverHud pointer) : IPressHandler
{
    public bool TryHandle(in WorldPress press)
    {
        if (!press.Input.MiddleClickPressed || !combat.IsLocalPlayerCreative || pointer.IsOver(in press))
        {
            return false;
        }

        this.Pick(press.TileX, press.TileY);
        return true;
    }

    private void Pick(int tileX, int tileY)
    {
        // What is behind a standing cracked wall is not under the cursor (ADR-228 D11).
        if (HiddenChambers.Hides(terrain.ChunkWorld, tileX, tileY))
        {
            return;
        }

        if (terrain.ChunkWorld.Buildings.TryGetStructure(tileX, tileY, out StructureTile structure) &&
            !structure.IsDestroyed &&
            structure.Type != StructureKind.None)
        {
            foreach (ItemCatalogEntry item in inventory.Items.Rules.ItemCatalog.All)
            {
                if (item.Category == ItemCategory.Placeable && item.PlaceableStructureType == (byte)structure.Type)
                {
                    this.Take(item.Id);
                    return;
                }
            }

            hud.State.BuildPalette.SelectStructure(structure.Type, structure.Category);
            return;
        }

        if (terrain.ChunkWorld.Props.TryPeekPropAt(tileX, tileY, out MapProp prop) &&
            !prop.Destructibility.IsDestroyed &&
            PropYields.All.TryGetValue(prop.Type, out string? code) &&
            inventory.Items.Rules.ItemCatalog.TryGetByCode(code, out ItemCatalogEntry? yield))
        {
            this.Take(yield.Id);
        }
    }

    private void Take(uint itemId)
    {
        ushort slot = (ushort)Math.Clamp((int)inventory.SelectedHotbarSlot, 0, PlayerInventoryLayout.HotbarCount - 1);
        _ = bag.TryCreativeSetSlot((ushort)itemId, 1, slot);
    }
}
