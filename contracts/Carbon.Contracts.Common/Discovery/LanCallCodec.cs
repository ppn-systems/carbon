// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Buffers;
using System.Buffers.Binary;
using System.Text;
using System.Text.Unicode;

namespace Carbon.Contracts.Common.Discovery;

/// <summary>
/// The bytes of a <see cref="LanCall"/>: a mark of four bytes, the wire version, the port, how many are in, how many may
/// be, the length of the name and the name in UTF-8, numbers little-endian. The layout holds across wire versions, so that
/// a world of another version can be named and refused (ADR-203 D11). What arrives is from a stranger: reading never
/// throws, never takes a length it was told before it has checked it, and takes nothing but a whole call.
/// </summary>
public static class LanCallCodec
{
    private static ReadOnlySpan<byte> Mark => "CRBL"u8;

    /// <summary>Writes <paramref name="call"/> into <paramref name="into"/>, which holds <see cref="LanCall.MaxBytes"/>.</summary>
    /// <returns>How many bytes were written.</returns>
    public static int Write(in LanCall call, Span<byte> into)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(into.Length, LanCall.MaxBytes);
        Mark.CopyTo(into);
        BinaryPrimitives.WriteUInt16LittleEndian(into[4..], call.WireVersion);
        BinaryPrimitives.WriteUInt16LittleEndian(into[6..], call.Port);
        into[8] = call.Players;
        into[9] = call.Capacity;
        int length = LanCallName.Write(call.Name, into.Slice(LanCall.HeaderBytes, LanCall.MaxNameBytes));
        into[10] = (byte)length;
        return LanCall.HeaderBytes + length;
    }

    /// <summary>Reads <paramref name="datagram"/>; <see langword="false"/> for anything that is not one whole, sound call.</summary>
    public static bool TryRead(ReadOnlySpan<byte> datagram, out LanCall call)
    {
        call = default;
        if (datagram.Length < LanCall.HeaderBytes || datagram.Length > LanCall.MaxBytes || !datagram.StartsWith(Mark))
        {
            return false;
        }

        ushort version = BinaryPrimitives.ReadUInt16LittleEndian(datagram[4..]);
        ushort port = BinaryPrimitives.ReadUInt16LittleEndian(datagram[6..]);
        byte players = datagram[8];
        byte capacity = datagram[9];
        if (port == 0 || players == 0 || players > capacity || capacity > LanCall.MaxCapacity
            || datagram.Length != LanCall.HeaderBytes + datagram[10]
            || !TryReadName(datagram[LanCall.HeaderBytes..], out string name))
        {
            return false;
        }

        call = new LanCall(version, name, port, players, capacity);
        return true;
    }

    private static bool TryReadName(ReadOnlySpan<byte> bytes, out string name)
    {
        name = string.Empty;
        Span<char> text = stackalloc char[LanCall.MaxNameBytes];
        if (Utf8.ToUtf16(bytes, text, out _, out int length, replaceInvalidSequences: false) != OperationStatus.Done)
        {
            return false;
        }

        foreach (Rune character in text[..length].EnumerateRunes())
        {
            if (!LanCallName.Allows(character))
            {
                return false;
            }
        }

        name = new string(text[..length]);
        return true;
    }
}
