// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading.Tasks;
using Carbon.Contracts.Items.Storage.C2S;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Maps.Building.Structures;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests.Live;

/// <summary>A storage chest (ADR-072) open on two real clients.</summary>
[Collection(LiveHostGroup.Name)]
public sealed class ChestLiveTests
{
    [Fact]
    public async Task Chest_ShowsOneClientsPutToTheOther_AndOneOutOfReachIsRefused()
    {
        LiveWorld live = await LiveWorld.StartAsync().ConfigureAwait(true);
        await using (live.ConfigureAwait(true))
        {
            uint log = live.Item("wood_log");
            (int x, int y) = live.SpawnTile(LiveWorld.Overworld);
            (int chestX, int chestY) = (x + 1, y);
            live.Place(LiveWorld.Overworld, chestX, chestY, StructureKind.WoodChest);
            live.Place(LiveWorld.Overworld, chestX + 20, chestY, StructureKind.WoodChest);
            LiveHeroClient alice = await live.JoinAsync("alice", new HeroSeed { WorldId = LiveWorld.Overworld, Tile = (x, y), Bag = bag => bag.SetSlot(0, new ItemSlot(log, 10)) }).ConfigureAwait(true);
            LiveHeroClient bob = await live.JoinAsync("bob", new HeroSeed { WorldId = LiveWorld.Overworld, Tile = (x, y + 1), Bag = bag => bag.SetSlot(PlayerInventoryLayout.HotbarCount, new ItemSlot(log, 3)) }).ConfigureAwait(true);

            alice.Client.Storage.TryOpen(chestX, chestY).Should().BeTrue();
            bob.Client.Storage.TryOpen(chestX, chestY).Should().BeTrue();
            await live.UntilAsync(() => alice.Client.Storage.Active is not null && bob.Client.Storage.Active is not null, "both windows open").ConfigureAwait(true);

            alice.Client.Storage.TryPut(0, 0, 10, (ushort)log).Should().BeTrue();
            await live.UntilAsync(
                () => alice.Count(log) == 0 && bob.Client.Storage.Active?.Slots[0].Quantity == 10,
                "bob sees the logs").ConfigureAwait(true);
            bob.Client.Storage.TryTake(0, 0, 4, (ushort)log).Should().BeTrue();
            await live.UntilAsync(
                () => bob.Count(log) == 7 && alice.Client.Storage.Active?.Slots[0].Quantity == 6,
                "alice sees what is left").ConfigureAwait(true);

            // A chest another player has open is left alone.
            bob.Client.Storage.TryQuickStack(0UL).Should().BeTrue();
            int? moved = null;
            await live.UntilAsync(() => (moved = bob.Client.Storage.TryTakeQuickStack()) is not null, "bob's first quick stack is answered").ConfigureAwait(true);
            moved.Should().Be(0);

            // Only the stack outside the hotbar goes: the four in slot 0 stay with bob.
            alice.Client.Storage.Close();
            await live.UntilAsync(
                () => bob.Client.Storage.Active?.Slots[0].Quantity == 9,
                "bob's quick stack lands once alice has closed the chest",
                ask: () => bob.Client.Storage.TryQuickStack(0UL)).ConfigureAwait(true);
            bob.Count(log).Should().Be(4);

            bob.Client.Storage.TryOpen(chestX + 20, chestY).Should().BeTrue();
            HudNotice tooFar = HudNotice.Warning(GameText.Get("refusal.out_of_range"));
            await live.UntilAsync(() => bob.Notices.Contains(tooFar), "a chest out of reach is refused").ConfigureAwait(true);

            live.ShouldHaveSent(typeof(ChestOpenRequest), typeof(ChestTransferRequest), typeof(QuickStackRequest));
        }
    }
}
