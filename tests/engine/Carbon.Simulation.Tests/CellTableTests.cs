// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Simulation.Spatial;
using Xunit;

namespace Carbon.Simulation.Tests;

/// <summary>Holds the grid's cell table to what a dictionary says, also where places run into each other.</summary>
public sealed class CellTableTests
{
    /// <summary>Cells come and go at random in a table that begins small: it grows, wraps around and closes its gaps.</summary>
    [Fact]
    public void SaysWhatADictionarySays()
    {
        Random random = new(20261229);
        CellTable<int> table = new(4);
        Dictionary<ulong, int> expected = [];
        for (int step = 0; step < 60_000; step++)
        {
            // The number of cells swells and shrinks, so that both a full and an emptied table are gone through.
            bool isSwelling = step / 5_000 % 2 == 0;
            ulong key = new CellCoord(random.Next(-24, 24), random.Next(-24, 24)).HashKey;
            if (random.Next(10) < (isSwelling ? 7 : 3))
            {
                table.Set(key, step);
                expected[key] = step;
            }
            else
            {
                table.Remove(key);
                _ = expected.Remove(key);
            }

            ulong asked = new CellCoord(random.Next(-24, 24), random.Next(-24, 24)).HashKey;
            Assert.Equal(expected.TryGetValue(asked, out int value), table.TryGet(asked, out int found));
            Assert.Equal(value, found);
        }

        Assert.Equal(expected.Count, table.Count);
        foreach (KeyValuePair<ulong, int> pair in expected)
        {
            Assert.True(table.TryGet(pair.Key, out int found));
            Assert.Equal(pair.Value, found);
        }
    }

    /// <summary>Keys that all want the last place lie one after another from the start, and are found after one leaves.</summary>
    [Fact]
    public void FindsThoseThatWrappedAroundOnceTheFirstIsGone()
    {
        CellTable<int> table = new(16);
        ulong[] keys = [0xF000_0000_0000_0001UL, 0xF000_0000_0000_0002UL, 0xF000_0000_0000_0003UL, 0x0000_0000_0000_0004UL];
        for (int i = 0; i < keys.Length; i++)
        {
            table.Set(keys[i], i);
        }

        table.Remove(keys[0]);

        Assert.False(table.TryGet(keys[0], out _));
        for (int i = 1; i < keys.Length; i++)
        {
            Assert.True(table.TryGet(keys[i], out int found));
            Assert.Equal(i, found);
        }
    }

    /// <summary>The cell whose key marks a free place is never there, and can't be given a value.</summary>
    [Fact]
    public void TheKeyOfAFreePlaceIsNoCell()
    {
        CellTable<int> table = new(16);
        ulong free = new CellCoord(int.MinValue, int.MinValue).HashKey;

        Assert.False(table.TryGet(free, out _));
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => table.Set(free, 1));
        table.Remove(free);
        Assert.Equal(0, table.Count);
    }
}
