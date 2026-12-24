// Copyright (c) 2026 PPN Systems. All rights reserved.

using BenchmarkDotNet.Attributes;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;

namespace Carbon.Benchmarks;

/// <summary>Generating one chunk of the procedural world into a recycled instance, with its river regions and sites ready.</summary>
[MemoryDiagnoser]
public class ChunkGenerationBenchmarks
{
    private const int Side = 8;

    private readonly Chunk2D _chunk = new(0, 0);
    private ProceduralWorldGenerator _generator = null!;
    private int _next;

    /// <summary>Generates every chunk of the sampled square once.</summary>
    [GlobalSetup]
    public void Setup()
    {
        _generator = new ProceduralWorldGenerator(12345UL);
        for (int i = 0; i < Side * Side; i++)
        {
            _ = this.PopulateChunk();
        }
    }

    /// <summary>Terrain, landmarks and props of one chunk.</summary>
    [Benchmark]
    public int PopulateChunk()
    {
        _next = (_next + 1) % (Side * Side);
        _generator.PopulateChunk(_chunk, _next % Side, _next / Side);
        return _chunk.Props.Count;
    }
}
