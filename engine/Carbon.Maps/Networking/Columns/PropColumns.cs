// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Contracts.Maps.Chunks.S2C;
using Carbon.Maps.Props;
using Carbon.Maps.Props.Growth;
using Carbon.Maps.Streaming.Changes;

namespace Carbon.Maps.Networking.Columns;

/// <summary>The changed props of a chunk on the wire.</summary>
internal sealed class PropColumns
{
    private int _count;
    private ushort[] _indices = [];
    private float[] _durabilities = [];
    private bool[] _destroyed = [];
    private byte[] _growthStages = [];

    public void Fill(PropChanges props)
    {
        _count = props.StateEntries.Count;
        if (_indices.Length < _count)
        {
            int capacity = ColumnCapacity.For(_count);
            _indices = new ushort[capacity];
            _durabilities = new float[capacity];
            _destroyed = new bool[capacity];
            _growthStages = new byte[capacity];
        }

        int i = 0;
        foreach (KeyValuePair<int, PropDestructibility> prop in props.StateEntries)
        {
            _indices[i] = (ushort)prop.Key;
            _durabilities[i] = prop.Value.CurrentDurability;
            _destroyed[i] = prop.Value.IsDestroyed;
            _growthStages[i] = (byte)props.GrowthStageAt(prop.Key);
            i++;
        }
    }

    public void ApplyTo(FetchMapChunkReply target)
    {
        target.PropIndices = _indices.AsMemory(0, _count);
        target.PropDurabilities = _durabilities.AsMemory(0, _count);
        target.PropDestroyed = _destroyed.AsMemory(0, _count);
        target.PropGrowthStages = _growthStages.AsMemory(0, _count);
    }

    public static void Clear(FetchMapChunkReply target)
    {
        target.PropIndices = ReadOnlyMemory<ushort>.Empty;
        target.PropDurabilities = ReadOnlyMemory<float>.Empty;
        target.PropDestroyed = ReadOnlyMemory<bool>.Empty;
        target.PropGrowthStages = ReadOnlyMemory<byte>.Empty;
    }

    public void ResetForPool()
    {
        _count = 0;
        if (_indices.Length > ChunkDeltaColumns.MaxRetainedCapacity)
        {
            _indices = [];
            _durabilities = [];
            _destroyed = [];
            _growthStages = [];
        }
    }

    public static void ReadFrom(FetchMapChunkReply packet, PropChanges props)
    {
        ReadOnlySpan<ushort> indices = packet.PropIndices.Span;
        ReadOnlySpan<float> durabilities = packet.PropDurabilities.Span;
        ReadOnlySpan<bool> destroyed = packet.PropDestroyed.Span;
        ReadOnlySpan<byte> growthStages = packet.PropGrowthStages.Span;
        if (durabilities.Length != indices.Length || destroyed.Length != indices.Length || growthStages.Length != indices.Length)
        {
            throw new ArgumentException("Prop array lengths in FetchMapChunkReply must match PropIndices.", nameof(packet));
        }

        for (int i = 0; i < indices.Length; i++)
        {
            if (!LocalTile.TryGet(indices[i], out int x, out int y))
            {
                continue;
            }

            float durability = MathF.Max(0f, durabilities[i]);
            bool gone = destroyed[i] || durability <= 0f;
            PropDestructibility state = PropDestructibility.Remaining(gone ? 0f : durability, gone);
            TreeGrowthStage stage = (TreeGrowthStage)growthStages[i];
            if (stage is not (TreeGrowthStage.Mature or TreeGrowthStage.Stump or TreeGrowthStage.Sapling or TreeGrowthStage.Young))
            {
                stage = TreeGrowthStage.Mature;
            }

            // The client keeps no growth timers or tree types: the server replicates every stage change.
            props.SetPropState(x, y, state, 0UL, new TreeGrowth(stage, MapPropKind.None));
        }
    }
}
