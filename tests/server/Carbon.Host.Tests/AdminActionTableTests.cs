// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.World.Admin;
using Carbon.Application.World.Admin;
using Carbon.Contracts.Common;
using Xunit;

namespace Carbon.Host.Tests;

public sealed class AdminActionTableTests
{
    [Fact]
    public void Table_AKindNoPartNames_IsRefused()
    {
        Act allButOne = new(Enum.GetValues<WorldAdminActionKind>()[1..]);

        InvalidOperationException refused = Assert.Throws<InvalidOperationException>(() => new AdminActionTable(allButOne));

        Assert.Contains(nameof(WorldAdminActionKind.QueryPosition), refused.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Table_AKindTwoPartsName_IsRefused()
    {
        Act all = new(Enum.GetValues<WorldAdminActionKind>());
        Act second = new([WorldAdminActionKind.GiveItem]);

        InvalidOperationException refused = Assert.Throws<InvalidOperationException>(() => new AdminActionTable(all, second));

        Assert.Contains(nameof(WorldAdminActionKind.GiveItem), refused.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void RunLocked_AKindOutsideTheEnum_IsInvalid()
    {
        AdminActionTable table = new(new Act(Enum.GetValues<WorldAdminActionKind>()));

        WorldAdminOutcome outcome = table.RunLocked(new WorldAdminRequest((WorldAdminActionKind)250, ActorConnectionId: 0UL));

        Assert.Equal(OpStatus.Invalid, outcome.Status);
    }

    private sealed class Act(WorldAdminActionKind[] kinds) : IAdminAct
    {
        public ReadOnlySpan<WorldAdminActionKind> Kinds => kinds;

        public WorldAdminOutcome RunLocked(WorldAdminRequest request) => new(OpStatus.Ok);
    }
}
