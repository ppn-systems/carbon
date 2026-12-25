// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Acts;
using Carbon.Application.World.Commands;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>Every command says which act it is, or that it is none (ADR-135).</summary>
public sealed class PlayerActTableTests
{
    [Fact]
    public void EveryCommandKind_StandsInTheTable()
    {
        foreach (WorldCommandKind kind in Enum.GetValues<WorldCommandKind>())
        {
            PlayerActTable.Names(kind).Should().BeTrue($"{kind} says which act it is, or that it is none");
        }
    }
}
