// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Data.Common;
using System.Globalization;
using Carbon.Social;

namespace Carbon.Infrastructure.Persistence.Sql;

/// <summary>Reads what a list of friends, members or applicants shows of a saved character, joined beside its own row.</summary>
internal static class CharacterStandingColumns
{
    /// <summary>Reads power and class; a character that is not saved has the floor and no class (255).</summary>
    public static (ulong Power, byte ClassId) Read(DbDataReader reader, int power, int classId) =>
        (reader.IsDBNull(power)
            ? CharacterPower.Floor
            : (ulong)Math.Max((long)CharacterPower.Floor, Convert.ToInt64(reader.GetValue(power), CultureInfo.InvariantCulture)),
        reader.IsDBNull(classId)
            ? (byte)255
            : (byte)Math.Clamp(Convert.ToInt32(reader.GetValue(classId), CultureInfo.InvariantCulture), 0, 255));

    /// <summary>Reads power, class and when the character was last online, in Unix seconds (0 when never).</summary>
    public static (ulong Power, byte ClassId, long LastOnlineUnixSeconds) Read(DbDataReader reader, int power, int classId, int lastOnline)
    {
        (ulong held, byte of) = Read(reader, power, classId);
        long seenMs = reader.IsDBNull(lastOnline)
            ? 0L
            : Math.Max(0L, Convert.ToInt64(reader.GetValue(lastOnline), CultureInfo.InvariantCulture));
        return (held, of, seenMs / 1000L);
    }
}
