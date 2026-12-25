// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Application.World;
using Carbon.Application.World.Actions;
using Carbon.Application.World.Combat;
using Carbon.Application.World.Players;
using Carbon.Combat.Cooldowns;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Infrastructure.Persistence.InMemory;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Serialization;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;
using Carbon.Maps.Hydrology;
using Carbon.Maps.Worlds;
using Carbon.Survival.Components;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>
/// Skill and potion cooldowns and the Rested buff survive leaving a world, and nobody rests swimming, sailing or riding.
/// </summary>
public sealed class LeavingAndRestingWorldTests
{
    private const ulong Conn = 11UL;
    private const uint Sword = 3;
    private const uint SailBoat = 404;
    private const uint Horse = 440;
    private const uint Skill = PlayerActionService.SkillAbilityIdBase + 1U;

    [Fact]
    public void Relog_KeepsSkillAndPotionCooldowns_LessTheTimeAway_AndTellsTheClient()
    {
        ManualTime time = new();
        StatusRecordingSink sink = new();
        AuthoritativeWorld world = World(sink, time);
        CharacterRecord character = Character(world, Sword);
        world.TryEnterWorld(Conn, character).Status.Should().Be(OpStatus.Ok);
        StartEvery(world, Hero(world));

        world.LeaveWorld(Conn).Should().BeTrue();
        time.Advance(TimeSpan.FromSeconds(1));
        world.TryEnterWorld(Conn, character).Status.Should().Be(OpStatus.Ok);

        CooldownTracker tracker = Tracker(world, Hero(world));
        ulong now = world.CurrentTick;
        tracker.GetRemainingTicks(Skill, now).Should().Be(270U);
        tracker.GetRemainingTicks(PlayerActionService.ConsumableAbilityId, now).Should().Be(15U);
        tracker.GetRemainingTicks(PlayerActionService.AttackAbilityId, now).Should().Be(0U);
        tracker.GetRemainingTicks(PlayerActionService.ActionLockAbilityId, now).Should().Be(0U);
        tracker.GetRemainingTicks(PlayerActionService.FireworkAbilityId, now).Should().Be(0U);

        for (int i = 0; i < 10; i++)
        {
            world.StepFixedTick();
        }

        sink.LastCooldowns[Conn].Select(c => c.SkillId).Should().BeEquivalentTo([(ushort)1, AbilityInputEncoding.PotionCooldownId]);
    }

    [Fact]
    public async Task ZoneTransfer_KeepsTheCooldowns()
    {
        WorldTemplateCatalog catalog = WorldTemplateCatalog.LoadEmbedded();
        WorldDirectory directory = new(catalog, template => new AuthoritativeWorldDependencies
        {
            RiftStore = new InMemoryRiftStore(),
            WorldId = template.WorldId,
            WorldKind = template.WorldKind,
            GeneratorKind = template.GeneratorKind,
            WorldSeed = template.WorldSeed,
            TileSize = template.TileSize,
            Frequency = template.Frequency,
            TickRate = 30,
            ChunkDeltaStore = Substitute.For<IChunkDeltaStore>(),
            CharacterStore = Substitute.For<ICharacterStore>(),
            OutboundSink = new NullOutboundSink(),
            Time = new ManualTime(),
        });
        directory.TryEnterWorld(Conn, Character(directory.ResolveForConnection(Conn), Sword) with { WorldId = "overworld" })
            .Status.Should().Be(OpStatus.Ok);
        AuthoritativeWorld from = directory.ResolveForConnection(Conn);
        StartEvery(from, Hero(from));

        (await directory.SubmitAdminWorldTransferAsync(Conn, "caverns")).Status.Should().Be(OpStatus.Ok);

        AuthoritativeWorld to = directory.ResolveForConnection(Conn);
        to.Should().NotBeSameAs(from);
        Tracker(to, Hero(to)).GetRemainingTicks(Skill, to.CurrentTick).Should().Be(300U);
    }

    [Fact]
    public void Ledger_ForgetsACharacterOnceEveryCooldownIsOver()
    {
        CooldownLedger ledger = new();
        ManualTime time = new();
        CooldownTracker tracker = new();
        tracker.StartCooldown(Skill, 0UL, 300U);
        ledger.Keep(Guid.NewGuid(), tracker, 0UL, 30, time.GetUtcNow());

        time.Advance(TimeSpan.FromSeconds(9));
        ledger.Keep(Guid.NewGuid(), new CooldownTracker(), 0UL, 30, time.GetUtcNow());
        ledger.Count.Should().Be(1, "one still runs");

        time.Advance(TimeSpan.FromSeconds(1));
        ledger.Keep(Guid.NewGuid(), new CooldownTracker(), 0UL, 30, time.GetUtcNow());
        ledger.Count.Should().Be(0);
    }

    [Theory]
    [InlineData(RestMode.Sleeping, true)]
    [InlineData(RestMode.Sitting, false)]
    public void LeavingWhileResting_SavesRested_OnlyFromSleep(RestMode mode, bool rested)
    {
        AuthoritativeWorld world = World(new NullOutboundSink(), new ManualTime());
        CharacterRecord character = Character(world, Sword);
        world.TryEnterWorld(Conn, character).Status.Should().Be(OpStatus.Ok);
        PlayerState hero = Hero(world);
        ref NeedsComponent needs = ref world.Simulation.Entities.GetComponent<NeedsComponent>(hero.Entity);
        needs.Rest = needs.RestMax;
        hero.RestMode = mode;

        world.LeaveWorld(Conn).Should().BeTrue();

        world.TryGetPendingCharacterSnapshot(character.Id, out CharacterRecord? saved).Should().BeTrue();
        (saved!.StatusEffects ?? string.Empty).Contains("rested", StringComparison.Ordinal).Should().Be(rested);
    }

    [Theory]
    [InlineData(Sword, true, false)]
    [InlineData(SailBoat, true, false)]
    [InlineData(Horse, false, false)]
    [InlineData(Sword, false, true)]
    public void Resting_IsRefusedAndEnded_SwimmingSailingOrRiding(uint held, bool deepWater, bool allowed)
    {
        AuthoritativeWorld world = World(new NullOutboundSink(), new ManualTime());
        // Away from the spawn, where nothing is built over the ground the test lays.
        Vector2 field = new(1200f * 32f, -6000f * 32f);
        world.TryEnterWorld(Conn, Character(world, held) with { PositionX = field.X, PositionY = field.Y }).Status.Should().Be(OpStatus.Ok);
        PlayerState hero = Hero(world);
        hero.IsGodMode = true;
        Vector2 at = world.Simulation.Entities.GetTransform(hero.Entity).Position;
        SetGround(world, at, deepWater ? WaterDepth.BiomeFor(WaterDepthTier.Deep) : BiomeKind.LushPlains);
        world.StepFixedTick();

        world.TrySetResting(Conn, rest: true).Should().Be(allowed ? OpStatus.Ok : OpStatus.Forbidden);

        // A player already resting when it begins is stood up by the next tick.
        hero.RestMode = RestMode.Sitting;
        world.StepFixedTick();
        hero.RestMode.Should().Be(allowed ? RestMode.Sitting : RestMode.None);
    }

    [Fact]
    public void Resting_DropsTheSwingStillWaiting()
    {
        AuthoritativeWorld world = World(new NullOutboundSink(), new ManualTime());
        Vector2 field = new(1200f * 32f, -6000f * 32f);
        world.TryEnterWorld(Conn, Character(world, Sword) with { PositionX = field.X, PositionY = field.Y }).Status.Should().Be(OpStatus.Ok);
        PlayerState hero = Hero(world);
        hero.IsGodMode = true;
        Vector2 at = world.Simulation.Entities.GetTransform(hero.Entity).Position;
        SetGround(world, at, BiomeKind.LushPlains);
        world.StepFixedTick();

        // The first swing starts the cooldown; the second, clicked close to its end, is held.
        _ = world.EnqueueAttackInput(Conn, 0UL, at + new Vector2(30f, 0f), 0);
        for (int tick = 0; tick < 5; tick++)
        {
            world.StepFixedTick();
        }

        _ = world.EnqueueAttackInput(Conn, 0UL, at + new Vector2(30f, 0f), 0);
        world.StepFixedTick();
        hero.HasPendingAttack.Should().BeTrue();

        world.TrySetResting(Conn, rest: true).Should().Be(OpStatus.Ok);
        for (int tick = 0; tick < 30; tick++)
        {
            world.StepFixedTick();
        }

        hero.RestMode.Should().NotBe(RestMode.None);
    }

    private static void SetGround(AuthoritativeWorld world, Vector2 at, BiomeKind biome)
    {
        int tileX = (int)MathF.Floor(at.X / world.TileSize);
        int tileY = (int)MathF.Floor(at.Y / world.TileSize);
        for (int y = tileY - 2; y <= tileY + 2; y++)
        {
            for (int x = tileX - 2; x <= tileX + 2; x++)
            {
                world.Chunks.SetTileAtWorld(x, y, new MapTile(biome, biome == BiomeKind.LushPlains ? 0.5f : 0.1f, 0.5f, 0.5f, false, 0));
            }
        }
    }

    // A ten second skill, the potion wait, and the short waits that end with the visit.
    private static void StartEvery(AuthoritativeWorld world, PlayerState hero)
    {
        CooldownTracker tracker = world.Simulation.Entities.GetAttachmentStore<CooldownTracker>()
            .GetOrAdd(hero.Entity, static () => new CooldownTracker());
        ulong now = world.CurrentTick;
        tracker.StartCooldown(Skill, now, 300U);
        tracker.StartCooldown(PlayerActionService.ConsumableAbilityId, now, 45U);
        tracker.StartCooldown(PlayerActionService.AttackAbilityId, now, 300U);
        tracker.StartCooldown(PlayerActionService.ActionLockAbilityId, now, 300U);
        tracker.StartCooldown(PlayerActionService.FireworkAbilityId, now, 300U);
    }

    private static CooldownTracker Tracker(AuthoritativeWorld world, PlayerState hero)
    {
        world.Simulation.Entities.GetAttachmentStore<CooldownTracker>().TryGet(hero.Entity, out CooldownTracker? tracker).Should().BeTrue();
        return tracker!;
    }

    private static PlayerState Hero(AuthoritativeWorld world)
    {
        world.Players.TryGetByConnection(Conn, out PlayerState? hero).Should().BeTrue();
        return hero!;
    }

    private static AuthoritativeWorld World(Carbon.Abstractions.World.Sinks.IWorldOutboundSink sink, TimeProvider time) => new(new AuthoritativeWorldDependencies
    {
        WorldSeed = 1337UL,
        TileSize = 32f,
        Frequency = 0.0008f,
        TickRate = 30,
        ChunkDeltaStore = Substitute.For<IChunkDeltaStore>(),
        CharacterStore = Substitute.For<ICharacterStore>(),
        OutboundSink = sink,
        Entropy = TestGameplayEntropy.Create(4UL),
        Time = time,
    });

    private static CharacterRecord Character(AuthoritativeWorld world, uint held)
    {
        InventoryContainer bag = new(PlayerInventoryLayout.TotalCapacity);
        bag.SetSlot(0, new ItemSlot(held, 1, InstanceId: 1, Durability: 100f));
        Vector2 spawn = world.DefaultSpawnWorldPosition;
        return new CharacterRecord(
            Guid.NewGuid(), Guid.NewGuid(), "Leaver", 100UL, default, spawn.X, spawn.Y, 100f, 100f, 0,
            InventoryBinaryCodec.Serialize(bag), DateTimeOffset.UnixEpoch, Flags: CharacterTraits.StarterLoadoutGranted);
    }

    private sealed class ManualTime : TimeProvider
    {
        private DateTimeOffset _now = new(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => _now;

        public void Advance(TimeSpan by) => _now += by;
    }
}
