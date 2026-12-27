// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using BenchmarkDotNet.Attributes;
using Carbon.Contracts.Entities.Presence.S2C;

namespace Carbon.Benchmarks;

/// <summary>Serialize / deserialize of <see cref="EntityDeltaBatchEvent"/>, the per-tick S2C snapshot.</summary>
[MemoryDiagnoser]
public class EntityDeltaBatchBenchmarks : IDisposable
{
    private EntityDeltaBatchEvent _packet = null!;
    private byte[] _bytes = null!;

    /// <summary>Visible entities in the batch.</summary>
    [Params(16, 128)]
    public int VisibleEntities { get; set; }

    /// <summary>Builds a batch and its serialized bytes.</summary>
    [GlobalSetup]
    public void Setup()
    {
        int count = this.VisibleEntities;
        ulong[] networkIds = new ulong[count];
        float[] positionsX = new float[count];
        float[] positionsY = new float[count];
        float[] velocitiesX = new float[count];
        float[] velocitiesY = new float[count];
        float[] currentHealths = new float[count];
        float[] jumpHeights = new float[count];
        for (int i = 0; i < count; i++)
        {
            networkIds[i] = 1000UL + (ulong)i;
            positionsX[i] = i * 1.5f;
            positionsY[i] = i * -2f;
            velocitiesX[i] = i * 0.25f;
            velocitiesY[i] = -i;
            currentHealths[i] = 100f - i;
        }

        _packet = new EntityDeltaBatchEvent
        {
            ServerTick = 900UL,
            LastProcessedClientTick = 42U,
            SelfPositionX = 10f,
            SelfPositionY = 20f,
            NetworkIds = networkIds,
            PositionsX = positionsX,
            PositionsY = positionsY,
            VelocitiesX = velocitiesX,
            VelocitiesY = velocitiesY,
            CurrentHealths = currentHealths,
            JumpHeights = jumpHeights,
        };
        _bytes = _packet.Serialize();
    }

    /// <summary>Releases the packet; BenchmarkDotNet disposes the instance after its run.</summary>
    public void Dispose()
    {
        this.Dispose(true);
        GC.SuppressFinalize(this);
    }

    /// <summary>Releases the packet. BenchmarkDotNet needs an unsealed class, hence the dispose pattern.</summary>
    /// <param name="disposing">Whether managed state is released.</param>
    protected virtual void Dispose(bool disposing)
    {
        if (disposing)
        {
            _packet?.Dispose();
        }
    }

    /// <summary>Serializes the batch to a new byte array.</summary>
    [Benchmark]
    public byte[] Serialize() => _packet.Serialize();

    /// <summary>Deserializes the batch from bytes.</summary>
    [Benchmark]
    public ulong Deserialize()
    {
        using EntityDeltaBatchEvent copy = EntityDeltaBatchEvent.Deserialize(_bytes);
        return copy.ServerTick;
    }
}
