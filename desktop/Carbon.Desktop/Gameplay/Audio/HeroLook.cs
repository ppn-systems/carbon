// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using Carbon.Combat.Statuses.Config;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Maps.Building;
using Carbon.Desktop.Abstractions.StatusEffects;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Audio.Tracking;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.World.Actors;
using Carbon.Desktop.Rendering.World.Actors.Mounts;
using Carbon.Desktop.Rendering.World.Actors.Poses;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Structures;

namespace Carbon.Desktop.Gameplay.Audio;

/// <summary>Reads the hero as they are heard: how they stand, what they hold and ride, and how hurt they are.</summary>
internal static class HeroLook
{
    /// <summary>How the hero stands on the tile under them.</summary>
    public static HeroStance Stance(
        in FigureViews figure, in HeroViews own, IWorldEconomyView economy, Vector2 player, BuildingGrid buildings, (int X, int Y) tile, BiomeKind ground) => new(
        player,
        figure.Terrain.LocalPlayerJumpHeight,
        figure.Terrain.LocalWater.SwimState,
        ground,
        FloorAt(buildings, tile.X, tile.Y),
        own.Combat.Pose.Action,
        SoundOf(figure.Inventory, own.Combat.Pose.Action.EquippedItemId),
        EffectsOn(own.Combat, economy),
        BoatAboard.IsLocal(in figure, in own),
        RiddenBy(in figure, in own, player));

    // The pool of a hot spring sounds like the cobbles about it: no snow underfoot, and no water (ADR-213).
    internal static StructureKind FloorAt(BuildingGrid buildings, int tileX, int tileY) =>
        !buildings.TryGetStructure(tileX, tileY, out StructureTile under) || under.IsDestroyed ? StructureKind.None
        : under.Type == StructureKind.HotSpring ? StructureKind.StoneFloor
        : under.Category == StructureCategory.Floor ? under.Type
        : StructureKind.None;

    // The animal under the hero: one who flies or has fallen is on none.
    private static ushort RiddenBy(in FigureViews figure, in HeroViews own, Vector2 position)
    {
        if (own.Combat.IsLocalPlayerFlying || WorldActorRenderer.IsLocalFallen(in own))
        {
            return 0;
        }

        IWorldInventoryView inventory = figure.Inventory;
        uint held = inventory.SelectedHotbarSlot < PlayerInventoryLayout.HotbarCount ? inventory.GetInventorySlot(inventory.SelectedHotbarSlot).ItemId : 0U;
        return (ushort)MountRiding.Resolve(
            figure.Terrain.ChunkWorld,
            figure.Terrain.WorldKind,
            figure.Terrain.WorldId,
            ActorMotion.HeldDefinition(inventory, held),
            WorldActorRenderer.ResolveLocalStatusVisuals(own.Combat).VisualEffects,
            position);
    }

    private static ActorVisualEffectMask EffectsOn(IWorldCombatView combat, IWorldEconomyView economy)
    {
        // The hero's own preparation is told by news, not by the bit others see (ADR-187 D5).
        ActorVisualEffectMask effects = economy.Travel.Journey.Preparing ? ActorVisualEffectMask.Preparing : ActorVisualEffectMask.None;
        IReadOnlyList<LocalStatusEffect> statuses = combat.LocalStatusEffects;
        StatusEffectCatalog catalog = combat.StatusEffectDefinitions;
        for (int i = 0; i < statuses.Count; i++)
        {
            if (catalog.TryGet(statuses[i].EffectId, out StatusEffectDefinition definition))
            {
                effects |= definition.VisualMask;
            }
        }

        return effects;
    }

    private static ConsumedSound SoundOf(IWorldInventoryView inventory, uint itemId)
    {
        if (itemId == 0 || !inventory.Items.TryGet(itemId, out ItemCatalogEntry? item))
        {
            return ConsumedSound.Silent;
        }

        if (item.CallsWorldBoss)
        {
            return ConsumedSound.Horn;
        }

        if (ConsumableRules.IsDrink(item))
        {
            return ConsumedSound.Drink;
        }

        return inventory.Foods.TryGet(inventory.Items, itemId, out _) ? ConsumedSound.Meal : ConsumedSound.Silent;
    }
}
