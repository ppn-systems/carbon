// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Buffers.Binary;
using System.Text;
using Carbon.Maps.Data;

namespace Carbon.Maps.Streaming.Stored;

/// <summary>
/// Reads a stored chunk front to back. It is the one place that finds a chunk cut short and a tile index out of range.
/// </summary>
/// <param name="data">The blob.</param>
internal ref struct ChunkReader(ReadOnlySpan<byte> data)
{
    private ReadOnlySpan<byte> _rest = data;

    public readonly bool IsAtEnd => _rest.IsEmpty;

    public byte Byte() => this.Take(1)[0];

    public ushort UInt16() => BinaryPrimitives.ReadUInt16LittleEndian(this.Take(2));

    public int Int32() => BinaryPrimitives.ReadInt32LittleEndian(this.Take(4));

    public uint UInt32() => BinaryPrimitives.ReadUInt32LittleEndian(this.Take(4));

    public long Int64() => BinaryPrimitives.ReadInt64LittleEndian(this.Take(8));

    public ulong UInt64() => BinaryPrimitives.ReadUInt64LittleEndian(this.Take(8));

    public float Single() => BinaryPrimitives.ReadSingleLittleEndian(this.Take(4));

    public Guid Guid() => new(this.Take(16));

    public string Ascii(int length) => Encoding.ASCII.GetString(this.Take(length));

    /// <summary>Reads the local index of a tile.</summary>
    public int TileIndex()
    {
        int index = this.UInt16();
        return index < Chunk2D.Size * Chunk2D.Size ? index : throw new FormatException("Chunk delta tile index out of range.");
    }

    private ReadOnlySpan<byte> Take(int length)
    {
        if (_rest.Length < length)
        {
            throw new FormatException("Truncated chunk delta.");
        }

        ReadOnlySpan<byte> taken = _rest[..length];
        _rest = _rest[length..];
        return taken;
    }
}
