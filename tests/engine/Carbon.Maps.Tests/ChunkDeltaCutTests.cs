// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Maps.Streaming;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Maps.Tests;

/// <summary>A stored chunk cut short anywhere is refused, and with nothing but a <see cref="FormatException"/>.</summary>
public sealed class ChunkDeltaCutTests
{
    [Fact]
    public void Deserialize_ACutAtEveryLength_ThrowsFormatException()
    {
        byte[] whole = Convert.FromHexString(StoredFormatTests.ChunkWithEverySection);
        List<int> loaded = [];
        for (int length = 0; length < whole.Length; length++)
        {
            try
            {
                ChunkDelta delta = ChunkDelta.Deserialize(whole.AsSpan(0, length), 100UL, TestStructures.Shipped);

                // The defence section trails the others and is left out when nothing was broken (ADR-096 D8),
                // so the chunk cut just before it is a whole chunk without one, and the only cut that loads.
                delta.Battle.Ruins.Should().BeEmpty();
                delta.Battle.DefenceMarks.Should().BeEmpty();
                delta.Serialize(100UL).Should().Equal(whole.AsSpan(0, length).ToArray());
                loaded.Add(length);
            }
            catch (FormatException)
            {
            }
        }

        loaded.Should().ContainSingle();
    }
}
