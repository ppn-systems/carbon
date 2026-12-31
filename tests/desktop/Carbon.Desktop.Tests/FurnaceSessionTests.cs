// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Common;
using Carbon.Contracts.Items.Smelting.S2C;
using Carbon.Desktop.Networking.Economy.Crafting;
using Carbon.Desktop.Tests.Fakes;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>What the client does with the furnace states the server pushes (ADR-053).</summary>
public sealed class FurnaceSessionTests
{
    [Theory]
    [InlineData(OpStatus.NotFound)]
    [InlineData(OpStatus.Forbidden)]
    public void OnStatus_AFurnaceThatCannotBeUsed_ClosesTheWindow(OpStatus status)
    {
        FurnaceSession session = new(Outbox.Offline, static (_, _, _) => { });
        session.ExpectTileResponse(10, 20);
        using FurnaceChangedEvent open = new() { Status = OpStatus.Ok, TileX = 10, TileY = 20 };
        session.OnStatus(open);
        session.Active.Should().NotBeNull();

        using FurnaceChangedEvent gone = new() { Status = status, TileX = 10, TileY = 20 };
        session.OnStatus(gone);

        session.Active.Should().BeNull();
        session.OnStatus(open);
        session.Active.Should().BeNull("a late push stays ignored");
    }
}
