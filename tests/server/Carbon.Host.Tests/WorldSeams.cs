// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.Social.Parties;
using Carbon.Application.World;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Bounties;
using Carbon.Application.World.Core.Spatial;
using Carbon.Application.World.Creative;
using Carbon.Application.World.Duels;
using Carbon.Application.World.Grounds;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Loot;
using Carbon.Application.World.PlayerTrade;
using Carbon.Application.World.Players;
using Carbon.Application.World.Quests;
using Carbon.Application.World.Rift.Offers;
using Carbon.Application.World.Rift.Rewards;
using Carbon.Application.World.Tower;
using Carbon.Application.World.Treasure;
using Carbon.Application.World.Treasure.Maps;
using Carbon.Application.World.War;
using Carbon.Application.World.WorldBoss;
using Carbon.Contracts.Common;
using Carbon.Contracts.Maps.Building;
using Carbon.Contracts.Maps.Environment;
using Carbon.Economy.Loot;
using Carbon.Items.Rift;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Hydrology;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;

namespace Carbon.Host.Tests;

/// <summary>What only tests read or do in a world: its features, and the shortcuts past a fight or a build.</summary>
internal static class WorldSeams
{
    extension(AuthoritativeWorld world)
    {
        internal Carbon.Application.World.Combat.Damage.PlayerDamage Damage => world.Features.Damage;

        internal Carbon.Application.World.Combat.Damage.MonsterStrikes MonsterStrikes => world.Features.MonsterStrikes;

        internal Carbon.Application.World.Combat.Damage.MonsterDamage MonsterDamage => world.Features.MonsterDamage;

        internal Carbon.Application.World.Combat.Damage.HitPay HitPay => world.Features.HitPay;

        internal Carbon.Application.World.Combat.Kills.KillPay KillPay => world.Features.KillPay;

        internal Carbon.Application.World.Combat.Kills.MonsterDeath Deaths => world.Features.Deaths;

        internal Application.World.Combat.RecentHurters Hurters => world.Features.Hurters;

        internal WorldBossFight BossFight => world.Features.BossFight;

        internal bool BossSearching => world.Features.WorldBoss?.IsSearching == true;

        internal bool CallSearching => world.Features.WorldBossCall?.IsSearching == true;

        /// <summary>A player's effect lands on the boss, as a skill of theirs would.</summary>
        internal void AfflictWorldBoss(ulong connectionId, string effectKey)
        {
            WorldFeatures parts = world.Features;
            lock (world.Gate)
            {
                if (parts.Players.TryGetByConnection(connectionId, out PlayerState? state) &&
                    parts.StatusEffects.Catalog.TryGetByKey(effectKey, out Carbon.Combat.Statuses.Config.StatusEffectDefinition definition))
                {
                    _ = parts.StatusEffects.Apply(
                        parts.BossFight.Entity, definition, state.Entity, Carbon.Combat.Statuses.StatusSource.Skill, 0);
                }
            }
        }

        /// <summary>The boss's share of one tick alone, in the order the tick takes it, to count its bytes.</summary>
        internal void MeasureWorldBossTick()
        {
            WorldFeatures parts = world.Features;
            lock (world.Gate)
            {
                parts.WorldBoss?.StepLocked();
                if (world.CurrentTick % world.TickRate == 0UL)
                {
                    parts.WorldBoss?.StepSecondLocked();
                    parts.WorldBossClaims.PayLocked();
                    parts.WorldBossStatus.SendLocked();
                }
            }
        }

        /// <summary>Reads the purse of the player on <paramref name="connectionId"/>; false when they are not here.</summary>
        internal bool TryGetPurse(ulong connectionId, out long gold, out long diamonds)
        {
            lock (world.Gate)
            {
                bool here = world.Features.Players.TryGetByConnection(connectionId, out PlayerState? state);
                gold = here ? state!.Wallet.Gold : 0L;
                diamonds = here ? state!.Wallet.Diamonds : 0L;
                return here;
            }
        }

        internal Carbon.Application.World.Replication.Chunks.ChunkDeltaServer ChunkDeltas => world.Features.ChunkDeltas;

        internal RunningHunts Hunts => world.Features.RunningHunts;

        internal MapSources MapSources => world.Features.MapSources;

        internal GroundLootService GroundLoot => world.Features.GroundLoot;

        internal GroundLootBook LyingLoot => world.Features.LyingLoot;

        internal DefenceGrounds Defence => world.Features.Defence;

        internal CreativeModes CreativeModes => world.Features.CreativeModes;

        internal BountyProgressBook BountyBook => world.Features.BountyBook!;

        internal BountyKillCounter BountyKills => world.Features.BountyKills;

        internal TowerAdmission Towers => world.Features.TowerAdmission!;

        internal RiftAdmission Rifts => world.Features.RiftAdmission!;

        internal RiftLedger RiftLedger => world.Features.RiftLedger;

        internal SeasonSeam Seasons => new(world);

        internal Carbon.Application.World.Persistence.Characters.CharacterExchanges Exchanges => world.Features.Exchanges;

        internal Carbon.Application.World.Persistence.Characters.CharacterSaveHolds SaveHolds => world.Features.SaveHolds;

        internal Carbon.Application.World.Persistence.Characters.CharacterSaveQueue SaveQueue => world.Features.SaveQueue;

        internal Application.World.FastTravel.StationAccess StationAccess => world.Features.StationAccess;

        internal Application.World.FastTravel.TravelPlaces TravelPlaces => world.Features.TravelPlaces;

        internal Application.World.Caverns.CryptChestFill CryptFill => world.Features.CryptFill;

        internal Application.World.Caverns.CryptRefill CryptRefill => world.Features.CryptRefill;

        internal Application.World.Caverns.MinerCacheRefill MinerCaches => world.Features.MinerCaches;

        internal StructureCatalog StructureCatalog => world.Features.Construction.Catalog;

        internal GuildWarService? War => world.Features.Warfield.War;

        internal DuelService DuelRules => world.Features.Duels;

        internal Application.World.Outposts.OutpostPlaces? OutpostPlaces => world.Features.OutpostPlaces;

        internal DuelRounds DuelRounds => world.Features.DuelRounds;

        internal PlayerTradeWatch TradeWatch => world.Features.TradeWatch;

        internal Carbon.Abstractions.World.Sinks.WorldSinks Sinks => world.Features.Sinks;

        /// <summary>Sets where quests read the best floor and tier; a world alone asks itself.</summary>
        internal IStoredBests StoredBests
        {
            set => world.Features.QuestBest.Source = value;
        }

        /// <summary>Gets the save started by the latest harvest.</summary>
        internal Task HarvestSave => world.Features.Fields?.Pace?.HarvestSave ?? Task.CompletedTask;

        /// <summary>Gets the last read of a stored tower or rift best that a quest started.</summary>
        internal Task QuestBestRead => world.Features.QuestBest.LastRead;

        /// <summary>Gets the item of every stack on the ground.</summary>
        internal IEnumerable<uint> GroundLootItemIds
        {
            get
            {
                List<uint> ids = [];
                foreach (GroundDrop entry in world.Features.LyingLoot.Entries)
                {
                    ids.Add(entry.Item.ItemId);
                }

                return ids;
            }
        }

        internal WeatherKind CurrentWeather
        {
            get
            {
                lock (world.Gate)
                {
                    return world.Features.Environment.Weather;
                }
            }
        }

        internal WaterRules WaterRules
        {
            get
            {
                lock (world.Gate)
                {
                    return world.Features.ChunkWorld.Water.Rules;
                }
            }
        }
    }

    /// <summary>What the tests of the seasons ask of one world.</summary>
    internal readonly struct SeasonSeam(AuthoritativeWorld world)
    {
        internal ulong KeeperNetworkId => world.Features.FestivalKeeper?.NetworkId ?? 0UL;

        internal Application.World.Seasons.SeasonSwitch Switch => world.Features.Shared.SeasonSwitch;

        internal void TryDropTokenLocked(PlayerState attacker, int attackerStage, in NpcActorProfile meta, ulong monsterNetworkId, Vector2 position) =>
            world.Features.TokenDrop.TryDropLocked(attacker, attackerStage, in meta, monsterNetworkId, position);
    }

    internal static void SetHomeRecallCallback(this AuthoritativeWorld world, Func<ulong, Task<Carbon.Abstractions.World.Travel.WorldTransferOutcome>> callback) =>
        world.Features.JourneyDepartures.SetCallback(departure => callback(departure.ConnectionId));

    internal static bool IsBagFrozen(this AuthoritativeWorld world, ulong connectionId) => world.Features.BagLocks.IsBagFrozen(connectionId);

    internal static bool IsBagLocked(this AuthoritativeWorld world, ulong connectionId) => world.Features.BagLocks.IsBagLocked(connectionId);

    internal static bool IsDueling(this AuthoritativeWorld world, ulong connectionId) =>
        world.Features.Players.TryGetByConnection(connectionId, out PlayerState? state) && state.Bout is not null;

    internal static float DetectionScaleAt(this AuthoritativeWorld world, Vector2 position) => world.Features.Rain.DetectionScaleAt(position);

    internal static void BeginRift(this AuthoritativeWorld world, int zone, RiftGroup group, IReadOnlyList<Guid> arrived) =>
        world.Features.RiftAdmission!.BeginRift(zone, group, arrived);

    internal static bool IsFreeForWar(this AuthoritativeWorld world, ulong connectionId) => world.Features.WarReadiness.IsFreeForWar(connectionId);

    // A player plants with the hand, inside the tick: here the same planting under the world lock, outside a step.
    internal static OpStatus TryPlantSapling(this AuthoritativeWorld world, ulong connectionId, int tileX, int tileY)
    {
        lock (world.Gate)
        {
            return world.Features.Players.TryGetByConnection(connectionId, out PlayerState? state)
                ? world.Features.Saplings.PlantSapling(state, tileX, tileY)
                : OpStatus.Forbidden;
        }
    }

    internal static bool TryReadPartyVitals(this AuthoritativeWorld world, ulong connectionId, out PartyVitalsSnapshot vitals) =>
        world.Features.PartyVitals.TryRead(connectionId, out vitals);

    internal static async Task WaitForTreasureWorkAsync(this AuthoritativeWorld world)
    {
        Task[] work;
        lock (world.Gate)
        {
            work = [.. world.Features.RunningHunts.PendingLoads, .. world.Features.MapStudy.PendingSearches, world.Features.HuntFlush.Started];
        }

        await Task.WhenAll(work).ConfigureAwait(false);
    }

    internal static bool TryGetOxygen(this AuthoritativeWorld world, ulong connectionId, out float oxygenSeconds, out SwimState swimState)
    {
        lock (world.Gate)
        {
            if (world.Features.Players.TryGetByConnection(connectionId, out PlayerState? state))
            {
                oxygenSeconds = world.Features.Oxygen.OxygenOf(state);
                swimState = state.SwimState;
                return true;
            }

            oxygenSeconds = 0f;
            swimState = SwimState.Walking;
            return false;
        }
    }

    /// <summary>A blow on the boss through the same hooks a real hit calls.</summary>
    internal static void LandBlowOnWorldBoss(this AuthoritativeWorld world, ulong connectionId, float damage)
    {
        WorldFeatures parts = world.Features;
        lock (world.Gate)
        {
            if (!parts.Players.TryGetByConnection(connectionId, out PlayerState? state) || !parts.BossFight.Entity.IsValid ||
                !parts.Simulation.TryGetNetworkIdentity(parts.BossFight.Entity, out NetworkIdentity boss))
            {
                return;
            }

            Entity target = parts.BossFight.Entity;
            if (parts.StatusEffects.TryGetBuffer(target, out Carbon.Combat.Statuses.StatusEffectBuffer struck))
            {
                struck.LastBlow = damage;
            }

            HealthComponent hp = parts.Simulation.Entities.GetHealth(target);
            float left = MathF.Max(0f, hp.Current - damage);
            parts.Simulation.Entities.SetHealth(target, new HealthComponent(left, hp.Max));
            parts.Hurters.Note(state, boss.NetworkId);
            parts.HitPay.Pay(state, boss.NetworkId, hp.Current - left, left <= 0f);
            if (left <= 0f)
            {
                parts.Deaths.Die(target);
            }
        }
    }

    /// <summary>A hit through the combat path every swing, shot and skill takes.</summary>
    internal static void StrikeWorldBoss(this AuthoritativeWorld world, ulong connectionId, float damage)
    {
        WorldFeatures parts = world.Features;
        lock (world.Gate)
        {
            if (parts.Players.TryGetByConnection(connectionId, out PlayerState? state))
            {
                parts.CombatHitScratch[0] = parts.BossFight.Entity;
                _ = parts.MonsterDamage.ApplyMonsterHits(
                    state,
                    parts.CombatHitScratch.AsSpan(0, 1),
                    new PlayerBlow(From: parts.Simulation.Entities.GetTransform(parts.BossFight.Entity).Position, Aim: Vector2.UnitX, Damage: damage, IsCritical: false, KnockbackSpeed: 0f, IsWeaponStrike: false));
            }
        }
    }

    /// <summary>Holds or releases the saves of a character, as a guild vault commit does.</summary>
    internal static void HoldSaves(this AuthoritativeWorld world, Guid characterId, bool hold)
    {
        lock (world.Gate)
        {
            if (hold)
            {
                world.Features.SaveHolds.Hold(characterId);
            }
            else
            {
                world.Features.SaveHolds.Release(characterId);
            }
        }
    }

    /// <summary>Places a finished structure owned by a character, without materials.</summary>
    internal static BuildOutcomeCode PlaceOwnedStructure(
        this AuthoritativeWorld world, Guid characterId, int tileX, int tileY, StructureKind type, StructureRotation rotation)
    {
        lock (world.Gate)
        {
            BuildActor actor = new(StructureOwners.OwnerIdOf(characterId), tileX, tileY, byte.MaxValue);
            return world.Features.CreativeBuilding.Place(in actor, tileX, tileY, type, rotation).Code;
        }
    }

    /// <summary>Damages the structure on the tile as a monster does.</summary>
    internal static BuildOutcomeCode DamageStructureFromMonster(this AuthoritativeWorld world, int tileX, int tileY, float damage)
    {
        lock (world.Gate)
        {
            return world.Features.Strikes.ByMonster(tileX, tileY, damage);
        }
    }

    /// <summary>Kills every battle monster through the kill path, as the player of a connection would.</summary>
    internal static void SlayBattleMonsters(this AuthoritativeWorld world, ulong connectionId)
    {
        WorldFeatures parts = world.Features;
        lock (world.Gate)
        {
            if (!parts.Players.TryGetByConnection(connectionId, out PlayerState? player))
            {
                return;
            }

            foreach (DefenceBattle battle in parts.Defence.Battles)
            {
                foreach (Entity monster in battle.Monsters)
                {
                    if (!parts.Simulation.Entities.IsAlive(monster) || !parts.Simulation.TryGetNetworkIdentity(monster, out NetworkIdentity identity))
                    {
                        continue;
                    }

                    parts.Hurters.Note(player, identity.NetworkId);
                    parts.Deaths.Die(monster);
                }
            }
        }
    }
}
