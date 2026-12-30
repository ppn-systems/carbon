// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Application.World;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Core;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Contracts.Common.Seasons;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Maps.Building;
using Carbon.Contracts.Social.Notices;
using Carbon.Economy;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Serialization;
using Carbon.Maps.Worlds;
using Carbon.Simulation.ECS;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>Seasonal events in a running world (ADR-109): the keeper, the switch, the exchange, the drop and the goods.</summary>
public sealed class SeasonWorldTests
{
    private const ulong Conn = 910UL;
    private const ulong OtherConn = 911UL;

    private static readonly GameEconomy s_economy = GameEconomy.LoadFromDirectory(GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!);

    [Fact]
    public void Status_WaitsUntilTheClientIsInItsWorld_AndComesOnce()
    {
        Fixture f = new("2026-12-23T12:00:00");
        _ = f.Enter(Conn, shown: false);
        f.Step(5 * 31); // the entry is still on its way: a save, or a reply not written yet
        f.Sink.SeasonStatuses.Should().BeEmpty();

        f.Show(Conn);
        f.Step(5 * 31);
        f.Show(Conn);

        f.Sink.SeasonStatuses.Should().Equal((Conn, SeasonKind.Christmas, Unix("2027-01-03T00:00:00")));
    }

    [Fact]
    public void Keeper_ForPlayersAlreadyOnline_ComesAndGoesAtTheSecondInVietnamTime()
    {
        Fixture f = new("2026-12-19T23:59:59");
        f.Enter(Conn);
        f.StepSecond();
        f.Hub.Seasons.KeeperNetworkId.Should().Be(0UL);
        f.Sink.SeasonStatuses.Should().BeEmpty();

        f.Clock.Now = DateTimeOffset.FromUnixTimeSeconds(Unix("2026-12-20T00:00:00"));
        f.StepSecond();
        ulong keeper = f.Hub.Seasons.KeeperNetworkId;

        keeper.Should().NotBe(0UL);
        f.Sink.Spawns.Should().Contain(s => s.ConnectionId == Conn && s.Snapshot.NetworkId == keeper);
        f.Sink.SeasonStatuses.Should().Equal((Conn, SeasonKind.Christmas, Unix("2027-01-03T00:00:00")));
        f.Sink.SystemNotices.Should().ContainSingle(n => n.Kind == SystemNoticeKind.SeasonRunning);

        f.Clock.Now = DateTimeOffset.FromUnixTimeSeconds(Unix("2027-01-02T23:59:59"));
        f.StepSecond();
        f.Hub.Seasons.KeeperNetworkId.Should().Be(keeper);

        f.Clock.Now = DateTimeOffset.FromUnixTimeSeconds(Unix("2027-01-03T00:00:00"));
        f.StepSecond();

        f.Hub.Seasons.KeeperNetworkId.Should().Be(0UL);
        f.Sink.SeasonStatuses[^1].Season.Should().Be(SeasonKind.None);
        f.Sink.SystemNotices.Should().ContainSingle(n => n.Kind == SystemNoticeKind.SeasonEnded);
        f.Hub.Simulation.TryGetEntityByNetworkId(keeper, out _).Should().BeFalse();
    }

    [Theory]
    [InlineData("2026-12-23T12:00:00", true)]
    [InlineData("2027-01-03T00:00:00", false)]
    public void Keeper_AfterARestart_FollowsTheCalendarAtOnce(string now, bool running)
    {
        Fixture f = new(now);
        f.Enter(Conn);

        f.StepSecond();

        (f.Hub.Seasons.KeeperNetworkId != 0UL).Should().Be(running);
    }

    [Fact]
    public void Switch_ByAnAdministrator_TurnsAnEventOnOffAndBackToTheCalendar()
    {
        Fixture f = new("2026-12-23T12:00:00");
        f.Enter(Conn);
        f.StepSecond();

        f.Hub.TrySeasonSwitch((ushort)SeasonKind.None).Should().Be(OpStatus.Ok);
        f.StepSecond();
        f.Hub.Seasons.KeeperNetworkId.Should().Be(0UL);

        f.Hub.TrySeasonSwitch((ushort)SeasonKind.Tet).Should().Be(OpStatus.Ok);
        f.StepSecond();
        f.Hub.Seasons.KeeperNetworkId.Should().NotBe(0UL);
        f.Sink.SeasonStatuses[^1].Season.Should().Be(SeasonKind.Tet);

        f.Hub.TrySeasonSwitch(byte.MaxValue).Should().Be(OpStatus.Ok);
        f.StepSecond();
        f.Sink.SeasonStatuses[^1].Season.Should().Be(SeasonKind.Christmas);
        f.Hub.TrySeasonSwitch(99).Should().Be(OpStatus.Invalid);
    }

    [Theory]
    [InlineData(SeasonKind.Christmas)]
    [InlineData(SeasonKind.None)]
    public async Task Status_AfterAMoveToAnotherWorld_IsToldAgainOnlyWhileSomethingRuns_AndTheNoticeNotAtAll(SeasonKind running)
    {
        Fixture f = new("2026-12-23T12:00:00");
        f.Enter(Conn);
        f.StepSecond();
        if (running == SeasonKind.None)
        {
            f.Hub.TrySeasonSwitch((ushort)SeasonKind.None).Should().Be(OpStatus.Ok);
            f.StepSecond();
        }

        f.Sink.SeasonStatuses.Clear();
        f.Sink.SystemNotices.Clear();

        await f.TravelAsync(Conn, "overworld").ConfigureAwait(true);
        f.Show(Conn);
        f.StepSecond();

        if (running == SeasonKind.None)
        {
            f.Sink.SeasonStatuses.Should().BeEmpty();
        }
        else
        {
            f.Sink.SeasonStatuses.Should().Equal((Conn, SeasonKind.Christmas, Unix("2027-01-03T00:00:00")));
        }

        f.Sink.SystemNotices.Should().NotContain(n => n.Kind == SystemNoticeKind.SeasonRunning || n.Kind == SystemNoticeKind.SeasonEnded);
    }

    [Fact]
    public void Exchange_SentTwiceWithTokensForOne_TradesExactlyOnce()
    {
        Fixture f = new("2026-12-23T12:00:00");
        PlayerState state = f.Enter(Conn, (0, Stack("token_christmas", 24)));
        f.StepSecond();
        ulong keeper = f.Hub.Seasons.KeeperNetworkId;
        ushort tree = Id("christmas_tree");

        f.Hub.TrySeasonExchange(Conn, keeper, tree, 1).Should().Be(OpStatus.Ok);
        f.Hub.TrySeasonExchange(Conn, keeper, tree, 1).Should().Be(OpStatus.Conflict);

        Count(state, "christmas_tree").Should().Be(1);
        Count(state, "token_christmas").Should().Be(0);
    }

    [Fact]
    public void Exchange_WithAFullBag_RefusesAndChangesNothing()
    {
        Fixture f = new("2026-12-23T12:00:00");
        List<(int, ItemSlot)> bag = [(0, Stack("token_christmas", 99))];
        for (int i = 1; i < PlayerInventoryLayout.BagLimit; i++)
        {
            bag.Add((i, Stack("wood_log", 99)));
        }

        PlayerState state = f.Enter(Conn, [.. bag]);
        f.StepSecond();

        f.Hub.TrySeasonExchange(Conn, f.Hub.Seasons.KeeperNetworkId, Id("christmas_tree"), 1).Should().Be(OpStatus.Conflict);

        Count(state, "token_christmas").Should().Be(99);
        Count(state, "christmas_tree").Should().Be(0);
    }

    [Fact]
    public void Exchange_AwayFromTheKeeperOrOutsideTheEvent_IsRefused()
    {
        Fixture f = new("2026-12-23T12:00:00");
        PlayerState state = f.Enter(Conn, (0, Stack("token_christmas", 99)));
        f.StepSecond();
        ulong keeper = f.Hub.Seasons.KeeperNetworkId;
        ushort tree = Id("christmas_tree");

        f.Hub.TrySeasonExchange(Conn, keeper + 1UL, tree, 1).Should().Be(OpStatus.OutOfRange);
        f.Hub.TrySeasonExchange(Conn, keeper, Id("bronze_drum"), 1).Should().Be(OpStatus.NotFound, "that is another event's good");
        f.Hub.TrySeasonExchange(Conn, keeper, tree, 0).Should().Be(OpStatus.Invalid);
        ref Carbon.Simulation.ECS.Components.Transform2D transform = ref f.Hub.Simulation.Entities.GetTransform(state.Entity);
        transform.Position += new Vector2(2000f, 0f);
        f.Hub.TrySeasonExchange(Conn, keeper, tree, 1).Should().Be(OpStatus.OutOfRange);

        f.Clock.Now = DateTimeOffset.FromUnixTimeSeconds(Unix("2027-01-03T00:00:00"));
        f.StepSecond();
        f.Hub.TrySeasonExchange(Conn, keeper, tree, 1).Should().Be(OpStatus.NotFound);
        Count(state, "token_christmas").Should().Be(99);
    }

    [Fact]
    public void Tokens_DropForSameLevelKillsAtAboutTheConfiguredChance_AndNotFarBelow()
    {
        Fixture f = new("2026-12-23T12:00:00");
        PlayerState state = f.Enter(Conn);
        const int stage = 20;
        const int kills = 3000;

        Kill(stage - 6, kills, firstId: 1UL);
        Tokens().Should().Be(0, "a monster more than five stages below gives no token");

        Kill(stage - 5, kills, firstId: 100_000UL);
        Tokens().Should().BeInRange((int)(kills * 0.06f), (int)(kills * 0.10f));

        f.Hub.TrySeasonSwitch((ushort)SeasonKind.None).Should().Be(OpStatus.Ok);
        int before = Tokens();
        Kill(stage, kills, firstId: 200_000UL);
        Tokens().Should().Be(before, "outside an event nothing drops");

        int Tokens() => f.Hub.GroundLootItemIds.Count(id => id == Id("token_christmas"));

        void Kill(int level, int count, ulong firstId)
        {
            NpcActorProfile monster = new(EntityKind.Monster, 101, "m", (ushort)level, Vector2.Zero, 10f, 10f, 7f, 1f, 1UL, "slime");
            for (int i = 0; i < count; i++)
            {
                f.Hub.Seasons.TryDropTokenLocked(state, stage, in monster, firstId + (ulong)i, new Vector2(i * 4f, 0f));
            }
        }
    }

    [Fact]
    public void No_token_lies_where_one_could_not_step()
    {
        Fixture f = new("2026-12-23T12:00:00");
        PlayerState state = f.Enter(Conn);
        const int tile = 100;
        for (int y = tile - 1; y <= tile + 1; y++)
        {
            for (int x = tile - 1; x <= tile + 1; x++)
            {
                if (x != tile || y != tile)
                {
                    f.Hub.Chunks.Buildings.ForcePlaceStructure(x, y, StructureKind.StoneWall);
                }
            }
        }

        // Beside the east wall: the token is thrown ten units east of the body.
        Vector2 body = new((tile * 32f) + 28f, (tile * 32f) + 16f);
        NpcActorProfile monster = new(EntityKind.Monster, 101, "m", 20, Vector2.Zero, 10f, 10f, 7f, 1f, 1UL, "slime");
        for (ulong id = 1UL; id <= 200UL; id++)
        {
            f.Hub.Seasons.TryDropTokenLocked(state, 20, in monster, id, body);
        }

        Span<Entity> found = stackalloc Entity[64];
        f.Hub.Simulation.Overlaps.Circle(body, 64f, found, out int count, WorldLayers.Loot, includeTriggers: true);
        count.Should().BePositive();
        for (int i = 0; i < count; i++)
        {
            f.Hub.Simulation.Entities.GetTransform(found[i]).Position.Should().Be(body);
        }
    }

    [Fact]
    public void Tokens_FromARealKill_LieOnTheGround()
    {
        string config = Directory.CreateTempSubdirectory("carbon-season-").FullName;
        try
        {
            foreach (string file in Directory.GetFiles(GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!, "*.json"))
            {
                File.Copy(file, Path.Combine(config, Path.GetFileName(file)));
            }

            string seasons = Path.Combine(config, "seasons.json");
            File.WriteAllText(seasons, File.ReadAllText(seasons).Replace("\"tokenDropChance\": 0.08", "\"tokenDropChance\": 1", StringComparison.Ordinal));
            RecordingOutboundSink sink = new();
            AuthoritativeWorld world = TestWorld.Create(sink, d => d with
            {
                Economy = GameEconomy.LoadFromDirectory(config),
                Entropy = TestGameplayEntropy.Create(1337UL),
            });
            world.TrySeasonSwitch((ushort)SeasonKind.Christmas).Should().Be(OpStatus.Ok);
            InventoryContainer bag = new(PlayerInventoryLayout.TotalCapacity);
            StarterGameCatalog.GrantStarterLoadout(bag);
            CharacterRecord scout = new(
                Guid.NewGuid(), Guid.NewGuid(), "Scout", 1, default, 0f, 0f, 100f, 100f, 2, InventoryBinaryCodec.Serialize(bag), DateTimeOffset.UnixEpoch);

            EntitySpawnSnapshot? mob = null;
            for (int probe = 1; probe <= 12 && mob is null; probe++)
            {
                ulong scoutConnection = 700UL + (ulong)probe;
                world.TryEnterWorld(scoutConnection, scout with { Id = Guid.NewGuid(), PositionX = ((probe * 32) + 16) * 32f, PositionY = 16f * 32f }).Status.Should().Be(OpStatus.Ok);
                world.StepFixedTick();
                mob = sink.Spawns
                    .Where(x => x.ConnectionId == scoutConnection && x.Snapshot.Kind == EntityKind.Monster && WorldProbe.LootTableOf(world, x.Snapshot.NetworkId) is not null)
                    .Select(x => (EntitySpawnSnapshot?)x.Snapshot)
                    .FirstOrDefault();
            }

            mob.Should().NotBeNull();
            world.TryEnterWorld(Conn, scout with { Id = Guid.NewGuid(), PositionX = mob!.Value.PositionX + 16f, PositionY = mob.Value.PositionY }).Status.Should().Be(OpStatus.Ok);
            for (int tick = 0; tick < 900 && !sink.CombatHits.Any(h => h.DefenderNetworkId == mob.Value.NetworkId && h.IsKilled); tick++)
            {
                world.EnqueueAttackInput(Conn, mob.Value.NetworkId, new Vector2(mob.Value.PositionX, mob.Value.PositionY), 2);
                world.StepFixedTick();
            }

            world.GroundLootItemIds.Should().Contain(Id("token_christmas"));
        }
        finally
        {
            Directory.Delete(config, recursive: true);
        }
    }

    [Fact]
    public void Firework_IsUsedUpOncePerCooldown_AndSeenByAPlayerNearby_AlsoAfterTheEvent()
    {
        Fixture f = new("2027-03-01T12:00:00"); // no event runs: what was bought stays usable
        PlayerState state = f.Enter(Conn, (0, Stack("firework_christmas", 3)));
        f.Enter(OtherConn);
        f.StepSecond();

        f.UseSelected(Conn);
        f.UseSelected(Conn);

        Count(state, "firework_christmas").Should().Be(2);
        f.Sink.SkillCasts.Should().ContainSingle().Which.AbilitySlot.Should().BeInRange(250, 254);

        for (int i = 0; i < 100; i++)
        {
            f.Step(1);
        }

        f.UseSelected(Conn);
        Count(state, "firework_christmas").Should().Be(1);
    }

    [Fact]
    public void Decorations_BoughtDuringTheEvent_CanStillBeBuiltAfterIt()
    {
        Fixture f = new("2027-03-01T12:00:00");
        f.Enter(Conn, "overworld", (0, Stack("christmas_tree", 1)));
        AuthoritativeWorld overworld = f.World("overworld");
        Vector2 spawn = overworld.DefaultSpawnWorldPosition;
        int x = (int)MathF.Floor(spawn.X / 32f) + 1;
        int y = (int)MathF.Floor(spawn.Y / 32f);

        overworld.TryPlaceStructure(Conn, x, y, StructureKind.ChristmasTree).Status.Should().Be(OpStatus.Ok);
    }

    private static long Unix(string vietnam) =>
        DateTimeOffset.Parse(vietnam + "+07:00", CultureInfo.InvariantCulture).ToUnixTimeSeconds();

    private static ushort Id(string code) => (ushort)s_economy.ItemRules.ItemCatalog.ResolveId(code);

    private static ItemSlot Stack(string code, int quantity) => new(Id(code), quantity);

    private static int Count(PlayerState state, string code)
    {
        int total = 0;
        foreach (ItemSlot slot in state.Inventory.Slots)
        {
            total += slot.ItemId == Id(code) ? slot.Quantity : 0;
        }

        return total;
    }

    private sealed class Fixture
    {
        private readonly WorldDirectory _directory;

        public Fixture(string vietnamNow)
        {
            this.Clock = new ManualClock(DateTimeOffset.FromUnixTimeSeconds(Unix(vietnamNow)));
            _directory = new WorldDirectory(WorldTemplateCatalog.LoadEmbedded(), template => TestWorld.Dependencies(template, this.Sink) with
            {
                Economy = s_economy,
                Time = this.Clock,
                Entropy = TestGameplayEntropy.Create(109UL),
            });
        }

        public ManualClock Clock { get; }

        public RecordingOutboundSink Sink { get; } = new();

        public AuthoritativeWorld Hub => this.World("skyhaven");

        public AuthoritativeWorld World(string id)
        {
            _directory.TryGetWorld(id, out AuthoritativeWorld? world).Should().BeTrue();
            return world!;
        }

        public PlayerState Enter(ulong connection, params (int Slot, ItemSlot Item)[] items) => this.Enter(connection, "skyhaven", items);

        public PlayerState Enter(ulong connection, bool shown) => this.Enter(connection, "skyhaven", shown, []);

        public PlayerState Enter(ulong connection, string worldId, params (int Slot, ItemSlot Item)[] items) =>
            this.Enter(connection, worldId, shown: true, items);

        public void Show(ulong connection) => _directory.RefreshPlayerVisibility(connection);

        public async Task TravelAsync(ulong connection, string worldId)
        {
            WorldTransferOutcome outcome = await _directory.Operator.SubmitAdminWorldTransferAsync(connection, worldId).ConfigureAwait(true);
            outcome.Status.Should().Be(OpStatus.Ok);
            this.World(worldId).Players.TryGetByConnection(connection, out _).Should().BeTrue();
        }

        private PlayerState Enter(ulong connection, string worldId, bool shown, (int Slot, ItemSlot Item)[] items)
        {
            InventoryContainer bag = new(PlayerInventoryLayout.TotalCapacity);
            foreach ((int slot, ItemSlot item) in items)
            {
                bag.SetSlot(slot, item);
            }

            AuthoritativeWorld world = this.World(worldId);
            // In the hub, beside the keeper's tile; elsewhere at the world's spawn.
            Vector2 at = worldId == "skyhaven"
                ? new Vector2((s_economy.Festivals!.KeeperTileX + 1.5f) * 32f, (s_economy.Festivals.KeeperTileY + 0.5f) * 32f)
                : world.DefaultSpawnWorldPosition;
            CharacterRecord record = new(
                Guid.NewGuid(), Guid.NewGuid(), $"Guest{connection}", 100UL, default, at.X, at.Y, 100f, 100f, 0,
                InventoryBinaryCodec.Serialize(bag), DateTimeOffset.UnixEpoch, WorldId: worldId);
            _directory.TryEnterWorld(connection, record).Status.Should().Be(OpStatus.Ok);
            if (shown)
            {
                this.Show(connection); // As the sign-in handler does.
            }

            world.Players.TryGetByConnection(connection, out PlayerState? state).Should().BeTrue();
            return state!;
        }

        public void Step(int ticks)
        {
            for (int i = 0; i < ticks; i++)
            {
                _directory.StepFixedTick();
            }
        }

        public void StepSecond() => this.Step(31);

        public void UseSelected(ulong connection)
        {
            this.Hub.EnqueueAttackInput(connection, 0UL, Vector2.Zero, 0).Should().Be(OpStatus.Ok);
            this.Step(2);
        }
    }
}
