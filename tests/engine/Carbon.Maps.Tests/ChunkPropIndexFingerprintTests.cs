// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.Numerics;
using System.Text;
using Carbon.Maps.Data;
using Carbon.Primitives.Hashing;
using Carbon.Primitives.Random;
using FluentAssertions;
using Xunit;

namespace Carbon.Maps.Tests;

/// <summary>
/// Every answer of a chunk's prop index after each step of a seeded run that adds, changes and removes props and reuses
/// the chunk, recorded before the index was a class of its own (prompt 332).
/// </summary>
public sealed class ChunkPropIndexFingerprintTests
{
    private const int Steps = 600;

    [Fact]
    public void SeededRun_OfPropEdits_MatchesTheRecordedIndex()
    {
        Chunk2D chunk = new(0, 0);
        DeterministicRandom rng = new(332UL);
        StringBuilder text = new();
        for (int step = 0; step < Steps; step++)
        {
            Act(chunk, ref rng);
            Write(text, chunk);
        }

        (chunk.Props.Count, Fnv1a64.Hash(Encoding.UTF8.GetBytes(text.ToString()))).Should().Be((2, 4846254943022393394UL));
    }

    private static void Act(Chunk2D chunk, ref DeterministicRandom rng)
    {
        int choice = rng.NextInt(0, 100);
        if (choice < 55 || chunk.Props.Count == 0)
        {
            chunk.Props.Add(Draw(ref rng));
        }
        else if (choice < 85)
        {
            int index = rng.NextInt(0, chunk.Props.Count);
            chunk.Props.Set(index, Change(chunk.Props[index], ref rng));
        }
        else if (choice < 98)
        {
            int column = rng.NextInt(0, 8);
            _ = chunk.Props.RemoveAll(p => (p.LocalTileX & 7) == column);
        }
        else
        {
            chunk.Reset(rng.NextInt(-5, 6), rng.NextInt(-5, 6));
        }
    }

    // A few tiles, so props share them; some stand outside the chunk, as a cavern's or a delta's may.
    private static MapProp Draw(ref DeterministicRandom rng)
    {
        MapPropKind kind = (MapPropKind)rng.NextInt(1, 35);
        int x = rng.NextInt(0, 12) == 0 ? rng.NextInt(-2, 35) : rng.NextInt(4, 12);
        int y = rng.NextInt(0, 12) == 0 ? rng.NextInt(-2, 35) : rng.NextInt(4, 12);
        float radius = rng.NextFloat(8f, 24f);
        bool solid = rng.NextInt(0, 3) != 0;
        return MapProp.Create(
            kind,
            new PropSite((x, y), new Vector2(x * 16f, y * 16f)),
            radius,
            solid,
            new PropColors(Primary: 0x11223344U, Secondary: 0x55667788U),
            rng.NextFloat(0.9f, 1.1f));
    }

    private static MapProp Change(in MapProp prop, ref DeterministicRandom rng) => rng.NextInt(0, 4) switch
    {
        0 => prop.WithRemaining(0f, isDestroyed: true, prop.GrowthStage),
        1 => prop.WithRemaining(rng.NextFloat(1f, 80f), isDestroyed: false, prop.GrowthStage),
        2 => prop with { GrowthStage = (TreeGrowthStage)rng.NextInt(0, 3) },
        _ => Draw(ref rng),
    };

    private static void Write(StringBuilder text, Chunk2D chunk)
    {
        CultureInfo culture = CultureInfo.InvariantCulture;
        _ = text.Append(culture, $"chunk {chunk.ChunkX},{chunk.ChunkY}\n");
        foreach (MapProp p in chunk.Props)
        {
            _ = text.Append(culture, $"{p.Type} {p.LocalTileX},{p.LocalTileY} {p.Destructibility.CurrentDurability} {p.HasCollision} {p.GrowthStage}\n");
        }

        for (int y = -1; y <= Chunk2D.Size; y++)
        {
            for (int x = -1; x <= Chunk2D.Size; x++)
            {
                _ = text.Append(culture, $"{chunk.Props.FindIndexAt(x, y)}{(chunk.Props.HasSolidAt(x, y) ? 's' : '.')}{(chunk.Props.HasActiveAt(x, y) ? 'a' : '.')}");
            }
        }

        foreach (PropCircle circle in chunk.Props.SolidCircles)
        {
            _ = text.Append(culture, $" {BitConverter.SingleToInt32Bits(circle.Center.X)}:{BitConverter.SingleToInt32Bits(circle.Center.Y)}:{circle.Radius}");
        }

        _ = text.Append('\n');
    }
}
