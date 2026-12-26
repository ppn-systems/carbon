// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Combat.Statuses.Config;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.StatusEffects;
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
using Carbon.Maps.Data;

namespace Carbon.Desktop.Gameplay.Audio;

/// <summary>
/// Reads the world state the audio director needs from the session once per frame (ADR-057): surface under the hero,
/// nearby campfires, lit furnaces and doors that moved, bag size, wallet, results serials. Read only and allocation-free after construction.
/// </summary>
internal sealed class WorldSoundProbe
{
    /// <summary>Tiles around the hero scanned for campfires and lit furnaces.</summary>
    public const int FireRadiusTiles = 7;

    private readonly ItemSlot[] _bag = new ItemSlot[128];
    private readonly DoorSounds _doors = new();
    private HudWindow? _window;
    private uint _windowSerial;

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
        MapTile tile = world.GetTileAtWorld(ptx, pty);
        BuildingGrid buildings = world.Buildings;
        StructureKind floor = buildings.TryGetStructure(ptx, pty, out StructureTile under) && under.Category == StructureCategory.Floor && !under.IsDestroyed
            ? under.Type
            : StructureKind.None;

        session.CopyInventorySlots(_bag);
        int bagCount = 0;
        for (int i = 0; i < _bag.Length; i++)
        {
            bagCount += Math.Max(0, _bag[i].Quantity);
        }

        ActorVisualEffectMask localVfx = ActorVisualEffectMask.None;
        System.Collections.Generic.IReadOnlyList<LocalStatusEffect> localStatuses = session.LocalStatusEffects;
        StatusEffectCatalog statusCatalog = session.StatusEffectDefinitions;
        for (int i = 0; i < localStatuses.Count; i++)
        {
            if (statusCatalog.TryGet(localStatuses[i].EffectId, out StatusEffectDefinition def))
            {
                localVfx |= def.VisualMask;
            }
        }

        HudWindow? window = hud.Windows.Current;
        if (window != _window)
        {
            _window = window;
            _windowSerial++;
        }

        WorldSoundFrame frame = new()
        {
            Listener = listener,
            PlayerPosition = player,
            TileSize = tileSize,
            Health = session.LocalPlayerHealth,
            MaxHealth = session.LocalPlayerMaxHealth,
            Moving = move != Vector2.Zero,
            Sprinting = sprint,
            JumpHeight = session.LocalPlayerJumpHeight,
            Swim = session.LocalWater.SwimState,
            Biome = tile.Biome,
            Floor = floor,
            Night = night,
            Rain = rain,
            WorldKind = session.WorldKind,
            WorldId = session.WorldId,
            Action = session.CurrentAction,
            Consumed = SoundOf(session, session.CurrentAction.EquippedItemId),
            Dead = session.Death.View is not null,
            Level = session.IsReady ? (session.Progression.Current?.PowerRealms.ResolveTier(session.LocalPlayerPower) ?? (ushort)1) : (ushort)0,
            Gold = session.LocalPlayerGold,
            Diamonds = session.LocalPlayerDiamonds,
            BagItemCount = bagCount,
            WindowOpen = window is not null,
            TraderOpen = window is TradeWindow,
            WindowSerial = _windowSerial,
            PingSerial = session.Parties.PingSerial,
            EnchantSerial = session.Forge.EnchantResultSerial,
            EnchantSucceeded = session.Forge.LastEnchantResult.Succeeded,
            RepairSerial = session.Repair.ResultSerial,
            RepairSucceeded = session.Repair.LastResult.IsOk,
            LocalVisualEffects = localVfx,
            Fishing = session.Fishing.View,
            // The cast's own story says when its float lands and its fish breaks out.
            FloatLandsAfter = CastStory.LandsAfter(still),
            FishBreaksAfter = CastStory.BreaksAfter(still),
            FloatPosition = new Vector2((session.Fishing.View.TileX + 0.5f) * tileSize, (session.Fishing.View.TileY + 0.5f) * tileSize),
        };
        (frame.LandedStrikes, frame.StrikePosition) = session.Lightning.Landed();

        frame.DoorsMoved = _doors.Look(buildings, ptx, pty, tileSize, frame.WorldId);
        ScanStructures(buildings, ptx, pty, tileSize, ref frame);
        return frame;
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

    private static void ScanStructures(BuildingGrid buildings, int ptx, int pty, float tileSize, ref WorldSoundFrame frame)
    {
        int nearestCampfire = int.MaxValue;
        int nearestFurnace = int.MaxValue;
        for (int dy = -FireRadiusTiles; dy <= FireRadiusTiles; dy++)
        {
            for (int dx = -FireRadiusTiles; dx <= FireRadiusTiles; dx++)
            {
                if (!buildings.TryGetStructure(ptx + dx, pty + dy, out StructureTile st) || st.IsDestroyed)
                {
                    continue;
                }

                int d2 = (dx * dx) + (dy * dy);
                Vector2 middle = new((ptx + dx + 0.5f) * tileSize, (pty + dy + 0.5f) * tileSize);
                if (st.Type == StructureKind.Campfire && d2 < nearestCampfire)
                {
                    nearestCampfire = d2;
                    frame.HasCampfire = true;
                    frame.CampfirePosition = middle;
                }
                else if (st.Type == StructureKind.Furnace && st.DoorState == DoorState.Open && d2 < nearestFurnace)
                {
                    // A furnace burns while its structure says so (see BuildingGrid.SetFurnaceLit), window or none.
                    nearestFurnace = d2;
                    frame.HasLitFurnace = true;
                    frame.FurnacePosition = middle;
                }
            }
        }
    }
}
