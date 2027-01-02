// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Application.World.Combat.Kills;
using Carbon.Application.World;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Arenas;
using Carbon.Application.World.Codex;
using Carbon.Application.World.Commands;
using Carbon.Application.World.Core;
using Carbon.Application.World.Core.Combat;
using Carbon.Application.World.Core.Time;
using Carbon.Application.World.Entropy;
using Carbon.Application.World.Grounds;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Monsters.Stalking;
using Carbon.Application.World.Pets;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Rift.Offers;
using Carbon.Application.World.Treasure.Hunts;
using Carbon.Application.World.WorldBoss;
using Carbon.Contracts.Entities.Death;
using Carbon.Creatures;
using Carbon.Creatures.Definitions;
using Carbon.Creatures.Pets;
using Carbon.Economy.Currency;
using Carbon.Economy.Loot;
using Carbon.Progression.Quests;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;

namespace Carbon.Host.Tests;

/// <summary>
/// The only place that reads the private state of a world by name. A refactor of the world changes the names here and
/// nowhere else in the tests.
/// </summary>
internal static class WorldProbe
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

    public static Dictionary<ulong, NpcActorProfile> Actors(AuthoritativeWorld world) =>
        Parts(world).ActorsByNetworkId;

    public static Lock Gate(AuthoritativeWorld world) => Field<Lock>(world, "_gate");

    public static ArenaMonsters ArenaMonsters(AuthoritativeWorld world) => Parts(world).ArenaMonsters;

    /// <summary>The step that gives the monsters spawned since its last run their identity, gear and worth.</summary>
    public static void BindSpawned(AuthoritativeWorld world) => Parts(world).MonsterBirths.BindSpawned();

    /// <summary>The step that answers what attacks did besides hitting: summons and rallies.</summary>
    public static void ProcessAttackUtilities(AuthoritativeWorld world) => Parts(world).MonsterCries.ProcessAttackUtilities();

    public static MonsterDeath Deaths(AuthoritativeWorld world) => Parts(world).Deaths;

    public static DefenceGrounds DefenceGrounds(AuthoritativeWorld world) => Parts(world).Defence;

    public static WorldBossFight BossFight(AuthoritativeWorld world) => Parts(world).BossFight;

    public static TreasureGuards TreasureGuards(AuthoritativeWorld world) => Parts(world).TreasureGuards;

    public static OutboundTickBuffer Outbound(AuthoritativeWorld world) => Parts(world).Outbound;

    public static CreatureSystems CreatureSystemsOf(AuthoritativeWorld world) => Parts(world).Creatures;

    public static DerivedStats DerivedStatsOf(AuthoritativeWorld world) => Parts(world).DerivedStats;

    public static StalkingStep? Stalking(AuthoritativeWorld world) => Parts(world).Stalking;

    public static PlayerRegistry Players(AuthoritativeWorld world) => Parts(world).Players;

    public static MonsterCatalog Creatures(AuthoritativeWorld world) => Parts(world).CreatureCatalog;

    public static CodexDiscoveries Codex(AuthoritativeWorld world) => Parts(world).Codex;

    public static VillagerSpawner Villagers(AuthoritativeWorld world) => Parts(world).VillagerSpawner;

    public static WorldTickClock Clock(AuthoritativeWorld world) => Parts(world).Clock;

    public static WorldEnvironmentState Environment(AuthoritativeWorld world) => Parts(world).Environment;

    /// <summary>What one blow records for taming, without the blow.</summary>
    public static void NoteTameDamage(AuthoritativeWorld world, PlayerState attacker, ulong monsterNetworkId, float damage)
    {
        if (Actors(world).TryGetValue(monsterNetworkId, out NpcActorProfile meta))
        {
            _ = Parts(world).TameClaims.NoteDamageLocked(attacker, monsterNetworkId, meta, damage);
        }
    }

    public static PetIdentities PetIdentities(AuthoritativeWorld world) => Parts(world).PetIdentities;

    public static bool HasStatus(AuthoritativeWorld world, Entity entity, string key) =>
        Parts(world).StatusEffects.HasActiveKey(entity, key);

    /// <summary>Puts a pet into a state that only play would reach otherwise.</summary>
    public static void SetPet(
        PetRecord pet, byte? level = null, uint? experience = null, float? fullness = null, float? health = null, long? knockedOutUntilMs = null)
    {
        Set(nameof(PetRecord.Level), level);
        Set(nameof(PetRecord.Experience), experience);
        Set(nameof(PetRecord.Fullness), fullness);
        Set(nameof(PetRecord.Health), health);
        Set(nameof(PetRecord.KnockedOutUntilMs), knockedOutUntilMs);

        void Set(string property, object? value)
        {
            if (value is not null)
            {
                typeof(PetRecord).GetProperty(property)!.SetValue(pet, value);
            }
        }
    }

    /// <summary>Whether the table of pet identities still holds <paramref name="networkId"/>.</summary>
    public static bool HoldsPetIdentity(AuthoritativeWorld world, ulong networkId) =>
        Field<Dictionary<ulong, PlayerState>>(PetIdentities(world), "_owners").ContainsKey(networkId);

    public static void OnPlayerDeed(AuthoritativeWorld world, PlayerState state, PlayerDeed deed, uint subject, int count) =>
        PlayerDeeds(world)(state, deed, subject, count);

    /// <summary>The quest book's deed handler as a delegate, for a test that measures what calling it allocates.</summary>
    public static Action<PlayerState, PlayerDeed, uint, int> PlayerDeeds(AuthoritativeWorld world) =>
        Parts(world).QuestGoals.OnPlayerDeedLocked;

    public static void OnAchievementDeed(AuthoritativeWorld world, PlayerState state, AchievementDeed deed, uint subject, uint count) =>
        Parts(world).AchievementRecorder.OnAchievementDeedLocked(state, deed, subject, count);

    public static Func<PlayerState, float> MountSpeed(AuthoritativeWorld world) => Parts(world).Mounts.MountSpeedLocked;

    public static Action RiftOfferStep(WorldDirectory directory) =>
        Field<RiftOfferSteps>(Field<object>(directory, "_arenas"), "_riftOfferSteps").Step;

    public static Action RiftStep(AuthoritativeWorld world)
    {
        WorldStepAction rift = Step(world, "rift");
        WorldStepAction payouts = Step(world, "rift-payouts");
        return () =>
        {
            rift();
            payouts();
        };
    }

    public static Task SaveRiftProgressAsync(AuthoritativeWorld world) =>
        Parts(world).RiftSaves?.SaveAsync(CancellationToken.None) ?? Task.CompletedTask;

    /// <summary>Owner and currency of every stack on the ground.</summary>
    public static List<(Guid Owner, CurrencyKind Currency)> GroundStacks(AuthoritativeWorld world)
    {
        List<(Guid, CurrencyKind)> stacks = [];
        foreach (object entry in Field<IDictionary>(world.LyingLoot, "_byNetworkId").Values)
        {
            Type type = entry.GetType();
            stacks.Add(((Guid)type.GetProperty("OwnerCharacterId")!.GetValue(entry)!, (CurrencyKind)type.GetProperty("Currency")!.GetValue(entry)!));
        }

        return stacks;
    }

    /// <summary>The network id of every stack on the ground.</summary>
    public static List<ulong> GroundStackIds(AuthoritativeWorld world) =>
        [.. Field<IDictionary>(world.LyingLoot, "_byNetworkId").Keys.Cast<ulong>()];

    /// <summary>Every stack on the ground with its network id and place, in the order of the ids.</summary>
    public static List<(ulong Id, GroundDrop Drop, Vector2 At)> LyingStacks(AuthoritativeWorld world) =>
        [.. GroundStackIds(world).Order().Select(id =>
            {
                _ = world.LyingLoot.TryGet(id, out GroundDrop drop);
                _ = world.Simulation.TryGetEntityByNetworkId(id, out Entity body);
                return (id, drop, world.Simulation.Entities.GetTransform(body).Position);
            })];

    /// <summary>The loot table a monster was born with, or <see langword="null"/> for what drops nothing.</summary>
    public static string? LootTableOf(AuthoritativeWorld world, ulong networkId) =>
        Actors(world).TryGetValue(networkId, out NpcActorProfile meta) ? meta.LootTableId : null;

    /// <summary>Takes everything off the ground.</summary>
    public static void ClearGround(AuthoritativeWorld world)
    {
        foreach (ulong id in GroundStackIds(world))
        {
            _ = world.Simulation.TryGetEntityByNetworkId(id, out Entity body);
            world.Simulation.DespawnEntity(body);
            world.LyingLoot.Forget(id);
        }
    }

    /// <summary>The reward of a won defence, dropped for <paramref name="claimant"/>.</summary>
    public static void DropDefenceReward(
        AuthoritativeWorld world, GameplayEntropy entropy, PlayerState claimant, int level, ulong sourceId, Vector2 at) =>
        new LootRig(entropy, Parts(world).Clock, Parts(world).Tables, world.GroundLoot, new BagReplicator(Parts(world).Outbound))
            .Defence.Drop(claimant, level, sourceId, at);

    /// <summary>The world's network ids, to take the next one.</summary>
    public static NetworkIds Ids(AuthoritativeWorld world) => Parts(world).Ids;

    /// <summary>A death by the world's own path, under the world lock as in a tick.</summary>
    public static void Kill(AuthoritativeWorld world, PlayerState victim)
    {
        lock (Gate(world))
        {
            Vector2 at = world.Simulation.Entities.GetTransform(victim.Entity).Position;
            world.Death.KillPlayerLocked(victim, 0UL, at, DeathCause.Unknown);
        }
    }

    /// <summary>A pile of monster gold that anyone may pick up, then the picker's own pickup.</summary>
    public static void DropAndPickUpGold(AuthoritativeWorld world, PlayerState picker, Vector2 at, long amount)
    {
        IDictionary stacks = Field<IDictionary>(world.LyingLoot, "_byNetworkId");
        HashSet<ulong> before = [.. stacks.Keys.Cast<ulong>()];
        world.GroundLoot.SpawnCurrency(at, default, CurrencyKind.Gold, amount, new LootClaim(Guid.Empty, 0UL, 0UL, 3_000UL));
        ulong pile = stacks.Keys.Cast<ulong>().Single(id => !before.Contains(id));
        lock (Gate(world))
        {
            _ = Parts(world).LootPickup.TryPickup(picker, pile, 100f);
        }
    }

    /// <summary>Whether a request waits for the next tick: a commit of the auction house, mail or guild vault, or a fee.</summary>
    public static bool HasWaitingWork(AuthoritativeWorld world) =>
        HasWaiting(Parts(world).Auction) || HasWaiting(Parts(world).Mail) || HasWaiting(Parts(world).GuildVault) ||
        Waiting(Parts(world).Chat, "_feeCharges") > 0 || Parts(world).Commands.Count > 0;

    /// <summary>How many of the three handovers have a step waiting for the tick.</summary>
    public static int HandoversWaiting(AuthoritativeWorld world) =>
        (HasWaiting(Parts(world).Auction) ? 1 : 0) + (HasWaiting(Parts(world).Mail) ? 1 : 0) + (HasWaiting(Parts(world).GuildVault) ? 1 : 0);

    /// <summary>Makes the harvest save, asked while a character's goods are held, throw.</summary>
    public static void BreakHarvestSave(AuthoritativeWorld world)
    {
        object hold = Parts(world).Handovers.Hold;
        Func<Guid, Task> broken = static _ => throw new InvalidOperationException("The harvest save cannot start.");
        hold.GetType().GetFields(BindingFlags.Instance | BindingFlags.NonPublic)
            .Single(f => f.FieldType == typeof(Func<Guid, Task>)).SetValue(hold, broken);
    }

    /// <summary>The simulation systems in the order a tick runs them.</summary>
    public static IEnumerable<ISimulationSystem> Systems(AuthoritativeWorld world) =>
        Field<List<ISimulationSystem>>(world.Simulation, "_systems").OrderBy(s => s.Phase);

    private static bool HasWaiting(object feature)
    {
        object queue = feature.GetType().GetProperty("Commits")!.GetValue(feature)!;
        return Field<WorldCommandQueue>(queue, "_commands").Count > 0 || Field<ICollection>(queue, "_completions").Count > 0;
    }

    // The queues of answers differ in their type arguments only.
    private static int Waiting(object owner, string name)
    {
        object queue = Field<object>(owner, name);
        return (int)queue.GetType().GetProperty("Count")!.GetValue(queue)!;
    }

    /// <summary>The composed parts of a world.</summary>
    internal static WorldFeatures Parts(AuthoritativeWorld world) => Field<WorldFeatures>(world, "_parts");

    private static T Field<T>(object owner, string name) => (T)owner.GetType().GetField(name, Private)!.GetValue(owner)!;

    private static WorldStepAction Step(AuthoritativeWorld world, string name)
    {
        foreach (WorldStep step in world.TickOrder.Locked)
        {
            if (step.Name == name)
            {
                return step.Run;
            }
        }

        throw new ArgumentException($"The tick has no step {name}.", nameof(name));
    }
}
