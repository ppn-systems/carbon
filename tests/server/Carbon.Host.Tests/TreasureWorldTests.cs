// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Admin;
using Carbon.AI.Components;
using Carbon.Application.World;
using Carbon.Application.World.Players;
using Carbon.Combat.Statuses;
using Carbon.Contracts.Adventures.Treasure;
using Carbon.Contracts.Common;
using Carbon.Contracts.Common.Characters;
using Carbon.Contracts.Common.Worlds;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Maps.Building;
using Carbon.Contracts.Maps.Environment;
using Carbon.Creatures;
using Carbon.Creatures.Scaling;
using Carbon.Creatures.Spawning;
using Carbon.Economy;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Serialization;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Storage;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;
using Carbon.Maps.Weather;
using Carbon.Progression.Achievements;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>Treasure maps through a real world (ADR-088): use, circle, dig, guards, payment and restart.</summary>
public sealed class TreasureWorldTests
{
    private const ulong Conn = 81UL;
    private const int TickRate = 30;
    private const int DigTicks = 3 * TickRate;
    private static readonly string s_configDir = GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!;

    [Fact]
    public async Task UseMap_ShowsAnOffsetCircleAfterTheStudyTimeAndTakesTheMap()
    {
        Fixture f = new();

        await f.StartHuntAsync().ConfigureAwait(true);

        TreasureHunt hunt = f.Hunt!;
        f.Statuses.Select(s => s.Event).Should().Equal(TreasureEvent.Searching, TreasureEvent.Circle);
        (_, _, byte tier, int centreX, int centreY, ushort radius) = f.Statuses[^1];
        tier.Should().Be(1);
        radius.Should().Be(24);
        (centreX, centreY).Should().Be((hunt.Record.CentreX, hunt.Record.CentreY));
        Vector2.Distance(new Vector2(centreX, centreY), new Vector2(hunt.Record.TileX, hunt.Record.TileY)).Should().BeLessThan(radius);
        Vector2.Distance(new Vector2(hunt.Record.TileX, hunt.Record.TileY), f.SpawnTile).Should().BeInRange(30f, 61f);
        f.Hero.Inventory.CountItem(f.MapId).Should().Be(1, "one of the two maps was used");
    }

    [Fact]
    public void UseMap_OutsideTheOverworld_KeepsTheMapAndStartsNoWait()
    {
        Fixture f = new(worldKind: WorldKind.Dungeon);
        ushort potion = f.PotionId;
        f.Hero.Inventory.SetSlot(1, new ItemSlot(potion, 1));
        f.World.Simulation.Entities.SetHealth(f.Hero.Entity, new HealthComponent(10f, 100f));

        f.UseMap();
        f.Step(1);

        f.Hero.Inventory.CountItem(f.MapId).Should().Be(2);
        f.Statuses.Should().BeEmpty();

        // The potion shares the map's wait: it is drunk at once because the map started none.
        f.UseSlot(1);
        f.Step(1);
        f.Hero.Inventory.CountItem(potion).Should().Be(0);
    }

    [Fact]
    public async Task UseMap_WithAHuntRunning_KeepsTheMapAndTheSameCircle()
    {
        Fixture f = new();
        await f.StartHuntAsync().ConfigureAwait(true);
        TreasureHuntRecord first = f.Hunt!.Record;

        f.UseMap();
        f.Step(3 * TickRate);

        f.Hunt!.Record.Should().BeSameAs(first);
        f.Hero.Inventory.CountItem(f.MapId).Should().Be(1);
        f.Statuses[^1].Should().Be((Conn, TreasureEvent.Circle, 1, first.CentreX, first.CentreY, 24));
    }

    [Fact]
    public async Task Circle_OverManyHunts_IsOffsetByVaryingAmountsAndNeverRerolled()
    {
        Fixture f = new();
        List<float> offsets = [];
        for (int i = 0; i < 6; i++)
        {
            f.GiveMaps(1);
            await f.StartHuntAsync().ConfigureAwait(true);
            TreasureHuntRecord record = f.Hunt!.Record;
            offsets.Add(Vector2.Distance(new Vector2(record.CentreX, record.CentreY), new Vector2(record.TileX, record.TileY)));
            f.World.TryTreasureAction(Conn, WorldAsks.Treasure.GiveUp).Should().Be(OpStatus.Ok);
            f.Step(1);
        }

        offsets.Should().OnlyContain(o => o < 24f);
        offsets.Distinct().Count().Should().BeGreaterThan(3, "a fixed offset length would give the tile away");
        typeof(Carbon.Contracts.Adventures.Treasure.S2C.TreasureChangedEvent).GetProperties()
            .Where(p => p.DeclaringType == typeof(Carbon.Contracts.Adventures.Treasure.S2C.TreasureChangedEvent) && p.Name is not ("StaticOpCode" or "Length"))
            .Select(p => p.Name)
            .Should().BeEquivalentTo("Event", "Tier", "CentreX", "CentreY", "RadiusTiles");
    }

    [Theory]
    [InlineData(30f, TreasureEvent.Far)]
    [InlineData(14f, TreasureEvent.Near)]
    [InlineData(5f, TreasureEvent.VeryNear)]
    [InlineData(1f, TreasureEvent.Guarded)]
    public async Task Dig_AtADistance_AnswersItsBandAfterTheSameTime(float tiles, TreasureEvent expected)
    {
        Fixture f = new();
        await f.StartHuntAsync().ConfigureAwait(true);
        f.StandFromTreasure(tiles);

        f.World.TryTreasureAction(Conn, WorldAsks.Treasure.Dig).Should().Be(OpStatus.Ok);
        f.World.TryTreasureAction(Conn, WorldAsks.Treasure.Dig).Should().Be(OpStatus.Conflict);
        f.Step(DigTicks - 1);
        f.Statuses[^1].Event.Should().Be(TreasureEvent.Digging, "no band answers early");
        f.Step(2);

        f.Statuses[^1].Event.Should().Be(expected);
    }

    [Theory]
    [InlineData("move")]
    [InlineData("damage")]
    [InlineData("death")]
    public async Task Dig_BrokenOff_AnswersNothing(string cause)
    {
        Fixture f = new();
        await f.StartHuntAsync().ConfigureAwait(true);
        f.StandFromTreasure(0f);
        f.World.TryTreasureAction(Conn, WorldAsks.Treasure.Dig).Should().Be(OpStatus.Ok);
        f.Step(10);

        switch (cause)
        {
            case "move":
                f.StandFromTreasure(1f);
                break;
            case "damage":
                f.SetHealth(50f);
                break;
            default:
                f.Hero.IsDead = true;
                break;
        }

        f.Step(DigTicks);

        f.Statuses.Select(s => s.Event).Should().Contain(TreasureEvent.DigCancelled).And.NotContain(TreasureEvent.Guarded);
        f.Hunt!.Guards.Should().BeEmpty();
    }

    [Fact]
    public async Task Guards_WhenRaised_ThinkOnEveryTick()
    {
        Fixture f = new();

        await f.RaiseGuardsAsync().ConfigureAwait(true);
        f.Step(1);

        f.Hunt!.Guards.Select(g => f.World.Simulation.Entities.GetComponent<AiBrainComponent>(g).SlowsWhenUnwatched)
            .Should().NotBeEmpty().And.AllBeEquivalentTo(false);
    }

    [Theory]
    [InlineData(1.5f, 1f)]
    [InlineData(1f, 1f)]
    [InlineData(0.5f, 0.5f)]
    public async Task Lightning_LeavesAGuardOneHealth_SoTheFightIsNotTakenForLeft(float before, float left)
    {
        WeatherRules storm = WeatherRules.LoadFromJson("""
            {
              "version": 1, "periodSeconds": 600, "clearPercent": 100, "rainPercent": 0, "thunderPercent": 0,
              "rainFishingWaitMultiplier": 0.8, "rainMonsterDetectionMultiplier": 0.85,
              "lightningMeanSeconds": 1, "lightningDamageFraction": 0.15, "lightningSpreadTiles": 0
            }
            """);
        Fixture f = new(weather: storm);
        await f.RaiseGuardsAsync().ConfigureAwait(true);
        _ = f.World.Features.Admin.SubmitAdminActionAsync(new WorldAdminRequest(WorldAdminActionKind.SetWeather, Conn, Weather: WeatherKind.Thunder)).AsTask();
        Entity[] guards = [.. f.Hunt!.Guards];
        for (int i = 0; i < 5 * TickRate && f.Sink.LightningWarnings.Count == 0; i++)
        {
            f.SetHealth(100f);
            f.Step(1);
        }

        (ulong _, float x, float y, ulong _) = f.Sink.LightningWarnings[0];
        float max = f.World.Simulation.Entities.GetHealth(guards[0]).Max;
        f.World.Simulation.Entities.SetHealth(guards[0], new HealthComponent(before, max));
        for (int i = 0; i < 45; i++)
        {
            // Held in the ring: a guard walks.
            ref Transform2D transform = ref f.World.Simulation.Entities.GetTransform(guards[0]);
            transform = transform with { Position = new Vector2(x, y) };
            f.SetHealth(100f);
            f.Step(1);
        }

        f.World.Simulation.Entities.IsAlive(guards[0]).Should().BeTrue();
        f.World.Simulation.Entities.GetHealth(guards[0]).Current.Should().Be(left);
        f.Hunt!.Guards.Should().BeEquivalentTo(guards);
    }

    [Theory]
    [InlineData("death")]
    [InlineData("away")]
    public async Task Guards_WhenTheDiggerDiesOrStaysAway_VanishAndComeBackOnTheNextDig(string cause)
    {
        Fixture f = new(guardAwaySeconds: 2);
        await f.RaiseGuardsAsync().ConfigureAwait(true);
        Entity[] first = [.. f.Hunt!.Guards];
        first.Length.Should().BeInRange(2, 4);

        if (cause == "death")
        {
            f.Hero.IsDead = true;
            f.Step(2);
        }
        else
        {
            f.StandFromTreasure(45f);
            f.Step((2 * TickRate) - 1);
            f.Hunt!.Guards.Should().NotBeEmpty("two seconds have not passed");
            f.Step(3);
        }

        f.Statuses[^1].Event.Should().Be(TreasureEvent.GuardsGone);
        f.Hunt!.Guards.Should().BeEmpty();
        first.Should().OnlyContain(g => !f.World.Simulation.Entities.IsAlive(g));
        f.GroundLootCount.Should().Be(0);
    }

    [Fact]
    public async Task KillingAGuard_PaysNoGoldItemsExperienceOrProgress()
    {
        Fixture f = new();
        await f.RaiseGuardsAsync().ConfigureAwait(true);
        ulong power = f.Hero.Power;

        f.KillByHand(f.Hunt!.Guards[0]);

        f.GroundLootCount.Should().Be(0);
        f.Hero.Power.Should().Be(power);
        f.Hero.Wallet.Gold.Should().Be(0);
    }

    [Fact]
    public async Task GuardsBledToDeathByNobody_AreBeaten_AndTheHuntIsWon()
    {
        Fixture f = new();
        await f.RaiseGuardsAsync().ConfigureAwait(true);
        f.BleedGuardsToDeath();

        f.Step(1);
        await f.World.FlushDirtyPersistenceAsync().ConfigureAwait(true);
        f.Step(2);
        f.Hunt.Should().BeNull();
        f.Statuses.Count(s => s.Event == TreasureEvent.Found).Should().Be(1);
    }

    [Fact]
    public async Task WaitForTreasureWork_AfterAWin_EndsOnlyWhenTheHuntIsDeleted()
    {
        using FlakyStore store = new();
        Fixture f = new(store: store.Store);
        await f.RaiseGuardsAsync().ConfigureAwait(true);
        await f.World.FlushDirtyPersistenceAsync().ConfigureAwait(true);
        TaskCompletionSource delete = new(TaskCreationOptions.RunContinuationsAsynchronously);
        store.HoldDeletes = delete.Task;
        foreach (Entity guard in f.Hunt!.Guards.ToArray())
        {
            f.KillByHand(guard);
        }

        f.Step(1);
        Task work = f.World.WaitForTreasureWorkAsync();

        work.IsCompleted.Should().BeFalse("the flush of the win is still deleting the hunt");
        delete.SetResult();
        await work.ConfigureAwait(true);
        (await store.LoadAsync(f.CharacterId).ConfigureAwait(true)).Should().BeNull();
    }

    [Fact]
    public async Task KillingEveryGuard_DropsTheTreasureOnceAndEndsTheHunt()
    {
        Fixture f = new();
        AchievementProbe achievements = new();
        f.World.Shared.Achievements.Set(achievements.Ledger);
        await f.RaiseGuardsAsync().ConfigureAwait(true);

        await f.WinAsync().ConfigureAwait(true);

        f.Hunt.Should().BeNull();
        f.Statuses.Count(s => s.Event == TreasureEvent.Found).Should().Be(1);
        int dropped = f.GroundLootCount + (f.Hero.Wallet.Gold > 0 ? 1 : 0);
        dropped.Should().BeGreaterThan(0);
        (await f.Store.LoadAsync(f.CharacterId).ConfigureAwait(true)).Should().BeNull();
        f.Step(2 * DigTicks);
        f.Statuses.Count(s => s.Event == TreasureEvent.Found).Should().Be(1);
        (await achievements.CountAsync(f.CharacterId, AchievementCounter.Treasures).ConfigureAwait(true)).Should().Be(1U);
    }

    [Theory]
    [InlineData("sign out")]
    [InlineData("journey")]
    public async Task Leaving_WithAWonHuntThatATradeHeldBack_DropsTheTreasureOnce(string way)
    {
        Fixture f = new();
        AchievementProbe achievements = new();
        f.World.Shared.Achievements.Set(achievements.Ledger);
        _ = f.EnterPartner();
        await f.RaiseGuardsAsync().ConfigureAwait(true);
        await f.OpenTradeAsync().ConfigureAwait(true);
        f.BleedGuardsToDeath();
        f.Step(2);
        await f.World.FlushDirtyPersistenceAsync().ConfigureAwait(true);
        f.Step(2);
        f.GroundLootCount.Should().Be(0, "the win waits for the bag while the hunter stays");

        CharacterRecord saved = f.Leave(way);
        await f.World.FlushDirtyPersistenceAsync().ConfigureAwait(true);
        f.Step(2);

        int dropped = f.GroundLootCount;
        dropped.Should().BeGreaterThan(0);
        (await f.Store.LoadAsync(f.CharacterId).ConfigureAwait(true)).Should().BeNull();

        await f.EnterAsync(saved).ConfigureAwait(true);
        await f.World.FlushDirtyPersistenceAsync().ConfigureAwait(true);
        f.Step(2);
        f.Hunt.Should().BeNull();
        f.GroundLootCount.Should().Be(dropped);
        (await achievements.CountAsync(f.CharacterId, AchievementCounter.Treasures).ConfigureAwait(true)).Should().Be(1U);
    }

    [Fact]
    public async Task Leaving_WithAWonHuntAndAStoreThatFailsFirst_PaysOnceWhenItWorks()
    {
        using FlakyStore store = new();
        Fixture f = new(store: store.Store);
        _ = f.EnterPartner();
        await f.RaiseGuardsAsync().ConfigureAwait(true);
        await f.OpenTradeAsync().ConfigureAwait(true);
        f.BleedGuardsToDeath();
        await f.World.FlushDirtyPersistenceAsync().ConfigureAwait(true);
        store.FailDeletes = true;

        _ = f.Leave("sign out");
        Func<Task> flush = () => f.World.FlushDirtyPersistenceAsync();
        await flush.Should().ThrowAsync<IOException>().ConfigureAwait(true);
        f.Step(5);
        f.GroundLootCount.Should().Be(0);

        store.FailDeletes = false;
        await f.World.FlushDirtyPersistenceAsync().ConfigureAwait(true);
        f.Step(2);
        int dropped = f.GroundLootCount;
        dropped.Should().BeGreaterThan(0);
        await f.World.FlushDirtyPersistenceAsync().ConfigureAwait(true);
        f.Step(2);
        f.GroundLootCount.Should().Be(dropped);
    }

    [Fact]
    public async Task Leaving_WithAGuardStillAlive_PaysNothingAndKeepsTheHunt()
    {
        Fixture f = new();
        await f.RaiseGuardsAsync().ConfigureAwait(true);
        foreach (Entity guard in f.Hunt!.Guards.Skip(1).ToArray())
        {
            f.KillByHand(guard);
        }

        TreasureHuntRecord record = f.Hunt!.Record;
        _ = f.Leave("sign out");
        await f.World.FlushDirtyPersistenceAsync().ConfigureAwait(true);
        f.Step(2);

        f.GroundLootCount.Should().Be(0);
        (await f.Store.LoadAsync(f.CharacterId).ConfigureAwait(true)).Should().Be(record);
    }

    [Fact]
    public async Task Hunt_AfterARelogAndARestart_ShowsTheSameCircle()
    {
        Fixture f = new();
        await f.StartHuntAsync().ConfigureAwait(true);
        TreasureHuntRecord record = f.Hunt!.Record;
        CharacterRecord saved = f.Saved();

        // Relog before any flush: the pending row answers.
        f.World.LeaveWorld(Conn).Should().BeTrue();
        await f.EnterAsync(saved).ConfigureAwait(true);
        f.Hunt!.Record.Should().Be(record);

        await f.World.FlushDirtyPersistenceAsync().ConfigureAwait(true);
        Fixture restarted = new(store: f.Store, character: saved);
        await restarted.World.WaitForTreasureWorkAsync().ConfigureAwait(true);
        restarted.Step(1);

        restarted.Hunt!.Record.Should().Be(record);
        restarted.Statuses[^1].Should().Be((Conn, TreasureEvent.Circle, 1, record.CentreX, record.CentreY, 24));
    }

    [Fact]
    public async Task Win_WhenTheServerStopsBeforeTheHuntIsDeleted_PaysOnceAfterTheRestart()
    {
        using FlakyStore store = new();
        Fixture f = new(store: store.Store);
        await f.RaiseGuardsAsync().ConfigureAwait(true);
        await f.World.FlushDirtyPersistenceAsync().ConfigureAwait(true);
        CharacterRecord saved = f.Saved();
        store.FailDeletes = true;

        Func<Task> win = f.WinAsync;
        await win.Should().ThrowAsync<IOException>().ConfigureAwait(true);
        f.Step(5);
        f.GroundLootCount.Should().Be(0, "nothing drops while the row still exists");

        // The disk as the stopped server left it. A copy, because the first world's flush may still run in this process.
        TreasureHuntStore disk = TestWorld.EphemeralDatabase.TreasureHunts;
        await disk.UpsertAsync((await store.LoadAsync(f.CharacterId).ConfigureAwait(true))!).ConfigureAwait(true);
        Fixture restarted = new(store: disk, character: saved);
        await restarted.World.WaitForTreasureWorkAsync().ConfigureAwait(true);
        await restarted.RaiseGuardsAsync(startHunt: false).ConfigureAwait(true);
        await restarted.WinAsync().ConfigureAwait(true);

        restarted.Statuses.Count(s => s.Event == TreasureEvent.Found).Should().Be(1);
        (await disk.LoadAsync(restarted.CharacterId).ConfigureAwait(true)).Should().BeNull();
    }

    [Fact]
    public async Task Leaving_WithAWonHuntAfterTheLastTick_KeepsTheHuntForTheNextStart()
    {
        Fixture f = new();
        _ = f.EnterPartner();
        await f.RaiseGuardsAsync().ConfigureAwait(true);
        await f.OpenTradeAsync().ConfigureAwait(true);
        f.BleedGuardsToDeath();
        f.Step(2);

        f.World.FailPendingCommands(); // the server stops: no tick is left to drop a treasure
        CharacterRecord saved = f.Leave("sign out");
        await f.World.FlushDirtyPersistenceAsync().ConfigureAwait(true);
        Fixture restarted = new(store: f.Store, character: saved);
        await restarted.World.WaitForTreasureWorkAsync().ConfigureAwait(true);
        restarted.Step(1);

        restarted.Hunt.Should().NotBeNull("nothing was paid, so the row stays");
    }

    [Fact]
    public async Task Hunt_ResumedWhileItsGuardsStand_ShowsThemNotTheCircle()
    {
        Fixture f = new();
        await f.RaiseGuardsAsync().ConfigureAwait(true);

        f.UseMap();
        f.Statuses[^1].Event.Should().Be(TreasureEvent.Guarded);
        // The line drops in a fight: the body lingers with its guards, and the same character comes back to it.
        CharacterRecord entered = f.Saved();
        f.Hero.LastCombatDamageTick = f.World.CurrentTick;
        f.World.LeaveWorld(Conn).Should().BeTrue();
        f.Statuses.Clear();
        f.World.TryEnterWorld(Conn, entered).Status.Should().Be(OpStatus.Ok);
        f.World.RefreshPlayerVisibility(Conn);
        f.Step(1);

        f.Statuses.Should().ContainSingle().Which.Event.Should().Be(TreasureEvent.Guarded);
    }

    [Theory]
    [InlineData(MonsterRank.Elite, true)]
    [InlineData(MonsterRank.Boss, true)]
    [InlineData(MonsterRank.Veteran, false)]
    public void Kill_AnEliteOrBoss_DropsTheMapOfItsStage(MonsterRank rank, bool drops)
    {
        Fixture f = new(certainMaps: true);
        Entity monster = f.SpawnMonster(rank);

        f.KillByHand(monster);

        f.GroundItemIds().Where(id => id == f.MapId).Should().HaveCount(drops ? 1 : 0);
    }

    [Fact]
    public void CryptChest_WhenSeeded_CanHoldAMap()
    {
        Fixture f = new(certainMaps: true);
        int x = (int)f.SpawnTile.X + 3;
        int y = (int)f.SpawnTile.Y;
        f.World.Chunks.LayTile(x, y, new MapTile(BiomeKind.LushPlains, 0.4f, 0.5f, 0.5f, IsSolid: false, Variant: 0));

        f.World.CryptFill.SeedLocked(x, y);

        f.World.Chunks.TryGetDelta(Chunk2D.ToChunkCoord(x), Chunk2D.ToChunkCoord(y), out ChunkDelta? delta).Should().BeTrue();
        delta!.Contents.TryGetChest(Chunk2D.ToLocalCoord(x), Chunk2D.ToLocalCoord(y), out ChestState? chest).Should().BeTrue();
        Enumerable.Range(0, ChestState.SlotCount).Select(i => (uint)chest!.GetSlot(i).ItemId).Should().Contain(f.MapId);
    }

    [Fact]
    public async Task UseMap_WhereAPlayerBuiltOnTheSpotItWouldChoose_ChoosesAnother()
    {
        Fixture first = new();
        await first.StartHuntAsync().ConfigureAwait(true);
        TreasureHuntRecord open = first.Hunt!.Record;

        // The same entropy and the same ticks, so the same choice would be made.
        Fixture second = new();
        second.World.Chunks.Buildings.ForcePlaceStructure(open.TileX, open.TileY, StructureKind.WoodWall);
        await second.StartHuntAsync().ConfigureAwait(true);

        TreasureHuntRecord built = second.Hunt!.Record;
        Math.Max(Math.Abs(built.TileX - open.TileX), Math.Abs(built.TileY - open.TileY)).Should().BeGreaterThan(8);
    }

    [Theory]
    [InlineData(StructureKind.Campfire)]
    [InlineData(StructureKind.WoodWall)]
    public async Task Guards_WhenTheTreasureIsSurroundedByWhatPlayersBuild_StillRiseAndMustBeFought(StructureKind kind)
    {
        Fixture f = new();
        await f.StartHuntAsync().ConfigureAwait(true);
        TreasureHuntRecord record = f.Hunt!.Record;
        for (int dy = -12; dy <= 12; dy++)
        {
            for (int dx = -12; dx <= 12; dx++)
            {
                if (dx != 0 || dy != 0)
                {
                    f.World.Chunks.Buildings.ForcePlaceStructure(record.TileX + dx, record.TileY + dy, kind);
                }
            }
        }

        await f.RaiseGuardsAsync(startHunt: false).ConfigureAwait(true);
        f.Step(20);

        f.Hunt!.Guards.Count.Should().BeInRange(2, 4);
        f.Statuses.Should().NotContain(s => s.Event == TreasureEvent.Found);
        f.GroundLootCount.Should().Be(0);
    }

    [Fact]
    public async Task Guards_WhereNoGroundAroundTakesThem_RiseOnTheTreasure()
    {
        Fixture f = new();
        await f.StartHuntAsync().ConfigureAwait(true);
        TreasureHuntRecord record = f.Hunt!.Record;
        for (int dy = -12; dy <= 12; dy++)
        {
            for (int dx = -12; dx <= 12; dx++)
            {
                if (dx != 0 || dy != 0)
                {
                    f.World.Chunks.LayTile(
                        record.TileX + dx,
                        record.TileY + dy,
                        new MapTile(BiomeKind.LushPlains, 0.4f, 0.5f, 0.5f, IsSolid: true, Variant: 0));
                }
            }
        }

        await f.RaiseGuardsAsync(startHunt: false).ConfigureAwait(true);
        f.Step(5);

        f.Hunt!.Guards.Should().HaveCount(2);
        f.Statuses.Should().NotContain(s => s.Event == TreasureEvent.Found);
    }

    [Fact]
    public async Task UseMapAndDig_WhileAVaultCommitHoldsThePlayer_DoNothing()
    {
        Fixture f = new();
        f.World.SaveHolds.Hold(f.CharacterId);
        f.UseMap();
        f.Step(120);
        f.Hunt.Should().BeNull();
        f.Hero.Inventory.GetSlot(0).Quantity.Should().Be(2);

        f.World.SaveHolds.Release(f.CharacterId);
        await f.StartHuntAsync().ConfigureAwait(true);
        f.StandFromTreasure(0f);
        f.World.SaveHolds.Hold(f.CharacterId);
        f.World.TryTreasureAction(Conn, WorldAsks.Treasure.Dig).Should().Be(OpStatus.Conflict);

        f.World.SaveHolds.Release(f.CharacterId);
        f.World.TryTreasureAction(Conn, WorldAsks.Treasure.Dig).Should().Be(OpStatus.Ok);
        f.World.SaveHolds.Hold(f.CharacterId);
        f.Step(DigTicks + 1);

        f.Statuses[^1].Event.Should().Be(TreasureEvent.DigCancelled);
        f.Hunt!.Guards.Should().BeEmpty();
    }

    [Fact]
    public async Task KillingEveryGuard_WhileAVaultCommitHoldsThePlayer_PaysOnlyAfterIt()
    {
        Fixture f = new();
        await f.RaiseGuardsAsync().ConfigureAwait(true);
        f.World.SaveHolds.Hold(f.CharacterId);
        foreach (Entity guard in f.Hunt!.Guards.ToArray())
        {
            f.KillByHand(guard);
        }

        f.Step(1);
        await f.World.FlushDirtyPersistenceAsync().ConfigureAwait(true);
        f.Step(5);
        f.GroundLootCount.Should().Be(0);
        f.Statuses.Should().NotContain(s => s.Event == TreasureEvent.Found);

        f.World.SaveHolds.Release(f.CharacterId);
        f.Step(1);
        await f.World.FlushDirtyPersistenceAsync().ConfigureAwait(true);
        f.Step(2);
        f.Statuses.Should().ContainSingle(s => s.Event == TreasureEvent.Found);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Flush_WhenTheHuntIsNotSaved_HoldsBackTheBagUntilItIs(bool traded)
    {
        using FlakyStore store = new();
        List<Guid> saved = [];
        store.Database.Characters.AfterSaveBatchHook = batch =>
            saved.AddRange(batch.Select(c => c.Id));
        store.Database.WorldRows.AfterCommitHook = commit =>
            saved.AddRange(commit.Characters.Select(c => c.Id));
        Fixture f = new(store: store.Store, characters: store.Database.Characters);
        Guid partner = f.EnterPartner();
        await f.StartHuntAsync().ConfigureAwait(true);
        if (traded)
        {
            f.World.Exchanges.MarkTraded(f.CharacterId);
        }

        store.FailUpserts = true;
        saved.Clear();
        for (int i = 0; i < 2; i++)
        {
            f.Partner(partner).MarkDirty(inventoryChanged: true);
            Func<Task> flush = () => f.World.FlushDirtyPersistenceAsync();
            await flush.Should().ThrowAsync<Exception>().ConfigureAwait(true);
        }

        saved.Should().NotContain(f.CharacterId);
        saved.Contains(partner).Should().Be(!traded, "a trade is never saved on one side only");

        store.FailUpserts = false;
        await f.World.FlushDirtyPersistenceAsync().ConfigureAwait(true);
        saved.Should().Contain(f.CharacterId).And.Contain(partner);
    }

    [Fact]
    public async Task UseMap_WhileTheLoadOfThisVisitIsStillRunning_WaitsThoughTheLoadOfTheLastVisitEnded()
    {
        using GatedStore store = new();
        Fixture f = new(store: store.Store);
        CharacterRecord entered = f.Saved();
        TaskCompletionSource<TreasureHuntRecord?> lastVisit = store.Loads[^1];
        f.World.LeaveWorld(Conn).Should().BeTrue();
        f.World.TryGetPendingCharacterSnapshot(entered.Id, out CharacterRecord? saved).Should().BeTrue();
        f.World.TryEnterWorld(Conn, saved!).Status.Should().Be(OpStatus.Ok);
        f.World.RefreshPlayerVisibility(Conn);
        f.World.StepFixedTick();

        // Completed from the pool, so what waits for the row runs before this returns.
        await Task.Run(() => lastVisit.SetResult(null)).ConfigureAwait(true);
        f.UseMap();

        f.Statuses.Should().BeEmpty("the hunt of this visit was not read yet");
        f.Hero.Inventory.GetSlot(0).Quantity.Should().Be(2);
    }

    [Fact]
    public async Task HuntCircle_OfAReturningPlayer_WaitsUntilTheClientIsInItsWorld_AndComesOnce()
    {
        Fixture f = new();
        await f.StartHuntAsync().ConfigureAwait(true);
        await f.World.FlushDirtyPersistenceAsync().ConfigureAwait(true);
        CharacterRecord entered = f.Saved();
        f.World.LeaveWorld(Conn).Should().BeTrue();
        f.World.TryGetPendingCharacterSnapshot(entered.Id, out CharacterRecord? saved).Should().BeTrue();
        f.Statuses.Clear();

        f.World.TryEnterWorld(Conn, saved!).Status.Should().Be(OpStatus.Ok);
        await f.World.WaitForTreasureWorkAsync().ConfigureAwait(true);
        f.Step(10); // the entry is still on its way: a save, or a reply not written yet
        f.Statuses.Should().BeEmpty();

        f.World.RefreshPlayerVisibility(Conn);
        f.Step(10);

        f.Statuses.Should().ContainSingle().Which.Event.Should().Be(TreasureEvent.Circle);
    }

    private sealed class GatedStore : IDisposable
    {
        private readonly CarbonDatabase _db = CarbonDatabase.CreateInMemory();

        public GatedStore()
        {
            _db.AsyncReadGate = async ct =>
            {
                TaskCompletionSource<TreasureHuntRecord?> load = new(TaskCreationOptions.RunContinuationsAsynchronously);
                this.Loads.Add(load);
                _ = await load.Task.WaitAsync(ct).ConfigureAwait(false);
            };
        }

        public CarbonDatabase Database => _db;

        public TreasureHuntStore Store => _db.TreasureHunts;

        public List<TaskCompletionSource<TreasureHuntRecord?>> Loads { get; } = [];

        public void Dispose() => _db.Dispose();
    }

    private sealed class FlakyStore : IDisposable
    {
        private readonly CarbonDatabase _db = CarbonDatabase.CreateInMemory();

        public FlakyStore()
        {
            _db.BeforeWriteHook = (_, op) =>
            {
                if (this.FailDeletes && op == "DELETE")
                {
                    throw new IOException("disk gone");
                }

                if (this.FailUpserts && op == "UPSERT")
                {
                    throw new IOException("disk gone");
                }
            };
            _db.AsyncWriteGate = async (_, op, ct) =>
            {
                if (op == "DELETE")
                {
                    await this.HoldDeletes.WaitAsync(ct).ConfigureAwait(false);
                }
            };
        }

        public CarbonDatabase Database => _db;

        public TreasureHuntStore Store => _db.TreasureHunts;

        public bool FailDeletes { get; set; }

        public bool FailUpserts { get; set; }

        public Task HoldDeletes { get; set; } = Task.CompletedTask;

        public Task<TreasureHuntRecord?> LoadAsync(Guid characterId, CancellationToken ct = default) => _db.TreasureHunts.LoadAsync(characterId, ct);

        public void Dispose() => _db.Dispose();
    }

    private sealed class Fixture
    {
        public Fixture(TreasureHuntStore? store = null, CharacterRecord? character = null, int guardAwaySeconds = 300, bool certainMaps = false, CharacterStore? characters = null, WeatherRules? weather = null, WorldKind worldKind = WorldKind.Overworld)
        {
            static string Read(string file) => File.ReadAllText(Path.Combine(s_configDir, file));

            // Short distances keep the walk inside what a test can stream.
            string treasure = Read("treasure.json")
                .Replace("\"minDistanceTiles\": 300", "\"minDistanceTiles\": 30", StringComparison.Ordinal)
                .Replace("\"maxDistanceTiles\": 1200", "\"maxDistanceTiles\": 60", StringComparison.Ordinal)
                .Replace("\"guardAwaySeconds\": 300", $"\"guardAwaySeconds\": {guardAwaySeconds}", StringComparison.Ordinal);
            if (certainMaps)
            {
                treasure = treasure
                    .Replace("\"eliteMapChance\": 0.035", "\"eliteMapChance\": 1", StringComparison.Ordinal)
                    .Replace("\"bossMapChance\": 0.25", "\"bossMapChance\": 1", StringComparison.Ordinal)
                    .Replace("\"cryptChestMapChance\": 0.12", "\"cryptChestMapChance\": 1", StringComparison.Ordinal);
            }

            GameEconomy economy = GameEconomy.Load(ShippedDocuments.With(("treasure.json", treasure)));
            CreatureContent creatures = TestCreatures.WithoutWanderers(); // only guards: a wandering monster must not break a dig
            _creatures = creatures;
            this.Store = store ?? TestWorld.EphemeralDatabase.TreasureHunts;
            this.MapId = economy.ItemRules.ItemCatalog.ResolveId("old_treasure_map");
            this.PotionId = (ushort)economy.ItemRules.ItemCatalog.ResolveId("small_health_potion");
            this.Sink = new RecordingOutboundSink();
            this.World = TestWorld.Create(this.Sink, d => d with
            {
                WorldKind = worldKind,
                TickRate = TickRate,
                CharacterStore = characters ?? TestWorld.EphemeralDatabase.Characters,
                WorldRows = TestWorld.EphemeralDatabase.WorldRows,
                Economy = economy,
                Creatures = creatures,
                TreasureStore = this.Store,
                Weather = weather,
                Entropy = TestGameplayEntropy.Create(88UL),
            });

            if (character is null)
            {
                InventoryContainer bag = new(PlayerInventoryLayout.TotalCapacity);
                bag.SetSlot(0, new ItemSlot(this.MapId, 2));
                Vector2 spawn = this.World.DefaultSpawnWorldPosition;
                character = new CharacterRecord(
                    Guid.NewGuid(),
                    Guid.NewGuid(),
                    "Digger",
                    Power: 100UL,
                    Look: default,
                    PositionX: spawn.X,
                    PositionY: spawn.Y,
                    CurrentHealth: 100f,
                    MaxHealth: 100f,
                    SelectedHotbarSlot: 0,
                    InventoryBlob: InventoryBinaryCodec.Serialize(bag),
                    UpdatedAtUtc: ManualClock.DefaultStart,
                    Flags: CharacterTraits.StarterLoadoutGranted);
            }

            this.CharacterId = character.Id;
            this.World.TryEnterWorld(Conn, character).Status.Should().Be(OpStatus.Ok);
            this.World.RefreshPlayerVisibility(Conn); // As the sign-in handler does.
            this.World.StepFixedTick();
        }

        public AuthoritativeWorld World { get; }

        public Entity SpawnMonster(MonsterRank rank)
        {
            Vector2 at = this.World.Simulation.Entities.GetTransform(this.Hero.Entity).Position + new Vector2(24f, 0f);
            ScaledMonsterStats stats = new MonsterScaling(_creatures.Spawning).Compute(0f, false, _creatures.Catalog.GetDefinition(0));
            Entity monster = MonsterFactory.Spawn(this.World.Simulation, _creatures.Catalog,
                new MonsterBirth(0, at, stats, _creatures.Spawning.MonsterLayer, _creatures.Spawning.TargetLayerMask) { Rank = rank });
            this.Step(1);
            return monster;
        }

        public Guid EnterPartner()
        {
            Vector2 spawn = this.World.DefaultSpawnWorldPosition;
            CharacterRecord partner = new(
                Guid.NewGuid(), Guid.NewGuid(), "Partner", Power: 100UL, Look: default, PositionX: spawn.X, PositionY: spawn.Y,
                CurrentHealth: 100f, MaxHealth: 100f, SelectedHotbarSlot: 0,
                InventoryBlob: InventoryBinaryCodec.Serialize(new InventoryContainer(PlayerInventoryLayout.TotalCapacity)),
                UpdatedAtUtc: ManualClock.DefaultStart, Flags: CharacterTraits.StarterLoadoutGranted);
            this.World.TryEnterWorld(Conn + 1UL, partner).Status.Should().Be(OpStatus.Ok);
            this.World.StepFixedTick();
            return partner.Id;
        }

        public PlayerState Partner(Guid id)
        {
            this.World.Players.TryGetByConnection(Conn + 1UL, out PlayerState? state).Should().BeTrue();
            state!.SourceCharacter.Id.Should().Be(id);
            return state;
        }

        public IEnumerable<uint> GroundItemIds() => this.World.GroundLootItemIds;

        private readonly CreatureContent _creatures;

        public RecordingOutboundSink Sink { get; }

        public TreasureHuntStore Store { get; }

        public uint MapId { get; }

        public Guid CharacterId { get; }

        public List<(ulong ConnectionId, TreasureEvent Event, byte Tier, int CentreX, int CentreY, ushort Radius)> Statuses => this.Sink.TreasureStatuses;

        public TreasureHunt? Hunt => this.World.Hunts.Find(this.CharacterId);

        public PlayerState Hero
        {
            get
            {
                this.World.Players.TryGetByConnection(Conn, out PlayerState? state).Should().BeTrue();
                return state!;
            }
        }

        public Vector2 SpawnTile => this.World.DefaultSpawnWorldPosition / 32f;

        public int GroundLootCount => this.World.LyingLoot.Count;

        public void Step(int ticks)
        {
            for (int i = 0; i < ticks; i++)
            {
                this.World.StepFixedTick();
            }
        }

        public void GiveMaps(int count) => this.Hero.Inventory.SetSlot(0, new ItemSlot(this.MapId, (ushort)count));

        public ushort PotionId { get; }

        public void UseSlot(byte slot)
        {
            Vector2 position = this.World.Simulation.Entities.GetTransform(this.Hero.Entity).Position;
            this.World.EnqueueAttackInput(Conn, 0UL, position + new Vector2(10f, 0f), slot).Should().Be(OpStatus.Ok);
        }

        public void UseMap()
        {
            Vector2 position = this.World.Simulation.Entities.GetTransform(this.Hero.Entity).Position;
            this.World.EnqueueAttackInput(Conn, 0UL, position + new Vector2(10f, 0f), 0).Should().Be(OpStatus.Ok);
            this.Step(1);
        }

        public async Task StartHuntAsync()
        {
            this.Step(2 * TickRate); // the item cooldown of an earlier use
            this.UseMap();
            await this.World.WaitForTreasureWorkAsync().ConfigureAwait(true);
            this.Step((2 * TickRate) + 1);

            // A spot somebody built on starts the search again.
            for (int i = 0; i < 2 && this.Hunt is null; i++)
            {
                await this.World.WaitForTreasureWorkAsync().ConfigureAwait(true);
                this.Step(1);
            }

            this.Hunt.Should().NotBeNull();
        }

        // Stands on open ground that many tiles from the treasure, and lets the body settle.
        public void StandFromTreasure(float tiles)
        {
            TreasureHuntRecord record = this.Hunt!.Record;
            Vector2 centre = new((record.TileX + 0.5f) * 32f, (record.TileY + 0.5f) * 32f);
            for (int i = 0; i < 64; i++)
            {
                Vector2 position = centre + (new Vector2(MathF.Cos(i * MathF.Tau / 64f), MathF.Sin(i * MathF.Tau / 64f)) * (tiles * 32f));
                int x = (int)MathF.Floor(position.X / 32f);
                int y = (int)MathF.Floor(position.Y / 32f);
                if (tiles >= 2f && !this.IsOpenGround(x, y))
                {
                    continue;
                }

                ref Transform2D transform = ref this.World.Simulation.Entities.GetTransform(this.Hero.Entity);
                transform = transform with { Position = position };
                return;
            }

            throw new InvalidOperationException("no open ground at that distance");
        }

        private bool IsOpenGround(int tileX, int tileY)
        {
            for (int dy = -1; dy <= 1; dy++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    if (!this.World.Chunks.NavGrid.IsWalkable(tileX + dx, tileY + dy))
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        public void SetHealth(float value)
        {
            float max = this.World.Simulation.Entities.GetHealth(this.Hero.Entity).Max;
            this.World.Simulation.Entities.SetHealth(this.Hero.Entity, new HealthComponent(value, max));
        }

        public async Task RaiseGuardsAsync(bool startHunt = true)
        {
            if (startHunt)
            {
                await this.StartHuntAsync().ConfigureAwait(true);
            }

            this.StandFromTreasure(0f);
            this.World.TryTreasureAction(Conn, WorldAsks.Treasure.Dig).Should().Be(OpStatus.Ok);
            this.Step(DigTicks + 1);
            this.Statuses[^1].Event.Should().Be(TreasureEvent.Guarded);
        }

        // A real swing, so the kill goes through the same path as any monster.
        public void KillByHand(Entity guard)
        {
            Vector2 at = this.World.Simulation.Entities.GetTransform(this.Hero.Entity).Position + new Vector2(24f, 0f);
            this.Hero.Inventory.SetSlot(0, ItemSlot.Empty);
            for (int i = 0; i < 90 && this.World.Simulation.Entities.IsAlive(guard); i++)
            {
                ref Transform2D transform = ref this.World.Simulation.Entities.GetTransform(guard);
                transform = transform with { Position = at };
                this.World.Simulation.Entities.SetHealth(guard, new HealthComponent(0.5f, 100f));
                this.SetHealth(100f);
                _ = this.World.EnqueueAttackInput(Conn, 0UL, at, 0);
                this.Step(1);
            }

            this.World.Simulation.Entities.IsAlive(guard).Should().BeFalse();
        }

        // Bled to death by nobody, with the hunter left unharmed.
        public void BleedGuardsToDeath()
        {
            Entity[] guards = [.. this.Hunt!.Guards];
            foreach (Entity guard in guards)
            {
                _ = this.World.StatusRules.Attach(guard);
                this.World.StatusRules.Apply(guard, "bleeding", StatusSource.None).Should().BeTrue();
            }

            for (int i = 0; i < 90 && guards.Any(this.World.Simulation.Entities.IsAlive); i++)
            {
                foreach (Entity guard in guards.Where(this.World.Simulation.Entities.IsAlive))
                {
                    this.World.Simulation.Entities.SetHealth(guard, new HealthComponent(0.5f, 100f));
                }

                this.SetHealth(100f);
                this.Step(1);
            }
        }

        public async Task OpenTradeAsync()
        {
            ref Transform2D partner = ref this.World.Simulation.Entities.GetTransform(this.PartnerState.Entity);
            partner = partner with { Position = this.World.Simulation.Entities.GetTransform(this.Hero.Entity).Position };
            this.Step(1);
            Task<WorldMutationOutcome> request = this.World.PlayerTrade.SubmitTradeRequestAsync(Conn, this.PartnerState.Session.PlayerNetworkId).AsTask();
            this.Step(1);
            (await request.ConfigureAwait(true)).Status.Should().Be(OpStatus.Ok);
            Task<WorldMutationOutcome> accept = this.World.PlayerTrade.SubmitTradeRespondAsync(Conn + 1UL, this.Hero.Session.PlayerNetworkId, accept: true).AsTask();
            this.Step(1);
            (await accept.ConfigureAwait(true)).Status.Should().Be(OpStatus.Ok);
            this.World.IsBagFrozen(Conn).Should().BeTrue();
        }

        public CharacterRecord Leave(string way)
        {
            CharacterRecord? left;
            if (way == "journey")
            {
                this.World.TrySnapshotAndLeaveForTransfer(Conn, out left, out _, out _).Should().BeTrue();
            }
            else
            {
                this.World.LeaveWorld(Conn).Should().BeTrue();
                this.World.TryGetPendingCharacterSnapshot(this.CharacterId, out left).Should().BeTrue();
            }

            this.World.Players.TryGetByConnection(Conn, out _).Should().BeFalse();
            return left!;
        }

        private PlayerState PartnerState
        {
            get
            {
                this.World.Players.TryGetByConnection(Conn + 1UL, out PlayerState? state).Should().BeTrue();
                return state!;
            }
        }

        public async Task WinAsync()
        {
            foreach (Entity guard in this.Hunt!.Guards.ToArray())
            {
                this.KillByHand(guard);
            }

            this.Step(1);
            await this.World.FlushDirtyPersistenceAsync().ConfigureAwait(true);
            this.Step(2);
        }

        public async Task EnterAsync(CharacterRecord character)
        {
            // As the server does: a record that waits to be saved is newer than the one read before.
            CharacterRecord newest = this.World.TryGetPendingCharacterSnapshot(character.Id, out CharacterRecord? waiting) ? waiting! : character;
            this.World.TryEnterWorld(Conn, newest).Status.Should().Be(OpStatus.Ok);
            this.World.RefreshPlayerVisibility(Conn);
            await this.World.WaitForTreasureWorkAsync().ConfigureAwait(true);
            this.Step(1);
        }

        public CharacterRecord Saved()
        {
            Vector2 position = this.World.Simulation.Entities.GetTransform(this.Hero.Entity).Position;
            return this.Hero.SourceCharacter with
            {
                PositionX = position.X,
                PositionY = position.Y,
                CurrentHealth = 100f,
                InventoryBlob = InventoryBinaryCodec.Serialize(this.Hero.Inventory),
            };
        }
    }
}
