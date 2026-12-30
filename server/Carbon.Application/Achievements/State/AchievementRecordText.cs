// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.Text;
using Carbon.Abstractions.Persistence.Progression;
using Carbon.Progression.Achievements;

namespace Carbon.Application.Achievements.State;

/// <summary>The stored text of a character's progress (ADR-108 D7): counters by name, earned ids and the title.</summary>
internal static class AchievementRecordText
{
    /// <summary>Reads a record; what this build does not know is skipped.</summary>
    public static AchievementProgress Read(AchievementCatalog catalog, CharacterAchievementRecord record)
    {
        Span<uint> counters = stackalloc uint[AchievementCatalog.CounterCount];
        counters.Clear();
        foreach (string pair in record.Counters.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            int at = pair.IndexOf('=', StringComparison.Ordinal);
            if (at > 0 &&
                Enum.TryParse(pair.AsSpan(0, at), out AchievementCounter counter) &&
                (int)counter < counters.Length &&
                uint.TryParse(pair.AsSpan(at + 1), NumberStyles.None, CultureInfo.InvariantCulture, out uint value))
            {
                counters[(int)counter] = value;
            }
        }

        return new AchievementProgress(catalog, counters, record.Earned.Split(';', StringSplitOptions.RemoveEmptyEntries), record.TitleId);
    }

    /// <summary>Writes a record.</summary>
    public static CharacterAchievementRecord Write(Guid characterId, ReadOnlySpan<uint> counts, string[] earnedIds, string titleId)
    {
        StringBuilder counters = new();
        for (int i = 0; i < counts.Length; i++)
        {
            if (counts[i] > 0U)
            {
                _ = counters.Append(CultureInfo.InvariantCulture, $"{(AchievementCounter)i}={counts[i]};");
            }
        }

        return new CharacterAchievementRecord(characterId, counters.ToString(), string.Join(';', earnedIds), titleId);
    }
}
