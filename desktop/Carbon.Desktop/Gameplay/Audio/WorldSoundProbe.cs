// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Combat.Statuses.Config;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.StatusEffects;
using Carbon.Desktop.Audio;
using Carbon.Desktop.Hud;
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
/// nearby campfires and doors, bag size, wallet, results serials. Read only and allocation-free after construction.
/// </summary>
internal sealed class WorldSoundProbe
{
    /// <summary>Tiles around the hero scanned for campfires.</summary>
    public const int CampfireRadiusTiles = 7;

    /// <summary>Tiles around the hero scanned for doors.</summary>
    public const int DoorRadiusTiles = 4;

    private readonly ItemSlot[] _bag = new ItemSlot[128];

    /// <summary>Builds this frame's snapshot.</summary>
    /// <param name="session">The world session.</param>
    /// <param name="hud">HUD window state.</param>
    /// <param name="listener">Camera centre.</param>
    /// <param name="move">Movement input this frame.</param>
    /// <param name="sprint">Sprint input.</param>
    /// <param name="night">Whether it is night.</param>
    /// <param name="rain">Rain intensity.</param>
    /// <returns>The snapshot.</returns>
    public WorldSoundFrame Read(IWorldSession session, HudUiState hud, Vector2 listener, Vector2 move, bool sprint, bool night, float rain)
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
            Dead = session.LocalDeath is not null,
            Level = session.IsReady ? (session.Progression.Current?.PowerRealms.ResolveTier(session.LocalPlayerPower) ?? (ushort)1) : (ushort)0,
            Gold = session.LocalPlayerGold,
            Diamonds = session.LocalPlayerDiamonds,
            BagItemCount = bagCount,
            Modal = hud.CurrentModalKind,
            PingSerial = session.Parties.PingSerial,
            FurnaceLit = session.Smelting.Active is { IsLit: true },
            EnchantSerial = session.EnchantResultSerial,
            EnchantSucceeded = session.LastEnchantResult.Succeeded,
            RepairSerial = session.Repair.ResultSerial,
            RepairSucceeded = session.Repair.LastResult.IsOk,
            LocalVisualEffects = localVfx,
            Fishing = session.LocalFishing,
            FloatPosition = new Vector2((session.LocalFishing.TileX + 0.5f) * tileSize, (session.LocalFishing.TileY + 0.5f) * tileSize),
        };
        (frame.LandedStrikes, frame.StrikePosition) = session.LandedStrikes;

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
        int nearest = int.MaxValue;
        int openDoors = 0;
        for (int dy = -CampfireRadiusTiles; dy <= CampfireRadiusTiles; dy++)
        {
            for (int dx = -CampfireRadiusTiles; dx <= CampfireRadiusTiles; dx++)
            {
                if (!buildings.TryGetStructure(ptx + dx, pty + dy, out StructureTile st) || st.IsDestroyed)
                {
                    continue;
                }

                int d2 = (dx * dx) + (dy * dy);
                if (st.Type == StructureKind.Campfire && d2 < nearest)
                {
                    nearest = d2;
                    frame.HasCampfire = true;
                    frame.CampfirePosition = new Vector2((ptx + dx + 0.5f) * tileSize, (pty + dy + 0.5f) * tileSize);
                }
                else if (st.Category == StructureCategory.Door && st.DoorState == DoorState.Open &&
                    Math.Abs(dx) <= DoorRadiusTiles && Math.Abs(dy) <= DoorRadiusTiles)
                {
                    openDoors++;
                }
            }
        }

        frame.OpenDoorsNearby = openDoors;
    }
}
