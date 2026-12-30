// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Contracts.Items.Inventory.C2S;
using Carbon.Items.Containers;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests.Live;

/// <summary>The bag after a lost connection, when the server's list does not arrive at once.</summary>
[Collection(LiveHostGroup.Name)]
public sealed class BagRefillLiveTests
{
    [Fact]
    public async Task Reconnect_WhoseBagRequestGetsNoAnswer_KeepsTheBagAndAsksAgainUntilItHasIt()
    {
        LiveWorld live = await LiveWorld.StartAsync().ConfigureAwait(true);
        await using (live.ConfigureAwait(true))
        {
            uint log = live.Item("wood_log");
            uint stone = live.Item("stone_chunk");
            (int x, int y) = live.SpawnTile(LiveWorld.Skyhaven);
            LiveHeroClient hero = await live.JoinAsync(
                "alice", new HeroSeed { Tile = (x, y), Bag = bag => bag.SetSlot(3, new ItemSlot(log, 7)) }).ConfigureAwait(true);
            await live.UntilAsync(() => hero.Count(log) == 7, "the bag arrived").ConfigureAwait(true);

            int requests = 0;
            live.Server.Sent.Swallows = type => type == typeof(ListInventory) && Interlocked.Increment(ref requests) == 1;
            live.Server.DropConnections();
            await Eventually.UntilAsync(() => live.Server.ConnectionCount == 0, "the server dropped the line", live.Server.StepAsync).ConfigureAwait(true);

            // What the server holds changes while the client is away.
            await live.Worlds.FlushDirtyPersistenceAsync().ConfigureAwait(true);
            Carbon.Abstractions.Persistence.Identity.AccountRecord? account = await live.Database.Accounts.FindByUsernameAsync("ACCOUNT0").ConfigureAwait(true);
            CharacterRecord record = (await live.Database.Characters.ListByAccountAsync(account!.Id).ConfigureAwait(true))[0];
            InventoryContainer changed = new(PlayerInventoryLayout.TotalCapacity);
            changed.SetSlot(3, new ItemSlot(stone, 2));
            await live.Database.Characters.SaveBatchAsync([record with { InventoryBlob = InventoryBinaryCodec.Serialize(changed) }]).ConfigureAwait(true);

            await live.UntilAsync(() => requests == 1, "the client is back and asks for its bag").ConfigureAwait(true);
            hero.Count(log).Should().Be(7, "the old bag stays until a whole list has arrived");
            await live.UntilAsync(() => hero.Count(stone) == 2, "the second request fills the bag").ConfigureAwait(true);
            hero.Count(log).Should().Be(0);
            requests.Should().Be(2);
        }
    }
}
