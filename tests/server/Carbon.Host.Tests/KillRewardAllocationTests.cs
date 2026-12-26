// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Physics.Shapes;
using Carbon.Abstractions.Configuration;
using Carbon.Abstractions.World;
using Carbon.AI.Navigation;
using Carbon.AI.Threat;
using Carbon.Application.World;
using Carbon.Combat.Cooldowns;
using Carbon.Combat.Stats;
using Carbon.Combat.Statuses;
using Carbon.Creatures;
using Carbon.Creatures.Components;
using Carbon.Economy;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Serialization;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.Spatial;
using Carbon.Simulation.World;
using Carbon.Testing;
using FluentAssertions;
using Xunit;
using Xunit.Abstractions;

namespace Carbon.Host.Tests;

/// <summary>
/// Audit round 3, ALLOC-13: a player's killing hit runs the kill rewards (<c>OnMonsterKilledLocked</c>: the loot roll,
/// ground loot, experience). The tick guards never kill, and the respawn guard (ADR-044) kills by despawn only, so this
/// guard kills monsters through the real attack path, with the shipped economy, and measures the bytes per kill.
/// </summary>
public sealed class KillRewardAllocationTests(ITestOutputHelper output)
{
    /// <summary>
    /// Ticks between kill rounds. The spawner refills a group of eight by about ten monsters in that time (ADR-118), so
    /// each round finds its victims, and refills, pickups and loot expiry all land inside the rounds.
    /// </summary>
    private const int RoundTicks = 240;

    /// <summary>Hotbar slot of the starter sword.</summary>
    private const byte SwordSlot = 2;

    /// <summary>
    /// Rounds per window (measured, repeat); the warm-up is eight times as long. It grows the loot, entity and replication capacities to the
    /// peak number of stacks on the ground (which drops are random, so a high peak comes late), and tiers up the swing and pickup code.
    /// </summary>
    private const int Rounds = 24;

    private const int WarmupRounds = 8 * Rounds;

    /// <summary>Spare monsters, grid cells and entities in each cell that <see cref="ReachPeaks"/> makes room for.</summary>
    private const int SpareMonsters = 128;

    private const int SpareCells = 512;

    private const int CrowdPerCell = 40;

    /// <summary>Grid ids no entity of the test reaches.</summary>
    private const int FirstSpareId = 1 << 24;

    [Fact]
    public void MonsterKill_SteadyState_AllocatesNothingPerKill()
    {
        string configDir = GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)
            ?? throw new InvalidOperationException("the host ships resources/config next to its binaries");
        // Every player holds the starter sword (hotbar slot 2), so the swing takes the same path from the first round.
        InventoryContainer bag = new(PlayerInventoryLayout.TotalCapacity);
        StarterGameCatalog.GrantStarterLoadout(bag);
        CreatureContent loaded = CreatureContent.LoadDefault();
        CreatureContent creatures = loaded with { Spawning = loaded.Spawning with { PlayerBudget = 8 } };
        using TickAllocationHarness harness = TickAllocationHarness.Create(
            players: 8,
            creatures: creatures,
            // At night from the start, so the warm-up reaches the largest spawn budget (ADR-118).
            overrides: new WorldDebugOverrides { StartHour = 19f },
            economy: GameEconomy.LoadFromDirectory(configDir),
            inventoryBlob: InventoryBinaryCodec.Serialize(bag));
        for (int i = 0; i < 900; i++)
        {
            harness.Step();
        }

        ReachPeaks(harness.World.Simulation);
        Killer killer = new(harness);
        AllocationResult window = AllocationProbe.Measure(Rounds, warmupIterations: WarmupRounds, _ => killer.Round());
        int kills = killer.Kills(from: WarmupRounds, count: Rounds); // the rounds after the warm-up: the first window
        int repeatKills = killer.Kills(from: WarmupRounds + Rounds, count: Rounds);
        output.WriteLine($"{(double)window.Bytes / Math.Max(1, kills):F1} B per kill over {kills} kills, " +
            $"{(double)window.RepeatBytes!.Value / Math.Max(1, repeatKills):F1} over {repeatKills} in the repeat window ({window})");

        kills.Should().BeGreaterThanOrEqualTo(24, "the measured rounds killed monsters through the attack path");
        window.Bytes.Should().Be(0, $"a kill only flags the killer for saving; the flush builds the record (ALLOC-13) ({window})");
        window.RepeatBytes.Should().Be(0, $"warm-up growth is over ({window})");
    }

    /// <summary>
    /// Some objects are made only when a count passes its highest so far: a monster's attachments at a new peak of live
    /// entities (ADR-044 D4), a grid cell's list at a new peak of occupied or crowded cells. That is no cost of a kill,
    /// but where the peak falls moves with the game's balance, so reach peaks above the windows' own before measuring.
    /// </summary>
    private static void ReachPeaks(WorldSimulation simulation)
    {
        EntityRegistry entities = simulation.Entities;
        Entity[] spare = new Entity[SpareMonsters];
        for (int i = 0; i < spare.Length; i++)
        {
            spare[i] = simulation.SpawnEntity(Vector2.Zero);
            _ = entities.GetAttachmentStore<StatSheet>().GetOrAdd(spare[i], static () => new StatSheet());
            _ = entities.GetAttachmentStore<ThreatTable>().GetOrAdd(spare[i], static () => new ThreatTable());
            _ = entities.GetAttachmentStore<PathWaypointBuffer>().GetOrAdd(spare[i], static () => new PathWaypointBuffer());
            _ = entities.GetAttachmentStore<StatusEffectBuffer>().GetOrAdd(spare[i], static () => new StatusEffectBuffer());
            _ = entities.GetAttachmentStore<CooldownTracker>().GetOrAdd(spare[i], static () => new CooldownTracker());
        }

        foreach (Entity entity in spare)
        {
            simulation.DespawnEntity(entity);
        }

        // Cells far from the world, each holding more than a new list's room, then emptied into the grid's pool.
        SpatialHashGrid2D grid = simulation.SpatialGrid;
        for (int i = 0; i < SpareCells * CrowdPerCell; i++)
        {
            Vector2 corner = new((1_000 + (i / CrowdPerCell)) * grid.CellSize, -100_000f);
            _ = grid.Update(FirstSpareId + i, new Aabb2D(corner, corner));
        }

        for (int i = 0; i < SpareCells * CrowdPerCell; i++)
        {
            _ = grid.Remove(FirstSpareId + i);
        }
    }

    /// <summary>
    /// Each round: up to one live monster per player is moved beside it at 1 health, the player attacks it, and the world
    /// ticks on with the players standing still.
    /// </summary>
    private sealed class Killer(TickAllocationHarness harness)
    {
        private readonly int[] _killsByRound = new int[WarmupRounds + (2 * Rounds)];
        private int _round;

        public int Kills(int from, int count)
        {
            int total = 0;
            for (int i = from; i < from + count; i++)
            {
                total += _killsByRound[i];
            }

            return total;
        }

        public void Round()
        {
            AuthoritativeWorld world = harness.World;
            WorldSimulation simulation = world.Simulation;
            ComponentPool<MonsterComponent> monsters = simulation.Entities.GetPool<MonsterComponent>();
            int kills = 0;
            int victimSlot = 0;
            Span<Entity> victims = stackalloc Entity[8];
            Span<ulong> victimIds = stackalloc ulong[8];
            int count = Math.Min(harness.Connections.Count, monsters.EntitySlots.Length);
            for (int i = 0; i < count; i++)
            {
                victims[i] = simulation.Entities.GetEntity(monsters.EntitySlots[i]);
            }

            for (int i = 0; i < count; i++)
            {
                Entity victim = victims[i];
                if (!world.TryGetSessionByConnection(harness.Connections[i], out ConnectedPlayerSession? session) ||
                    !simulation.TryGetEntityByNetworkId(session!.PlayerNetworkId, out Entity player) ||
                    !simulation.TryGetNetworkIdentity(victim, out NetworkIdentity identity))
                {
                    continue;
                }

                Vector2 at = simulation.Entities.GetTransform(player).Position + new Vector2(14f, 0f);
                simulation.Entities.SetTransform(victim, new Transform2D(at));
                HealthComponent health = simulation.Entities.GetHealth(victim);
                simulation.Entities.SetHealth(victim, new HealthComponent(1f, health.Max));
                victimIds[victimSlot++] = identity.NetworkId;
                _ = world.EnqueueAttackInput(harness.Connections[i], identity.NetworkId, at, SwordSlot);
            }

            world.StepFixedTick(); // the swings land on this tick
            for (int i = 0; i < victimSlot; i++)
            {
                if (!simulation.TryGetEntityByNetworkId(victimIds[i], out Entity e) || !simulation.Entities.IsAlive(e))
                {
                    kills++;
                }
            }

            // The players stand still, so chunk streaming (ALLOC-12, its own guard) stays out of the measurement.
            for (int t = 0; t < RoundTicks; t++)
            {
                world.StepFixedTick();
            }

            _killsByRound[_round++] = kills;
        }
    }
}
