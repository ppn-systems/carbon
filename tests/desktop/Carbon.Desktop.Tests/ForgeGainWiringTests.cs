// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Configuration.Launch;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items.S2C;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Networking.Crafting;
using Carbon.Desktop.Networking.Player;
using Carbon.Desktop.Networking.Session;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>"Forged!" follows the forge's reply, not a level that changed some other way.</summary>
[Collection("GameText")]
public sealed class ForgeGainWiringTests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task LevelRise_IsCalledForgedOnlyAfterTheReply(bool replied)
    {
        MultiplayerSession client = new(new ServerOptions(), new PathOptions());
        await using ConfiguredAsyncDisposable scope = client.ConfigureAwait(false);
        InventorySession inventory = (InventorySession)typeof(MultiplayerSession).GetField("_inventory", Private)!.GetValue(client)!;
        ForgeResults forge = (ForgeResults)typeof(MultiplayerSession).GetField("_forgeResults", Private)!.GetValue(client)!;
        using InventorySlotChanged plain = Slot(level: 0);
        using InventorySlotChanged raised = Slot(level: 1);
        InventoryBag bag = (InventoryBag)typeof(MultiplayerSession).GetField("_bag", Private)!.GetValue(client)!;
        InventoryGainTracker gains = (InventoryGainTracker)typeof(MultiplayerSession).GetField("_gains", Private)!.GetValue(client)!;
        inventory.OnSlotChanged(plain);
        bag.ReplaceLocked(bag.Container);
        gains.RebaseLocked();

        inventory.OnSlotChanged(raised);
        if (replied)
        {
            forge.ApplyForgeReply(OpStatus.Ok, EnhancementOutcome.Success, 1, 1, protectionConsumed: false);
        }

        gains.StepLocked(1f);
        List<HudNotice> notices = [];
        client.DrainHudNotifications(notices);

        HudNotice gain = notices.Find(n => n.Text.StartsWith("+1 ", System.StringComparison.Ordinal));
        gain.Text.EndsWith('!').Should().Be(replied, "without the reply it is an ordinary gain");
    }

    private static InventorySlotChanged Slot(byte level) => new() { SlotIndex = 0, ItemId = 1, Count = 1, Durability = 1f, UpgradeLevel = level };
}
