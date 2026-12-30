// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.World.Commerce;
using Carbon.Application.Bounties;
using Carbon.Application.World;
using Carbon.Application.World.Entropy;
using Carbon.Application.World.Players;
using Carbon.Contracts.Adventures.Bounties;
using Carbon.Contracts.Common.Characters;
using Carbon.Contracts.Maps.Building;
using Carbon.Creatures.Bounties;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Serialization;
using Carbon.Maps.Worlds;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>
/// What the bounty board answers a player on each way through it, written down and compared with
/// <c>Recordings/bounty-board.txt</c>. How the board is kept may change; the answers stay.
/// </summary>
public sealed class BountyBoardRecordedRunTests
{
    [Fact]
    public async Task EveryWayThroughTheBoard_StaysAsItWasRecorded()
    {
        string now = await RecordAsync().ConfigureAwait(true);
        string again = await RecordAsync().ConfigureAwait(true);
        again.Should().Be(now, "the same run is written the same way twice");

        string path = Path.Combine(AppContext.BaseDirectory, "Recordings", "bounty-board.txt");
        string expected = File.Exists(path) ? (await File.ReadAllTextAsync(path).ConfigureAwait(true)).ReplaceLineEndings("\n") : string.Empty;
        if (now != expected)
        {
            string written = Path.Combine(Path.GetTempPath(), "carbon-recording-bounty-board.txt");
            await File.WriteAllTextAsync(written, now).ConfigureAwait(true);
            Assert.Fail($"the behaviour recorded in Recordings/bounty-board.txt stays; what happens now is in {written}");
        }
    }

    private static async Task<string> RecordAsync()
    {
        StringBuilder text = new();
        await ContractsAsync(text).ConfigureAwait(true);
        await NewDaysAsync(text).ConfigureAwait(true);
        await RestartsAsync(text).ConfigureAwait(true);
        await DayNumberAgainAsync(text).ConfigureAwait(true);
        await ChangedPoolAsync(text).ConfigureAwait(true);
        await FailedWriteAsync(text).ConfigureAwait(true);
        await JourneyAsync(text).ConfigureAwait(true);
        return text.ToString();
    }

    private static async Task ContractsAsync(StringBuilder text)
    {
        using CarbonDatabase db = CarbonDatabase.CreateInMemory();
        Run s = await Run.StartAsync(text, "accept, kills, give up, claim", db.Bounties).ConfigureAwait(true);
        s.Enter(s.Home);
        await s.ActAsync(s.Home, WorldAsks.Bounty.Query).ConfigureAwait(true);
        await s.ActAsync(s.Home, WorldAsks.Bounty.Claim, 0).ConfigureAwait(true);
        await s.ActAsync(s.Home, WorldAsks.Bounty.Abandon, 0).ConfigureAwait(true);
        await s.ActAsync(s.Home, WorldAsks.Bounty.Accept, 9).ConfigureAwait(true);
        (byte slot, BountyContractEntry entry) = await s.AcceptHuntAsync(s.Home, kills: 2).ConfigureAwait(true);
        await s.ActAsync(s.Home, WorldAsks.Bounty.Accept, (byte)(slot + 1)).ConfigureAwait(true);
        s.Kill(s.Home, entry.TargetId, 1);
        await s.ActAsync(s.Home, WorldAsks.Bounty.Query).ConfigureAwait(true);
        await s.ActAsync(s.Home, WorldAsks.Bounty.Claim, slot).ConfigureAwait(true);
        await s.ActAsync(s.Home, WorldAsks.Bounty.Abandon, slot).ConfigureAwait(true);
        (slot, entry) = await s.AcceptHuntAsync(s.Home, kills: 1).ConfigureAwait(true);
        s.Kill(s.Home, entry.TargetId, entry.RequiredCount + 1);
        await s.ActAsync(s.Home, WorldAsks.Bounty.Query).ConfigureAwait(true);
        await s.ActAsync(s.Home, WorldAsks.Bounty.Claim, slot).ConfigureAwait(true);
        await s.ActAsync(s.Home, WorldAsks.Bounty.Claim, slot).ConfigureAwait(true);
        for (int turn = 0; turn < 10; turn++)
        {
            await s.ActAsync(s.Home, WorldAsks.Bounty.Accept, 0).ConfigureAwait(true);
            await s.ActAsync(s.Home, WorldAsks.Bounty.Abandon, 0).ConfigureAwait(true);
        }
    }

    private static async Task NewDaysAsync(StringBuilder text)
    {
        using CarbonDatabase db = CarbonDatabase.CreateInMemory();
        Run s = await Run.StartAsync(text, "a new day without and with a contract", db.Bounties).ConfigureAwait(true);
        s.Enter(s.Home);
        (byte slot, _) = await s.AcceptHuntAsync(s.Home, kills: 1).ConfigureAwait(true);
        await s.ActAsync(s.Home, WorldAsks.Bounty.Abandon, slot).ConfigureAwait(true);
        s.WindToDay(2);
        await s.ActAsync(s.Home, WorldAsks.Bounty.Query).ConfigureAwait(true);
        (slot, BountyContractEntry entry) = await s.AcceptHuntAsync(s.Home, kills: 2).ConfigureAwait(true);
        s.Kill(s.Home, entry.TargetId, 1);
        s.WindToDay(4);
        await s.ActAsync(s.Home, WorldAsks.Bounty.Query).ConfigureAwait(true);
        s.Kill(s.Home, entry.TargetId, entry.RequiredCount);
        await s.ActAsync(s.Home, WorldAsks.Bounty.Query).ConfigureAwait(true);
        await s.ActAsync(s.Home, WorldAsks.Bounty.Claim, slot).ConfigureAwait(true);
        (slot, _) = await s.AcceptHuntAsync(s.Home, kills: 1).ConfigureAwait(true);
        s.WindToDay(6);
        await s.ActAsync(s.Home, WorldAsks.Bounty.Abandon, slot).ConfigureAwait(true);
    }

    private static async Task RestartsAsync(StringBuilder text)
    {
        using CarbonDatabase db = CarbonDatabase.CreateInMemory();
        BountyStore store = db.Bounties;
        Run first = await Run.StartAsync(text, "a restart without a contract", store).ConfigureAwait(true);
        first.Enter(first.Home);
        (byte slot, _) = await first.AcceptHuntAsync(first.Home, kills: 1).ConfigureAwait(true);
        await first.ActAsync(first.Home, WorldAsks.Bounty.Abandon, slot).ConfigureAwait(true);
        await first.SignOutAsync(first.Home).ConfigureAwait(true);

        Run second = await Run.StartAsync(text, "after it", store, bootSalt: 2UL).ConfigureAwait(true);
        second.Enter(second.Home);
        await second.ActAsync(second.Home, WorldAsks.Bounty.Query).ConfigureAwait(true);
        (slot, BountyContractEntry entry) = await second.AcceptHuntAsync(second.Home, kills: 2).ConfigureAwait(true);
        second.Kill(second.Home, entry.TargetId, 1);
        await second.SignOutAsync(second.Home).ConfigureAwait(true);

        Run third = await Run.StartAsync(text, "a restart with a contract", store, bootSalt: 3UL).ConfigureAwait(true);
        third.Enter(third.Home);
        await third.ActAsync(third.Home, WorldAsks.Bounty.Query).ConfigureAwait(true);
        third.Kill(third.Home, entry.TargetId, entry.RequiredCount);
        await third.SignOutAsync(third.Home).ConfigureAwait(true);

        Run fourth = await Run.StartAsync(text, "a restart with a finished contract", store, bootSalt: 4UL).ConfigureAwait(true);
        fourth.Enter(fourth.Home);
        await fourth.ActAsync(fourth.Home, WorldAsks.Bounty.Claim, slot).ConfigureAwait(true);
        await fourth.ActAsync(fourth.Home, WorldAsks.Bounty.Claim, slot).ConfigureAwait(true);
    }

    private static async Task DayNumberAgainAsync(StringBuilder text)
    {
        using CarbonDatabase db = CarbonDatabase.CreateInMemory();
        BountyStore store = db.Bounties;
        Run first = await Run.StartAsync(text, "day 5, with turns used", store).ConfigureAwait(true);
        first.WindToDay(5);
        first.Enter(first.Home);
        (byte slot, BountyContractEntry entry) = await first.AcceptHuntAsync(first.Home, kills: 1).ConfigureAwait(true);
        first.Kill(first.Home, entry.TargetId, entry.RequiredCount);
        await first.SignOutAsync(first.Home).ConfigureAwait(true);

        Run second = await Run.StartAsync(text, "claimed after a restart, then day 5 again", store).ConfigureAwait(true);
        second.Enter(second.Home);
        await second.ActAsync(second.Home, WorldAsks.Bounty.Claim, slot).ConfigureAwait(true);
        await second.SignOutAsync(second.Home).ConfigureAwait(true);
        second.WindToDay(5);
        second.Enter(second.Home);
        await second.ActAsync(second.Home, WorldAsks.Bounty.Query).ConfigureAwait(true);
    }

    private static async Task ChangedPoolAsync(StringBuilder text)
    {
        using CarbonDatabase db = CarbonDatabase.CreateInMemory();
        BountyStore store = db.Bounties;
        Run first = await Run.StartAsync(text, "a held contract", store).ConfigureAwait(true);
        first.Enter(first.Home);
        (_, BountyContractEntry entry) = await first.AcceptHuntAsync(first.Home, kills: 2).ConfigureAwait(true);
        first.Kill(first.Home, entry.TargetId, 1);
        await first.SignOutAsync(first.Home).ConfigureAwait(true);

        Run second = await Run.StartAsync(text, "under a changed pool", store, bootSalt: 2UL).ConfigureAwait(true);
        second.UsePool(9999);
        second.Enter(second.Home);
        await second.ActAsync(second.Home, WorldAsks.Bounty.Query).ConfigureAwait(true);
    }

    private static async Task FailedWriteAsync(StringBuilder text)
    {
        using CarbonDatabase db = CarbonDatabase.CreateInMemory();
        bool down = false;
        db.BeforeWriteHook = (_, _) =>
        {
            if (down)
            {
                throw new IOException("store down");
            }
        };
        BountyStore store = db.Bounties;
        Run first = await Run.StartAsync(text, "a claim while the store is down", store).ConfigureAwait(true);
        first.Enter(first.Home);
        (byte slot, BountyContractEntry entry) = await first.AcceptHuntAsync(first.Home, kills: 1).ConfigureAwait(true);
        first.Kill(first.Home, entry.TargetId, entry.RequiredCount);
        await first.FlushAsync(first.Home).ConfigureAwait(true);
        down = true;
        await first.ActAsync(first.Home, WorldAsks.Bounty.Claim, slot).ConfigureAwait(true);
        await first.ActAsync(first.Home, WorldAsks.Bounty.Claim, slot).ConfigureAwait(true);
        down = false;
        await first.SignOutAsync(first.Home).ConfigureAwait(true);

        Run second = await Run.StartAsync(text, "once it is up again, after a restart", store).ConfigureAwait(true);
        second.Enter(second.Home);
        await second.ActAsync(second.Home, WorldAsks.Bounty.Claim, slot).ConfigureAwait(true);
    }

    private static async Task JourneyAsync(StringBuilder text)
    {
        using CarbonDatabase db = CarbonDatabase.CreateInMemory();
        Run s = await Run.StartAsync(text, "a journey between worlds", db.Bounties).ConfigureAwait(true);
        s.Enter(s.Home);
        (byte slot, BountyContractEntry entry) = await s.AcceptHuntAsync(s.Home, kills: 2).ConfigureAwait(true);
        s.Kill(s.Home, entry.TargetId, 1);
        await s.TravelAsync(s.Home, s.Away).ConfigureAwait(true);
        await s.ActAsync(s.Away, WorldAsks.Bounty.Query).ConfigureAwait(true);
        s.Kill(s.Away, entry.TargetId, entry.RequiredCount);
        await s.TravelAsync(s.Away, s.Home).ConfigureAwait(true);
        await s.ActAsync(s.Home, WorldAsks.Bounty.Claim, slot).ConfigureAwait(true);
    }

    // One run of a server over a bounty store that may outlive it; every answer it gives is written down.
    private sealed class Run
    {
        private const int TicksPerDay = 600 * TestWorld.TickRate;

        private const ulong Connection = 9UL;

        private static readonly Guid s_hero = new("6f1f6c2e-52a5-4c3b-9d8e-0f5f2b7a1c11");

        private readonly StringBuilder _text;
        private readonly WorldDirectory _directory;
        private CharacterRecord _hero = null!;

        private Run(StringBuilder text, WorldDirectory directory)
        {
            _text = text;
            _directory = directory;
            this.Home = directory.Worlds.Single(w => w.WorldId == "overworld");
            this.Away = directory.Worlds.Single(w => w.WorldId == "skyhaven");
        }

        public AuthoritativeWorld Home { get; }

        public AuthoritativeWorld Away { get; }

        public static async Task<Run> StartAsync(StringBuilder text, string scene, BountyStore store, ulong bootSalt = 1UL)
        {
            WorldDirectory directory = new(WorldTemplateCatalog.LoadEmbedded(), template => (TestWorld.Dependencies(template, new TestSinks()) with
            {
                Entropy = new GameplayEntropy(TestGameplayEntropy.Key(1UL), bootSalt, TestWorld.TickRate),
            }).WithBounties(store));
            await directory.InitializeAllFromStoreAsync().ConfigureAwait(true);
            Run run = new(text, directory);
            Vector2 spawn = run.Home.DefaultSpawnWorldPosition;
            run._hero = new CharacterRecord(
                s_hero, Guid.Empty, "Hunter", 1, default, spawn.X, spawn.Y, 100f, 100f, 0,
                InventoryBinaryCodec.Serialize(new InventoryContainer(PlayerInventoryLayout.TotalCapacity)), DateTimeOffset.UnixEpoch,
                WorldId: "overworld", Flags: CharacterTraits.StarterLoadoutGranted);
            _ = text.Append("== ").Append(scene).Append('\n');
            return run;
        }

        // Every monster of the pools is the one species.
        public void UsePool(ushort species) =>
            _directory.Worlds[0].Shared.Bounties!.Service.UpdatePolicy(new BountyBoardPolicy(BountyPools.Of([species], [species], [species]), BountyBoardPolicy.Default.LuckyTicketItemId));

        public void WindToDay(int day)
        {
            foreach (AuthoritativeWorld world in _directory.Worlds)
            {
                WorldProbe.Clock(world).WindTo((ulong)(day - 1) * TicksPerDay);
            }

            _ = _text.Append("-- the clocks show day ").Append(day).Append('\n');
        }

        public void Enter(AuthoritativeWorld world)
        {
            Vector2 at = world.DefaultSpawnWorldPosition;
            world.TryEnterWorld(Connection, _hero with { WorldId = world.WorldId, PositionX = at.X, PositionY = at.Y });
        }

        public async Task SignOutAsync(AuthoritativeWorld world)
        {
            await this.FlushAsync(world).ConfigureAwait(true);
            this.Leave(world);
        }

        // The world's save: a board that paid is written by it alone (ADR-175 D7), every other one by the board writer in it.
        public Task FlushAsync(AuthoritativeWorld world) => world.FlushDirtyPersistenceAsync();

        public async Task TravelAsync(AuthoritativeWorld from, AuthoritativeWorld to)
        {
            this.Leave(from);
            this.Enter(to);
            await to.BountyBook.Loader.WaitForPendingAsync().ConfigureAwait(true);
            _ = _text.Append("-- travels to ").Append(to.WorldId).Append('\n');
        }

        public void Kill(AuthoritativeWorld world, ushort archetypeId, int times)
        {
            world.Players.TryGetByConnection(Connection, out PlayerState? hunter).Should().BeTrue();
            for (int i = 0; i < times; i++)
            {
                world.BountyKills.OnMonsterKilledLocked(hunter!, archetypeId);
            }

            _ = _text.Append("-- kills ").Append(times).Append(" of ").Append(archetypeId).Append('\n');
        }

        public async Task<(byte Slot, BountyContractEntry Entry)> AcceptHuntAsync(AuthoritativeWorld world, int kills)
        {
            for (byte slot = 0; ; slot++)
            {
                WorldBountyOutcome outcome = await this.ActAsync(world, WorldAsks.Bounty.Accept, slot).ConfigureAwait(true);
                if (outcome.Entries[slot].RequiredCount >= kills)
                {
                    return (slot, outcome.Entries[slot]);
                }

                _ = await this.ActAsync(world, WorldAsks.Bounty.Abandon, slot).ConfigureAwait(true);
            }
        }

        public async Task<WorldBountyOutcome> ActAsync(AuthoritativeWorld world, WorldAsks.Bounty action, byte slot = 0)
        {
            Vector2 at = world.DefaultSpawnWorldPosition;
            int x = (int)MathF.Floor(at.X / world.TileSize) + 1;
            int y = (int)MathF.Floor(at.Y / world.TileSize);
            world.Chunks.Buildings.ForcePlaceStructure(x, y, StructureKind.BountyBoard);
            WorldBountyOutcome answer = await BountyRequests
                .AnswerAsync(world, world.Bounties.AskBountyAsync(Connection, action, slot, x, y)).ConfigureAwait(true);
            world.Players.TryGetByConnection(Connection, out PlayerState? hero).Should().BeTrue();
            _ = _text.Append(action).Append(' ').Append(slot).Append(": ").Append(answer.Status)
                .Append(", day ").Append(answer.DayNumber)
                .Append(", turns ").Append(answer.DailyTurnsUsed).Append('/').Append(answer.MaxDailyTurns)
                .Append(", purse ").Append(hero!.Wallet.Gold).Append('+').Append(hero.Wallet.Diamonds).Append('\n');
            foreach (BountyContractEntry e in answer.Entries)
            {
                _ = _text.Append("  ").Append(e.SlotIndex).Append(' ').Append(e.ObjectiveKind).Append(' ').Append(e.State)
                    .Append(' ').Append(e.TargetId).Append(' ').Append(e.CurrentCount).Append('/').Append(e.RequiredCount)
                    .Append(' ').Append(e.RewardGold).Append(' ').Append(e.RewardDiamonds)
                    .Append(' ').Append(e.RewardItemId).Append('x').Append(e.RewardItemCount).Append('\n');
            }

            return answer;
        }

        private void Leave(AuthoritativeWorld world)
        {
            world.TrySnapshotAndLeaveForTransfer(Connection, out CharacterRecord? snapshot, out _, out _).Should().BeTrue();
            _hero = snapshot!;
        }
    }
}
