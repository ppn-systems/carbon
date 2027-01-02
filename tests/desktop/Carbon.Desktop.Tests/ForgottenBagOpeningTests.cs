// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Carbon.App.Abstractions.Configuration.Launch;
using Carbon.App.Hud.Common;
using Carbon.App.Hud.Elements;
using Carbon.App.Hud.Elements.Notices;
using Carbon.App.Hud.ItemCells.Cards;
using Carbon.App.Hud.Reveal;
using Carbon.App.Networking.Player.Inventory;
using Carbon.App.Networking.Session;
using Carbon.App.Networking.World.Lifecycle;
using Carbon.Contracts.Items.Bags;
using Carbon.Contracts.Items.Bags.S2C;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>An opened bag is told once: the screen of the next world, which is built anew, does not tell it again.</summary>
[Collection("GameText")]
public sealed class ForgottenBagOpeningTests
{
    [Theory]
    [InlineData((int)Partings.Entry)]
    [InlineData((int)Partings.SignOut)]
    public async Task Part_AfterAnOpening_ANewWatchOpensOnlyTheNextOne(int parting)
    {
        MultiplayerSession client = new(new ServerOptions(), TestMachine.Paths());
        await using ConfiguredAsyncDisposable scope = client.ConfigureAwait(false);
        Open(client);
        HudReveal before = Reveal(client);
        Watch(client, before).Step();
        uint told = client.BagOpening!.Serial;

        client.PartingList.Part(new Departure((Partings)parting));
        HudReveal after = Reveal(client);
        BagOpeningWatch watch = Watch(client, after);
        watch.Step();

        before.IsOpen.Should().BeTrue();
        after.IsOpen.Should().BeFalse();

        Open(client);
        watch.Step();

        after.IsOpen.Should().BeTrue();
        client.BagOpening!.Serial.Should().BeGreaterThan(told, "a watch that stands over the parting must take it as new");
    }

    private static void Open(MultiplayerSession client)
    {
        using ItemBagOpenedEvent opened = new() { BagItemId = 1, Drops = [new ItemBagDropWire { ItemId = 2, Count = 3 }], Passing = [] };
        client.Feature<InventorySession>().OnBagOpened(opened);
    }

    private static HudReveal Reveal(MultiplayerSession client) =>
        new(static _ => "Thing", static _ => (byte)0, static () => false, new ItemCardFactory(client, client).Card());

    private static BagOpeningWatch Watch(MultiplayerSession client, HudReveal reveal) =>
        new(reveal, client, new RevealVeil(client, reveal), client, static () => Vector2.Zero, new SlotReactions());
}
