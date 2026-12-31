// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Maps.Settlements.Buildings;
using FluentAssertions;
using Xunit;

namespace Carbon.Maps.Tests;

/// <summary>A building's cells must fill its size.</summary>
public sealed class VillageFootprintTests
{
    [Fact]
    public void Create_CellsThatDoNotFillTheSize_AreRefused()
    {
        Action act = () => _ = new VillageFootprint(2, 2, new char[3]);

        act.Should().Throw<ArgumentException>()
            .WithMessage("The cell grid does not match the size.*")
            .WithParameterName("cells");
    }
}
