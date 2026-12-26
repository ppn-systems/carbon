// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Actions;
using Carbon.Application.World.Acts;
using Carbon.Application.World.Boats;
using Carbon.Application.World.Commands;
using Carbon.Application.World.Construction;
using Carbon.Application.World.Mounts;
using Carbon.Application.World.Players;
using Carbon.Application.World.Projectiles;
using Carbon.Application.World.Props;
using Carbon.Application.World.Stamina;
using Carbon.Application.World.Water;
using Carbon.Application.World.Weather;
using Carbon.Maps.Weather;
using Carbon.Combat.Statuses;
using System.Collections.Generic;

namespace Carbon.Application.World.Hosting.Composition;

/// <summary>Makes what a player does with their hands of one world.</summary>
internal sealed class HandParts
{
    public HandParts(WorldBlueprint built)
    {
        this.Reach = new Construction.TileReach(built.Ground.Players, built.Ground.Simulation, built.Ground.ChunkWorld, built.Creature.Construction, built.Character.Combat, built.Dependencies.TileSize);
        this.PropNotice = new(built.Ground.Outbound, built.Ground.Area.AppendTileRecipients);
        this.PropRegrowth = new PropRegrowthService(
            built.Gate, built.Ground.Players, built.Ground.Simulation, built.Ground.ChunkWorld, built.Dependencies.PropRegrowth, built.Dependencies.TileSize, built.Dependencies.TickRate,
            built.Ground.Tables, built.Ground.Outbound, built.Ground.Flusher.MarkTileDirty, this.PropNotice, this.Reach.IsWithinRange, built.Ground.Clock, built.Character.Changes);
        this.Gear = new WornGear(built.Character.ProgressionService, built.Ground.Simulation, built.Character.Updates);
        this.Wear = new EquipmentWearService(built.Ground.Tables, built.Ground.Outbound, built.Character.Changes, this.Gear);
        this.Boats = new Boats.BoatService(built.Ground.Simulation, built.Ground.ChunkWorld, built.Ground.Outbound, built.Ground.Tables, this.Wear);

        this.Mounts = new Mounts.MountService(
            built.Ground.Simulation, built.Ground.ChunkWorld, built.Character.StatusEffects, built.Ground.Outbound, built.Ground.Tables, built.Dependencies.WorldKind, built.Dependencies.GeneratorKind, this.Wear, built.Character.Chat);
        this.Vehicles = new PlayerVehicles(this.Boats, this.Mounts);
        this.SwingTarget = new(built.Ground.ChunkWorld, built.Dependencies.TileSize, this.Reach.IsInSight);
        this.PropStrikes = new(
            new PropDamage(
                built.Ground.ChunkWorld, () => this.PropRegrowth.Rules.Trees, this.PropRegrowth.PropRegrowDelayTicksLocked, built.Ground.Clock, built.Dependencies.TickRate,
                built.Ground.Flusher.DirtyChunks),
            () => this.PropRegrowth.Rules.Trees,
            built.Ground.Tables,
            this.Wear,
            new PropHarvestReward(
                built.Character.HarvestAftermath.OnBagFilledLocked,
                built.Character.HarvestAftermath.OnHarvestedLocked,
                built.Character.HarvestAftermath.GrantLocked),
            new PropYieldOnGround(
                built.Ground.Tables, built.Ground.Entropy, built.Ground.Clock, built.Creature.GroundLoot, built.Dependencies.TileSize,
                state => built.Character.StatusEffects.TryGetBuffer(state.Entity, out StatusEffectBuffer held)
                    ? held.HarvestYieldMultiplier(built.Character.StatusEffects.Catalog)
                    : 1f));
        this.PropSwing = new PropSwing(
            built.Ground.Simulation, this.SwingTarget, this.PropStrikes, this.PropNotice, built.Ground.Outbound, new StructureBlowService(built.Creature.Construction, built.Ground.Tables, built.Ground.Outbound));
        this.Projectiles = new ProjectileService(built.Ground.Simulation, built.Ground.ChunkWorld, WorldLayers.Monster, built.Ground.Ids);

        this.Stamina = new StaminaService(built.Ground.Simulation, built.Dependencies.Stamina, built.Ground.Outbound);
        this.Protection = new Players.PlayerProtection(built.Ground.Simulation, built.Character.StatusEffects, built.Dependencies.TickRate, built.Ground.Clock);
        void CollectKnowers(ulong networkId, List<ulong> knowers) => built.Creature.LateReplication.Value.CollectKnowers(networkId, knowers);
        this.Acts = new PlayerActs(
            built.Ground.Players,
            built.Ground.Simulation,
            built.Ground.Outbound,
            built.Ground.Clock,
            built.Dependencies.TileSize,
            built.Dependencies.TickRate,
            CollectKnowers);
        this.Consumables = new(built.Ground.Simulation, built.Character.Combat, built.Character.StatusEffects);
        this.Oxygen = new OxygenService(built.Ground.Simulation, built.Ground.ChunkWorld, built.Character.StatusEffects, built.Ground.Outbound, this.Boats.IsAboardLocked);
        this.WeatherRules = built.Dependencies.Weather;
        this.LateWeather = new();
        built.Creature.Creatures.Ai.GetDetectionScale = position => this.LateWeather.Value.DetectionScaleAt(position);
        this.CommandExecutor = new WorldCommandExecutor(built.Target, this.Acts);
    }

    internal PlayerActs Acts { get; }

    internal BoatService Boats { get; }

    internal WorldCommandExecutor CommandExecutor { get; }

    internal ConsumableEffects Consumables { get; }

    internal WornGear Gear { get; }

    internal Late<WeatherService> LateWeather { get; }

    internal MountService Mounts { get; }

    internal OxygenService Oxygen { get; }

    internal ProjectileService Projectiles { get; }

    internal PropRegrowthService PropRegrowth { get; }

    internal PropChangeNotice PropNotice { get; }

    internal PropStrikeService PropStrikes { get; }

    internal PropSwing PropSwing { get; }

    internal PropSwingTarget SwingTarget { get; }

    internal Players.PlayerProtection Protection { get; }

    internal Construction.TileReach Reach { get; }

    internal StaminaService Stamina { get; }

    internal PlayerVehicles Vehicles { get; }

    internal EquipmentWearService Wear { get; }

    internal WeatherRules? WeatherRules { get; }
}
