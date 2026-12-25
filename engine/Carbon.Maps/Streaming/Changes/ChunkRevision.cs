// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Maps.Streaming.Changes;

/// <summary>
/// The revision of a chunk's changes. Only the parts that are sent are given it, so only a change a client sees raises it.
/// </summary>
internal sealed class ChunkRevision
{
    public uint Value { get; private set; }

    public void Raise() => this.Value++;

    public void Restore(uint value) => this.Value = value;
}
