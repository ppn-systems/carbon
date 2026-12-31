// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Text;
using Carbon.Maps.Worlds;
using FluentAssertions;
using Xunit;

namespace Carbon.Maps.Tests;

/// <summary>What a map author reads of a hand-crafted map without a size, before anything after it is read.</summary>
public sealed class HandCraftedMapRefusalTests
{
    [Theory]
    [InlineData(0, 5)]
    [InlineData(5, -1)]
    public void Parse_NoPositiveDimensions_SaysSo(int width, int height)
    {
        using MemoryStream stream = new(Encoding.UTF8.GetBytes(
            $$"""{"mapId":"tiny","originX":0,"originY":0,"width":{{width}},"height":{{height}}}"""));

        Action act = () => HandCraftedMapCatalog.Parse(stream);

        act.Should().Throw<InvalidDataException>()
            .WithMessage($"Hand-crafted map 'tiny' must have positive dimensions (got {width}x{height}).");
    }
}
