// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Buffers.Binary;
using Carbon.Primitives.Random;

namespace Carbon.Economy.Tower;

/// <summary>
/// Random stream of a floor's pay: it belongs to the character and the floor alone, under a key that outlives a restart,
/// so trying again changes nothing (ADR-225 D5).
/// </summary>
public static class TowerPayRoller
{
    /// <summary>Creates the stream of one floor of one character.</summary>
    /// <param name="key">A secret the server keeps over restarts.</param>
    /// <param name="character">The character.</param>
    /// <param name="floor">The floor.</param>
    public static DeterministicRandom CreateRandom(GameplayKey key, Guid character, int floor)
    {
        Span<byte> id = stackalloc byte[16];
        _ = character.TryWriteBytes(id);
        return key.CreateRandom(
            GameplayDomain.Tower,
            BinaryPrimitives.ReadUInt64LittleEndian(id),
            BinaryPrimitives.ReadUInt64LittleEndian(id[8..]),
            (ulong)floor);
    }
}
