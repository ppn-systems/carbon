// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Combat.Statuses.Config;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Maps.Building;
using Carbon.Desktop.Abstractions.Connection;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.StatusEffects;
using Carbon.Desktop.Abstractions.World.Activities;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Audio;
using Carbon.Desktop.Audio.Environment;
using Carbon.Desktop.Audio.Tracking;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Hud.Windows.Stations;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.Common.LightingAndWeather;
using Carbon.Desktop.Rendering.World;
using Carbon.Desktop.Rendering.World.Actors;
using Carbon.Desktop.Rendering.World.Actors.Mounts;
using Carbon.Desktop.Rendering.World.Actors.Poses;
using Carbon.Desktop.Rendering.World.Fishing;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Crafting;
using Carbon.Items.Definitions;
using Carbon.Maps.Biomes;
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
    private readonly FireworkView[] _sky = new FireworkView[FireworkLights.Shots];
    private readonly DoorSounds _doors = new();
    private readonly CraftWatch _crafts = new();
    private readonly PasserLook _passers = new();
    private readonly WindowNumbering _windows = new();

    /// <summary>Takes note that the hero asked for this recipe, so that the arrival of its goods is heard.</summary>
    public void CraftAsked(IWorldSession session, ushort recipeId)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (session.Items.Rules.Recipes.TryGet(recipeId, out CraftingRecipe? recipe))
        {
            session.CopyInventorySlots(_bag);
            _crafts.Await(recipe.Output.ItemId, _bag);
        }
    }

    /// <summary>Builds this frame's snapshot.</summary>
    /// <param name="session">The world session.</param>
    /// <param name="hud">HUD window state.</param>
    /// <param name="listener">Camera centre.</param>
    /// <param name="night">Whether it is night.</param>
    /// <param name="rain">Rain intensity.</param>
    /// <param name="still">Whether motion is reduced, so that a cast has no flight to wait for.</param>
    /// <param name="dt">Seconds since the last frame.</param>
    /// <returns>The snapshot.</returns>
    public WorldSoundFrame Read(IWorldSession session, HudUiState hud, Vector2 listener, bool night, float rain, bool still = false, float dt = 0f)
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
        _crafts.Look(_bag, dt);
        HudWindow? window = hud.Windows.Current;
        FishingView line = session.Fishing.View;
        (uint strikes, Vector2 struck) = session.Lightning.Landed();
        int shots = session.Season.CopyFireworks(_sky);
        BiomeKind ground = world.Ground.PeekTile(ptx, pty).Biome;
        return new WorldSoundFrame
        {
            Listener = listener,
            Stance = new HeroStance(
                player,
                session.LocalPlayerJumpHeight,
                session.LocalWater.SwimState,
                ground,
                FloorAt(buildings, ptx, pty),
                session.Pose.Action,
                SoundOf(session, session.Pose.Action.EquippedItemId),
                EffectsOn(session),
                BoatAboard.IsLocal(new FigureViews(session, session, session, session.Season), new HeroViews(session, session.Rift)),
                RiddenBy(session, player)),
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
                new Rainfall(rain, RainPlaceAt(buildings, ptx, pty, ground)),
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
                CastStory.BreaksAfter(still),
                session.Fishing.Fight is { IsRunning: true, IsCovering: false }),
            Fireworks = _sky.AsMemory(0, shots),
            Passers = _passers.Look(session, listener),
            Made = new MadeGoods(
                _crafts.Done,
                session.Smelting.Active is { } furnace ? new FurnaceOutput(furnace.TileX, furnace.TileY, furnace.OutputCount) : null),
        };
    }

    // A land of snow shows snow and no rain, roof or not.
    private static RainPlace RainPlaceAt(BuildingGrid buildings, int tileX, int tileY, BiomeKind ground) =>
        SnowLand.Is(ground) ? RainPlace.SnowLand
        : buildings.Roofs.IsRoofedAt(tileX, tileY) ? RainPlace.Roof
        : RainPlace.OpenSky;

    // The pool of a hot spring sounds like the cobbles about it: no snow underfoot, and no water (ADR-213).
    internal static StructureKind FloorAt(BuildingGrid buildings, int tileX, int tileY) =>
        !buildings.TryGetStructure(tileX, tileY, out StructureTile under) || under.IsDestroyed ? StructureKind.None
        : under.Type == StructureKind.HotSpring ? StructureKind.StoneFloor
        : under.Category == StructureCategory.Floor ? under.Type
        : StructureKind.None;

    // The animal under the hero: one who flies or has fallen is on none.
    private static ushort RiddenBy(IWorldSession session, Vector2 position)
    {
        if (session.IsLocalPlayerFlying || WorldActorRenderer.IsLocalFallen(new HeroViews(session, session.Rift)))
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

    private static ActorVisualEffectMask EffectsOn(IWorldSession session)
    {
        // The hero's own preparation is told by news, not by the bit others see (ADR-187 D5).
        ActorVisualEffectMask effects = session.Travel.Journey.Preparing ? ActorVisualEffectMask.Preparing : ActorVisualEffectMask.None;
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
