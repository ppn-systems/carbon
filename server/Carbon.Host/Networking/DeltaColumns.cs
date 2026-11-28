// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.World;

namespace Carbon.Host.Networking;

/// <summary>One set of exact-length <c>EntityDeltaBatch</c> columns.</summary>
internal sealed class DeltaColumns
{
    private DeltaColumns()
    {
        this.Ids = [];
        this.PositionsX = [];
        this.PositionsY = [];
        this.VelocitiesX = [];
        this.VelocitiesY = [];
        this.Healths = [];
    }

    internal DeltaColumns(int count)
    {
        this.Ids = new ulong[count];
        this.PositionsX = new float[count];
        this.PositionsY = new float[count];
        this.VelocitiesX = new float[count];
        this.VelocitiesY = new float[count];
        this.Healths = new float[count];
    }

    /// <summary>The shared, never-written columns of an empty batch.</summary>
    public static DeltaColumns Empty { get; } = new();

    public int Count => this.Ids.Length;

    public ulong[] Ids { get; }

    public float[] PositionsX { get; }

    public float[] PositionsY { get; }

    public float[] VelocitiesX { get; }

    public float[] VelocitiesY { get; }

    public float[] Healths { get; }

    internal void CopyFrom(ReadOnlySpan<EntityDeltaEntry> entries)
    {
        for (int i = 0; i < entries.Length; i++)
        {
            ref readonly EntityDeltaEntry e = ref entries[i];
            this.Ids[i] = e.NetworkId;
            this.PositionsX[i] = e.PositionX;
            this.PositionsY[i] = e.PositionY;
            this.VelocitiesX[i] = e.VelocityX;
            this.VelocitiesY[i] = e.VelocityY;
            this.Healths[i] = e.CurrentHealth;
        }
    }
}
