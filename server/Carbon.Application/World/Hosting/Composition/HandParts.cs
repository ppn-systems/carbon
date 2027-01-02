// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Actions;
using Carbon.Application.World.Acts;
using Carbon.Application.World.Boats;
using Carbon.Application.World.Caverns;
using Carbon.Application.World.Core;
using Carbon.Application.World.Gear;
using Carbon.Application.World.Mounts;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Gear;
using Carbon.Application.World.Players.Steps;
using Carbon.Application.World.Projectiles;
using Carbon.Application.World.Props;
using Carbon.Application.World.Stamina;
using Carbon.Application.World.Water;
using Carbon.Combat.Statuses;

namespace Carbon.Application.World.Hosting.Composition;

/// <summary>Makes what a player does with their hands of one world.</summary>
internal sealed class HandParts
{
    public HandParts(WorldBlueprint built)
    {
        this.Reach = new TileReach(built.Ground.Players, built.Ground.Simulation, built.Ground.ChunkWorld, built.Dependencies.StructureCatalog, built.Dependencies.TileSize);
        this.PropNotice = new(built.Ground.Outbound, built.Ground.Area.AppendTileRecipients, built.Ground.DirtyChunks.MarkTileDirty);
        this.Trees = new TreeGround(built.Ground.ChunkWorld, built.Ground.Tables, built.Ground.Clock, built.Dependencies.TickRate);
        TilePresence presence = new(built.Ground.Players, built.Ground.Simulation, built.Dependencies.TileSize);
        this.PropRegrowth = new PropRegrowth(
            built.Ground.ChunkWorld, built.Ground.Tables, built.Ground.Clock, built.Dependencies.TickRate, presence, this.PropNotice,
            built.Ground.DirtyChunks.MarkTileDirty);
        this.PropScenes = new PropDebugScenes(built.Ground.ChunkWorld, this.Trees);
        this.Gear = new WornGear(built.Character.DerivedStats, built.Ground.Simulation, built.Character.Updates);
        this.Wear = new EquipmentWearService(built.Ground.Tables, built.Ground.Outbound, built.Ground.BagReplicator, built.Character.Changes, this.Gear);
        this.Boats = new Boats.BoatService(built.Ground.Simulation, built.Ground.ChunkWorld, built.Ground.BagReplicator, built.Ground.Tables, this.Wear);

        this.Mounts = new Mounts.MountService(
            built.Ground.Simulation, built.Ground.ChunkWorld, built.Character.StatusEffects, built.Ground.BagReplicator, built.Ground.Tables, built.Ground.Traits, this.Wear);
        this.Unsaddling = new Mounts.MountUnsaddling(this.Mounts, built.Character.StatusEffects, built.Ground.Tables, built.Character.Chat);
        this.Vehicles = new PlayerVehicles(this.Boats, this.Mounts);
        this.SwingTarget = new(built.Ground.ChunkWorld, built.Dependencies.TileSize, this.Reach.IsInSight);
        PropHarvestReward reward = new(
            built.Character.HarvestAftermath.OnBagFilledLocked,
            built.Character.HarvestAftermath.OnHarvestedLocked,
            built.Character.HarvestAftermath.GrantLocked);
        this.Motherlodes = new MotherlodeParts(built, presence, this.PropNotice, reward);
        float Blessing(PlayerState state) => built.Character.StatusEffects.TryGetBuffer(state.Entity, out StatusEffectBuffer held)
            ? held.HarvestYieldMultiplier(built.Character.StatusEffects.Catalog)
            : 1f;
        this.Motherlodes.Payout.UseBlessing(Blessing);
        this.GreatRocks = new GreatRocks(
            new GreatRockDraw(built.Ground.Tables, built.Ground.Entropy, new MineStrength(built.Ground.ChunkWorld)),
            built.Ground.Clock, built.Creature.GroundLoot,
            built.Ground.Simulation, built.Creature.Creatures, new GreatRockPlaces(built.Ground.ChunkWorld, presence), built.Dependencies.TickRate);
        PropDamage damage = new(built.Ground.ChunkWorld, built.Ground.Tables, built.Ground.Clock, built.Dependencies.TickRate, built.Ground.DirtyChunks.Keys);
        this.PropBreaking = new PropBreaking(
            damage,
            built.Ground.Tables,
            reward,
            new PropYieldOnGround(
                built.Ground.Tables, built.Ground.Entropy, built.Ground.Clock, built.Creature.GroundLoot, built.Dependencies.TileSize,
                Blessing),
            this.GreatRocks);
        PropStrikeService strikes = new(damage, built.Ground.Tables, this.Wear, this.PropBreaking, this.Motherlodes.Strikes);
        this.PropBlow = new PropBlow(strikes, this.PropNotice, built.Ground.BagReplicator);
        this.Projectiles = new ProjectileService(built.Ground.Simulation, built.Ground.ChunkWorld.Physics, WorldLayers.Monster, built.Ground.Ids);

        this.Cadence = new SwingCadence(built.Ground.Cooldowns, built.Character.Needs, built.Dependencies.TickRate);
        this.Stamina = new StaminaService(built.Ground.Simulation, built.Dependencies.Stamina, built.Ground.Outbound);
        this.Protection = new Players.Steps.PlayerProtection(built.Ground.Simulation, built.Character.StatusEffects, built.Dependencies.TickRate, built.Ground.Clock);
        this.Acts = new PlayerActs(
            built.Ground.Players,
            built.Ground.Outbound,
            built.Ground.Clock,
            built.Dependencies.TickRate,
            built.Ground.Onlookers);
        this.CommandActs = new(this.Acts, built.Ground.Players, built.Ground.Simulation, built.Dependencies.TileSize);
        this.Consumables = new(built.Ground.Simulation, built.Character.CombatAnnouncer, built.Character.StatusEffects);
        this.Oxygen = new OxygenService(built.Ground.Simulation, built.Ground.ChunkWorld, built.Character.StatusEffects, built.Ground.Outbound, this.Boats.IsAboardLocked);
    }

    internal PlayerActs Acts { get; }

    internal Commands.CommandActs CommandActs { get; }

    internal BoatService Boats { get; }

    internal SwingCadence Cadence { get; }

    internal ConsumableEffects Consumables { get; }

    internal WornGear Gear { get; }

    internal GreatRocks GreatRocks { get; }

    internal MotherlodeParts Motherlodes { get; }

    internal MountService Mounts { get; }

    internal MountUnsaddling Unsaddling { get; }

    internal OxygenService Oxygen { get; }

    internal ProjectileService Projectiles { get; }

    internal PropBlow PropBlow { get; }

    internal PropBreaking PropBreaking { get; }

    internal PropDebugScenes PropScenes { get; }

    internal PropRegrowth PropRegrowth { get; }

    internal TreeGround Trees { get; }

    internal PropChangeNotice PropNotice { get; }

    internal PropSwingTarget SwingTarget { get; }

    internal Players.Steps.PlayerProtection Protection { get; }

    internal TileReach Reach { get; }

    internal StaminaService Stamina { get; }

    internal PlayerVehicles Vehicles { get; }

    internal EquipmentWearService Wear { get; }
}
