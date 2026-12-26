// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Data.Common;
using Carbon.Social;

namespace Carbon.Infrastructure.Persistence.Sql;

/// <summary>Reads what a list of friends, members or applicants shows of a saved character, joined beside its own row.</summary>
internal static class CharacterStandingColumns
{
    /// <summary>Reads power and class; a character that is not saved has the floor and no class (255).</summary>
    public static (ulong Power, byte ClassId) Read(DbDataReader reader, int power, int classId) =>
        (reader.IsDBNull(power)
            ? CharacterPower.Floor
            : (ulong)Math.Max((long)CharacterPower.Floor, reader.Number(power)),
        reader.IsDBNull(classId)
            ? (byte)255
            : (byte)Math.Clamp(reader.Number(classId), 0, 255));

    /// <summary>Reads power, class and when the character was last online, in Unix seconds (0 when never).</summary>
    public static (ulong Power, byte ClassId, long LastOnlineUnixSeconds) Read(DbDataReader reader, int power, int classId, int lastOnline)
    {
        (ulong held, byte of) = Read(reader, power, classId);
        long seenMs = reader.IsDBNull(lastOnline)
            ? 0L
            : Math.Max(0L, reader.Number(lastOnline));
        return (held, of, seenMs / 1000L);
    }
}
