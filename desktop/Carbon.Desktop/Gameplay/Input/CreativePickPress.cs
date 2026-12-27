// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Items.Creative;
using Carbon.Contracts.Items.Inventory;
using Carbon.Contracts.Maps.Building;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Hud;
using Carbon.Items.Catalog;
using Carbon.Items.Definitions;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Props;

namespace Carbon.Desktop.Gameplay.Input;

/// <summary>
/// A middle click in Creative Mode takes what stands under the cursor into the selected slot (ADR-078); on the HUD it
/// picks nothing.
/// </summary>
internal sealed class CreativePickPress(IWorldSession session, HudOverlayRenderer hud, PointerOverHud pointer) : IPressHandler
{
    public bool TryHandle(in WorldPress press)
    {
        if (!press.Input.MiddleClickPressed || !session.IsLocalPlayerCreative || pointer.IsOver(in press))
        {
            return false;
        }

        this.Pick(press.TileX, press.TileY);
        return true;
    }

    private void Pick(int tileX, int tileY)
    {
        if (session.ChunkWorld.Buildings.TryGetStructure(tileX, tileY, out StructureTile structure) &&
            !structure.IsDestroyed &&
            structure.Type != StructureKind.None)
        {
            foreach (ItemCatalogEntry item in session.Items.Rules.ItemCatalog.All)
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

        if (session.ChunkWorld.Props.TryPeekPropAt(tileX, tileY, out MapProp prop) &&
            !prop.Destructibility.IsDestroyed &&
            PropYields.All.TryGetValue(prop.Type, out string? code) &&
            session.Items.Rules.ItemCatalog.TryGetByCode(code, out ItemCatalogEntry? yield))
        {
            this.Take(yield.Id);
        }
    }

    private void Take(uint itemId)
    {
        ushort slot = (ushort)Math.Clamp((int)session.SelectedHotbarSlot, 0, PlayerInventoryLayout.HotbarCount - 1);
        _ = session.Bag.TryCreativeSpawnItem((ushort)itemId, 1, slot, CreativeInventoryOp.SetSlot);
    }
}
