// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading.Tasks;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Hud.LuckyWheel;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.Ui.Skin;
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
        (float ox, float oy) = LuckyWheelModalWidget.Origin(1280, 720);
        RectangleF panel = new(ox, oy, LuckyWheelModalWidget.PanelW, LuckyWheelModalWidget.PanelH);

        LuckyWheelModalWidget.CloseRect(ox, oy).Should().Be(UiWindowFrame.CloseRect(in panel));
    }

    [Fact]
    public async Task ResolveStatusBanner_Idle_CarriesNoInstructionSentence()
    {
        SyncedItemCatalog items = new();
        SubstituteWorldSession world = new();
        await using (world.ConfigureAwait(true))
        {
            world.Inner.Items.Returns(items);
            LuckyWheelModalWidget widget = new();
            widget.OnOpened(world);

            widget.ResolveStatusBanner(world, items.Rules.LuckyWheel, pending: false).Text.Should().BeEmpty();
        }
    }
}
