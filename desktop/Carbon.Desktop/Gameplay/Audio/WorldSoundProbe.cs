// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Combat.Statuses.Config;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.StatusEffects;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Audio;
using Carbon.Desktop.Hud;
using Carbon.Desktop.Hud.Windows;
using Carbon.Desktop.Rendering.World.Fishing;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Gameplay.Audio;

/// <summary>
/// Reads the world state the audio director needs from the session once per frame (ADR-057): surface under the hero,
/// nearby campfires, lit furnaces and doors that moved, bag size, wallet, results serials. Read only and allocation-free after construction.
/// </summary>
internal sealed class WorldSoundProbe
{
    private readonly ItemSlot[] _bag = new ItemSlot[128];
    private readonly DoorSounds _doors = new();
    private readonly WindowNumbering _windows = new();

    /// <summary>Builds this frame's snapshot.</summary>
    /// <param name="session">The world session.</param>
    /// <param name="hud">HUD window state.</param>
    /// <param name="listener">Camera centre.</param>
    /// <param name="move">Movement input this frame.</param>
    /// <param name="sprint">Sprint input.</param>
    /// <param name="night">Whether it is night.</param>
    /// <param name="rain">Rain intensity.</param>
    /// <param name="still">Whether motion is reduced, so that a cast has no flight to wait for.</param>
    /// <returns>The snapshot.</returns>
    public WorldSoundFrame Read(IWorldSession session, HudUiState hud, Vector2 listener, Vector2 move, bool sprint, bool night, float rain, bool still = false)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(hud);
        Vector2 player = session.LocalPlayerInterpolatedPosition;
        ChunkWorld2D world = session.ChunkWorld;
        float tileSize = world.TileSize;
        int ptx = (int)MathF.Floor(player.X / tileSize);
        int pty = (int)MathF.Floor(player.Y / tileSize);
        BuildingGrid buildings = world.Buildings;
        session.CopyInventorySlots(_bag);
        HudWindow? window = hud.Windows.Current;
        FishingView line = session.Fishing.View;
        (uint strikes, Vector2 struck) = session.Lightning.Landed();
        return new WorldSoundFrame
        {
            Listener = listener,
            Stance = new HeroStance(
                player,
                move != Vector2.Zero,
                sprint,
                session.LocalPlayerJumpHeight,
                session.LocalWater.SwimState,
                world.GetTileAtWorld(ptx, pty).Biome,
                FloorAt(buildings, ptx, pty),
                session.CurrentAction,
                SoundOf(session, session.CurrentAction.EquippedItemId),
                EffectsOn(session)),
            Health = new HeroHealth(session.LocalPlayerHealth, session.LocalPlayerMaxHealth, session.Death.View is not null),
            Purse = new HeroPurse(
                session.LocalPlayerGold,
                session.LocalPlayerDiamonds,
                BagTally.Count(_bag),
                session.IsReady ? (session.Progression.Current?.PowerRealms.ResolveTier(session.LocalPlayerPower) ?? (ushort)1) : (ushort)0),
            Results = new WindowResults(
                window is not null,
                window is TradeWindow,
                _windows.Look(window),
                session.Parties.PingSerial,
                session.Forge.EnchantResultSerial,
                session.Forge.LastEnchantResult.Succeeded,
                session.Repair.ResultSerial,
                session.Repair.LastResult.IsOk),
            Around = new Surroundings(
                session.WorldId,
                session.WorldKind,
                night,
                rain,
                tileSize,
                FireSearch.Around(buildings, ptx, pty, tileSize),
                _doors.Look(buildings, ptx, pty, tileSize, session.WorldId),
                strikes,
                struck,
                session.LinkState != SessionLinkState.Online),
            // The cast's own story says when its float lands and its fish breaks out.
            Line = new WaterLine(
                line,
                new Vector2((line.TileX + 0.5f) * tileSize, (line.TileY + 0.5f) * tileSize),
                CastStory.LandsAfter(still),
                CastStory.BreaksAfter(still)),
        };
    }

    private static StructureKind FloorAt(BuildingGrid buildings, int tileX, int tileY) =>
        buildings.TryGetStructure(tileX, tileY, out StructureTile under) && under.Category == StructureCategory.Floor && !under.IsDestroyed
            ? under.Type
            : StructureKind.None;

    private static ActorVisualEffectMask EffectsOn(IWorldSession session)
    {
        ActorVisualEffectMask effects = ActorVisualEffectMask.None;
        System.Collections.Generic.IReadOnlyList<LocalStatusEffect> statuses = session.LocalStatusEffects;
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

    private static ConsumedSound SoundOf(IWorldSession session, uint itemId)
    {
        if (itemId == 0 || !session.Items.TryGet(itemId, out ItemCatalogEntry? item))
        {
            return ConsumedSound.Silent;
        }

        if (ConsumableRules.IsDrink(item))
        {
            return ConsumedSound.Drink;
        }

        return session.Foods.TryGet(session.Items, itemId, out _) ? ConsumedSound.Meal : ConsumedSound.Silent;
    }
}
