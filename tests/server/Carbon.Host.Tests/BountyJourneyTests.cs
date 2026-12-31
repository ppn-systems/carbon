// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Abstractions.World.Commerce.Trading;
using Carbon.Application.Bounties;
using Carbon.Application.World;
using Carbon.Application.World.Players;
using Carbon.Contracts.Adventures.Bounties;
using Carbon.Contracts.Common;
using Carbon.Contracts.Maps.Building;
using Carbon.Items.Containers;
using Carbon.Maps.Worlds;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>A bounty contract follows its character between worlds, also while the store is slow or down.</summary>
public sealed class BountyJourneyTests
{
    private const ulong Connection = 9UL;

    [Fact]
    public async Task Contract_ClaimedElsewhereAfterASaveTookItsMarks_IsNotPaidAgainAtHome()
    {
        using Journey j = await Journey.StartAsync().ConfigureAwait(true);
        BountyContractEntry accepted = await j.AcceptAsync(j.Home).ConfigureAwait(true);
        for (int i = 0; i < accepted.RequiredCount; i++)
        {
            j.Kill(j.Home, accepted.TargetId);
        }

        // The traveller is gone when the regular save runs, before the journey's own save.
        CharacterRecord snapshot = j.Leave(j.Home);
        await j.Home.BountyBook.Writer.FlushAsync().ConfigureAwait(true);
        j.Enter(j.Away, snapshot);
        await j.Away.BountyBook.Loader.WaitForPendingAsync().ConfigureAwait(true);
        (await j.ClaimAsync(j.Away).ConfigureAwait(true)).Status.Should().Be(OpStatus.Ok);
        long gold = j.Gold(j.Away);

        Task back = await j.TravelAsync(j.Away, j.Home).ConfigureAwait(true);
        await back.ConfigureAwait(true);

        (await j.ClaimAsync(j.Home).ConfigureAwait(true)).Status.Should().Be(OpStatus.Conflict);
        j.Gold(j.Home).Should().Be(gold);
    }

    private sealed class Journey : IDisposable
    {
        private readonly CarbonDatabase _db = CarbonDatabase.CreateInMemory();
        private readonly Guid _heroId = new("6f1f6c2e-52a5-4c3b-9d8e-0f5f2b7a1c11");
        private byte _slot;

        public int Reward { get; private set; }

        public AuthoritativeWorld Home { get; private set; } = null!;

        public AuthoritativeWorld Away { get; private set; } = null!;

        public static async Task<Journey> StartAsync()
        {
            Journey j = new();
            WorldDirectory directory = new(WorldTemplateCatalog.LoadEmbedded(), template => (TestWorld.Dependencies(template, new TestSinks()) with
            {
                Entropy = TestGameplayEntropy.Create(1UL),
                WorldRows = j._db.WorldRows,
            }).WithBounties(j._db.Bounties));
            j.Home = directory.Worlds.Single(w => w.WorldId == "overworld");
            j.Away = directory.Worlds.Single(w => w.WorldId == "skyhaven");

            Vector2 spawn = j.Home.DefaultSpawnWorldPosition;
            j.Enter(j.Home, new CharacterRecord(
                j._heroId, Guid.NewGuid(), "Hunter", 1, default, spawn.X, spawn.Y, 100f, 100f, 0,
                InventoryBinaryCodec.Serialize(new InventoryContainer(PlayerInventoryLayout.TotalCapacity)), DateTimeOffset.UnixEpoch,
                WorldId: "overworld"));
            await j.Home.BountyBook.Loader.WaitForPendingAsync().ConfigureAwait(true);
            return j;
        }

        // Accepts the first hunting contract that pays gold and takes more than one kill. The board keeps the reward
        // secret until the claim, so the roll is read with the same key as the worlds'.
        public async Task<BountyContractEntry> AcceptAsync(AuthoritativeWorld world)
        {
            BountyService rolls = new(TestGameplayEntropy.Create(1UL), TestGameplayEntropy.Create(1UL).BountyKey);
            for (byte slot = 0; ; slot++)
            {
                WorldBountyOutcome outcome = await this.ActAsync(world, WorldAsks.Bounty.Accept, slot).ConfigureAwait(true);
                BountyContractEntry entry = outcome.Entries[slot];
                int gold = rolls.GetCharacterContracts(_heroId, 1, outcome.DailyTurnsUsed)[slot].RewardGold;
                if (gold > 0 && entry.RequiredCount > 1)
                {
                    _slot = slot;
                    this.Reward = gold;
                    return entry;
                }

                _ = await this.ActAsync(world, WorldAsks.Bounty.Abandon, slot).ConfigureAwait(true);
            }
        }

        public async Task<BountyContractEntry> EntryAsync(AuthoritativeWorld world) =>
            (await this.ActAsync(world, WorldAsks.Bounty.Query, _slot).ConfigureAwait(true)).Entries[_slot];

        public Task<WorldBountyOutcome> RequestAsync(AuthoritativeWorld world, WorldAsks.Bounty action) => this.ActAsync(world, action, 0);

        public Task<WorldBountyOutcome> QueryAsync(AuthoritativeWorld world) => this.ActAsync(world, WorldAsks.Bounty.Query, _slot);

        public Task<WorldBountyOutcome> ClaimAsync(AuthoritativeWorld world) => this.ActAsync(world, WorldAsks.Bounty.Claim, _slot);

        public void Kill(AuthoritativeWorld world, ushort archetypeId) =>
            world.BountyKills.OnMonsterKilledLocked(Player(world), archetypeId);

        public long Gold(AuthoritativeWorld world) => Player(world).Wallet.Gold;

        public CharacterRecord Leave(AuthoritativeWorld world)
        {
            world.TrySnapshotAndLeaveForTransfer(Connection, out CharacterRecord? snapshot, out _, out _).Should().BeTrue();
            return snapshot!;
        }

        public void Enter(AuthoritativeWorld world, CharacterRecord record)
        {
            Vector2 at = world.DefaultSpawnWorldPosition;
            world.TryEnterWorld(Connection, record with { WorldId = world.WorldId, PositionX = at.X, PositionY = at.Y })
                .Status.Should().Be(OpStatus.Ok);
        }

        // Leaves one world and enters the other, and hands back the save the left world then makes of the traveller.
        public async Task<Task> TravelAsync(AuthoritativeWorld from, AuthoritativeWorld to)
        {
            CharacterRecord snapshot = this.Leave(from);
            this.Enter(to, snapshot);
            await to.BountyBook.Loader.WaitForPendingAsync().ConfigureAwait(true);
            return from.FlushTransferredPlayerAsync(snapshot);
        }

        private static PlayerState Player(AuthoritativeWorld world)
        {
            world.Players.TryGetByConnection(Connection, out PlayerState? state).Should().BeTrue();
            return state!;
        }

        private async Task<WorldBountyOutcome> ActAsync(AuthoritativeWorld world, WorldAsks.Bounty action, byte slot)
        {
            Vector2 at = world.DefaultSpawnWorldPosition;
            int x = (int)MathF.Floor(at.X / world.TileSize) + 1;
            int y = (int)MathF.Floor(at.Y / world.TileSize);
            world.Chunks.Buildings.ForcePlaceStructure(x, y, StructureKind.BountyBoard);
            return await BountyRequests.AnswerAsync(world, world.Bounties.AskBountyAsync(Connection, action, slot, x, y)).ConfigureAwait(false);
        }

        public void Dispose() => _db.Dispose();
    }
}
