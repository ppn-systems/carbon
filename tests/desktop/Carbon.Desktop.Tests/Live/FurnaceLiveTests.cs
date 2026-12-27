// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading.Tasks;
using Carbon.Contracts.Items.Smelting;
using Carbon.Contracts.Items.Smelting.C2S;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Items.Containers;
using Carbon.Maps.Building.Structures;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests.Live;

/// <summary>A furnace (ADR-053) loaded by one real client and emptied by another.</summary>
[Collection(LiveHostGroup.Name)]
public sealed class FurnaceLiveTests
{
    [Fact]
    public async Task Furnace_TheOtherClientTakesTheIngot_AndOreAsFuelIsRefused()
    {
        LiveWorld live = await LiveWorld.StartAsync().ConfigureAwait(true);
        await using (live.ConfigureAwait(true))
        {
            uint ore = live.Item("copper_ore");
            uint coal = live.Item("coal");
            uint ingot = live.Item("copper_ingot");
            (int x, int y) = live.SpawnTile(LiveWorld.Overworld);
            (int furnaceX, int furnaceY) = (x + 1, y);
            live.Place(LiveWorld.Overworld, furnaceX, furnaceY, StructureKind.Furnace);
            LiveHeroClient alice = await live.JoinAsync("alice", new HeroSeed
            {
                WorldId = LiveWorld.Overworld,
                Tile = (x, y),
                Bag = bag =>
                {
                    bag.SetSlot(0, new ItemSlot(ore, 1));
                    bag.SetSlot(1, new ItemSlot(coal, 1));
                },
            }).ConfigureAwait(true);
            LiveHeroClient bob = await live.JoinAsync("bob", new HeroSeed { WorldId = LiveWorld.Overworld, Tile = (x, y + 1) }).ConfigureAwait(true);

            alice.Client.Smelting.TryOpen(furnaceX, furnaceY).Should().BeTrue();
            bob.Client.Smelting.TryOpen(furnaceX, furnaceY).Should().BeTrue();
            await live.UntilAsync(() => alice.Client.Smelting.Active is not null && bob.Client.Smelting.Active is not null, "both windows open").ConfigureAwait(true);

            alice.Client.Smelting.TryPut(FurnaceSlot.Fuel, 0, 1, (ushort)ore).Should().BeTrue();
            HudNotice wrongSlot = HudNotice.Warning(GameText.Get("refusal.furnace.conflict"));
            await live.UntilAsync(() => alice.Notices.Contains(wrongSlot), "ore is no fuel").ConfigureAwait(true);
            alice.Count(ore).Should().Be(1);

            alice.Client.Smelting.TryPut(FurnaceSlot.Input, 0, 1, (ushort)ore).Should().BeTrue();
            alice.Client.Smelting.TryPut(FurnaceSlot.Fuel, 1, 1, (ushort)coal).Should().BeTrue();
            await live.UntilAsync(() => bob.Client.Smelting.Active is { IsLit: true }, "bob sees it burn").ConfigureAwait(true);
            await live.UntilAsync(() => alice.Client.Smelting.Active?.OutputCount == 1 && bob.Client.Smelting.Active?.OutputCount == 1, "both see the ingot").ConfigureAwait(true);
            bob.Client.Smelting.TryTake(FurnaceSlot.Output, (ushort)ingot).Should().BeTrue();
            await live.UntilAsync(() => bob.Count(ingot) == 1 && alice.Client.Smelting.Active?.OutputCount == 0, "bob has it and alice sees it gone").ConfigureAwait(true);

            live.ShouldHaveSent(typeof(FurnaceOpenRequest), typeof(FurnaceTransferRequest));
        }
    }
}
