// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Carbon.App.Abstractions.Configuration.Launch;
using Carbon.App.Abstractions.Hud;
using Carbon.App.Networking.Economy.Crafting;
using Carbon.App.Networking.Player.Inventory;
using Carbon.App.Networking.Session;
using Carbon.Contracts.Common;
using Carbon.Contracts.Common.Items;
using Carbon.Contracts.Items.Forge;
using Carbon.Contracts.Items.Inventory.S2C;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>A level the forge reply moved is no gain; one that changed some other way is.</summary>
[Collection("GameText")]
public sealed class ForgeGainWiringTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task LevelRise_IsAGainOnlyWithoutTheForgeReply(bool replied)
    {
        MultiplayerSession client = new(new ServerOptions(), TestMachine.Paths());
        await using ConfiguredAsyncDisposable scope = client.ConfigureAwait(false);
        InventorySession inventory = client.Parts.Carried.Inventory;
        ForgeResults forge = client.Parts.Hero.ForgeResults;
        using InventorySlotChangedEvent plain = Slot(level: 0);
        using InventorySlotChangedEvent raised = Slot(level: 1);
        InventoryBag bag = client.Parts.Carried.Bag;
        InventoryGainTracker gains = client.Parts.Carried.Gains;
        inventory.OnSlotChanged(plain);
        bag.ReplaceLocked(bag.Container);
        gains.RebaseLocked();

        inventory.OnSlotChanged(raised);
        if (replied)
        {
            forge.ApplyForgeReply(OpStatus.Ok, ForgeSessionTests.Series(EnhancementOutcome.Success, 1, 1, scroll: false));
        }

        gains.StepLocked(1f);
        List<HudNotice> notices = [];
        client.Events.DrainHudNotifications(notices);

        notices.Exists(n => n.Text.StartsWith("+1 ", System.StringComparison.Ordinal)).Should().Be(!replied, "after the reply it is the same piece");
        notices.Should().HaveCount(1, "the player is told once");
    }

    private static InventorySlotChangedEvent Slot(byte level) =>
        new() { Slot = new ItemSlotWire { SlotIndex = 0, Stack = new ItemStackWire { ItemId = 1, Quantity = 1, Durability = 1f, UpgradeLevel = level } } };
}
