// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using Carbon.Combat.Statuses.Config;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Maps.Building;
using Carbon.Desktop.Abstractions.StatusEffects;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Audio.Tracking;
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
    public static HeroStance Stance(IWorldReadModel session, Vector2 player, BuildingGrid buildings, int tileX, int tileY, BiomeKind ground) => new(
        player,
        session.LocalPlayerJumpHeight,
        session.LocalWater.SwimState,
        ground,
        FloorAt(buildings, tileX, tileY),
        session.Pose.Action,
        SoundOf(session, session.Pose.Action.EquippedItemId),
        EffectsOn(session),
        BoatAboard.IsLocal(session),
        RiddenBy(session, player));

    // The pool of a hot spring sounds like the cobbles about it: no snow underfoot, and no water (ADR-213).
    internal static StructureKind FloorAt(BuildingGrid buildings, int tileX, int tileY) =>
        !buildings.TryGetStructure(tileX, tileY, out StructureTile under) || under.IsDestroyed ? StructureKind.None
        : under.Type == StructureKind.HotSpring ? StructureKind.StoneFloor
        : under.Category == StructureCategory.Floor ? under.Type
        : StructureKind.None;

    // The animal under the hero: one who flies or has fallen is on none.
    private static ushort RiddenBy(IWorldReadModel session, Vector2 position)
    {
        if (session.IsLocalPlayerFlying || WorldActorRenderer.IsLocalFallen(session))
        {
            return 0;
        }

        uint held = session.SelectedHotbarSlot < PlayerInventoryLayout.HotbarCount ? session.GetInventorySlot(session.SelectedHotbarSlot).ItemId : 0U;
        return (ushort)MountRiding.Resolve(
            session.ChunkWorld,
            session.WorldKind,
            session.WorldId,
            ActorMotion.HeldDefinition(session, held),
            WorldActorRenderer.ResolveLocalStatusVisuals(session).VisualEffects,
            position);
    }

    private static ActorVisualEffectMask EffectsOn(IWorldReadModel session)
    {
        // The hero's own preparation is told by news, not by the bit others see (ADR-187 D5).
        ActorVisualEffectMask effects = session.Travel.Journey.Preparing ? ActorVisualEffectMask.Preparing : ActorVisualEffectMask.None;
        IReadOnlyList<LocalStatusEffect> statuses = session.LocalStatusEffects;
        StatusEffectCatalog catalog = session.StatusEffectDefinitions;
        for (int i = 0; i < statuses.Count; i++)
        {
            if (catalog.TryGet(statuses[i].EffectId, out StatusEffectDefinition definition))
            {
                effects |= definition.VisualMask;
            }
        }

        return effects;
    }

    private static ConsumedSound SoundOf(IWorldReadModel session, uint itemId)
    {
        if (itemId == 0 || !session.Items.TryGet(itemId, out ItemCatalogEntry? item))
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

        return session.Foods.TryGet(session.Items, itemId, out _) ? ConsumedSound.Meal : ConsumedSound.Silent;
    }
}
