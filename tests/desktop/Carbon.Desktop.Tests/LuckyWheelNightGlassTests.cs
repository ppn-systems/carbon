// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading.Tasks;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Hud.Economy.LuckyWheel;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.Ui.Skin.Panels;
using Carbon.Graphics.Batching.Common;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

public sealed class LuckyWheelNightGlassTests
{
    [Fact]
    public void CloseRect_IsTheSharedFrameCross()
    {
        LuckyWheelLayout layout = LuckyWheelLayout.For(1280, 720);
        RectangleF panel = layout.Window;

        layout.Close.Should().Be(UiWindowFrame.CloseRect(in panel));
    }

    [Fact]
    public async Task StatusLine_Idle_CarriesNoInstructionSentence()
    {
        SyncedItemCatalog items = new();
        SubstituteWorldSession world = new();
        await using (world.ConfigureAwait(true))
        {
            world.Inner.Items.Returns(items);
            LuckyWheelSpin spin = new();
            spin.Reset(world.LuckyWheel);

            new LuckyWheelStatus().Resolve(world, items.Rules.LuckyWheel, spin, pending: false).Text.Should().BeEmpty();
        }
    }
}
