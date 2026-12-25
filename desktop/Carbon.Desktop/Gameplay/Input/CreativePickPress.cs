// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Items;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Hud;
using Carbon.Items.Catalog;
using Carbon.Items.Definitions;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Props;

namespace Carbon.Desktop.Gameplay.Input;

/// <summary>A middle click in Creative Mode takes what stands under the cursor into the selected slot (ADR-078).</summary>
internal sealed class CreativePickPress(IWorldSession session, HudOverlayRenderer hud) : IPressHandler
{
    public bool TryHandle(in WorldPress press)
    {
        if (!press.Input.MiddleClickPressed || !session.IsLocalPlayerCreative)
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

        if (session.ChunkWorld.TryPeekPropAt(tileX, tileY, out MapProp prop) &&
            !prop.Destructibility.IsDestroyed &&
            CodeOf(prop.Type) is { } code &&
            session.Items.Rules.ItemCatalog.TryGetByCode(code, out ItemCatalogEntry? yield))
        {
            this.Take(yield.Id);
        }
    }

    private void Take(uint itemId)
    {
        ushort slot = (ushort)Math.Clamp((int)session.SelectedHotbarSlot, 0, PlayerInventoryLayout.HotbarCount - 1);
        _ = session.TryCreativeSpawnItem((ushort)itemId, 1, slot, CreativeInventoryOp.SetSlot);
    }

    private static string? CodeOf(MapPropKind kind) => kind switch
    {
        MapPropKind.OakTree or MapPropKind.PineTree or MapPropKind.SnowPine or MapPropKind.PalmTree
            or MapPropKind.BirchTree or MapPropKind.WillowTree or MapPropKind.DeadTree
            or MapPropKind.AcaciaTree or MapPropKind.CherryBlossomTree or MapPropKind.FallenBranch => "oak_log",
        MapPropKind.Boulder or MapPropKind.BasaltPillar or MapPropKind.LooseStones or MapPropKind.StalagmiteSpire => "stone",
        MapPropKind.CopperVein => "copper_ore",
        MapPropKind.IronVein => "iron_ore",
        MapPropKind.GoldVein => "gold_ore",
        MapPropKind.CoalDeposit => "coal",
        MapPropKind.SilverVein => "silverthorn_ore",
        MapPropKind.EmberiteVein => "emberite_ore",
        MapPropKind.StarfallVein => "starfall_ore",
        MapPropKind.CrystalCluster or MapPropKind.GlacialCrystal => "mana_crystal",
        MapPropKind.MushroomCluster => "glow_mushroom",
        MapPropKind.Cactus or MapPropKind.Bush or MapPropKind.DryBush or MapPropKind.DuneGrass
            or MapPropKind.AncientShrine or MapPropKind.BonePile or MapPropKind.CobwebCluster
            or MapPropKind.SoulBrazier or MapPropKind.FloorSpikeTrap or MapPropKind.ToxicSporeVent
            or MapPropKind.None => null,
        _ => null,
    };
}
