// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Buffers.Binary;
using System.Text;

namespace Carbon.Maps.Streaming.Stored;

/// <summary>Writes a stored chunk front to back, little-endian, so no section counts bytes.</summary>
/// <param name="buffer">The blob, already at its full size.</param>
internal ref struct ChunkWriter(Span<byte> buffer)
{
    private Span<byte> _rest = buffer;

    public void Byte(byte value) => this.Take(1)[0] = value;

    public void Bool(bool value) => this.Byte(value ? (byte)1 : (byte)0);

    public void UInt16(ushort value) => BinaryPrimitives.WriteUInt16LittleEndian(this.Take(2), value);

    public void Int32(int value) => BinaryPrimitives.WriteInt32LittleEndian(this.Take(4), value);

    public void UInt32(uint value) => BinaryPrimitives.WriteUInt32LittleEndian(this.Take(4), value);

    public void Int64(long value) => BinaryPrimitives.WriteInt64LittleEndian(this.Take(8), value);

    public void UInt64(ulong value) => BinaryPrimitives.WriteUInt64LittleEndian(this.Take(8), value);

    public void Single(float value) => BinaryPrimitives.WriteSingleLittleEndian(this.Take(4), value);

    public void Guid(Guid value) => _ = value.TryWriteBytes(this.Take(16));

    public void Ascii(string value) => _ = Encoding.ASCII.GetBytes(value, this.Take(value.Length));

    private Span<byte> Take(int length)
    {
        Span<byte> taken = _rest[..length];
        _rest = _rest[length..];
        return taken;
    }
}
