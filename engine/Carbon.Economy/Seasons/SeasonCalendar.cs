// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Carbon.Contracts.Common.Seasons;
using Carbon.Primitives.Validation;

namespace Carbon.Economy.Seasons;

/// <summary>
/// The validated event calendar of <c>seasons.json</c> (ADR-109 D1, D2). Days are Vietnam days (UTC+7, no daylight
/// saving); the lunar dates are written out, not computed. Windows are sorted and never overlap.
/// </summary>
public sealed class SeasonCalendar
{
    /// <summary>Server-only config file name.</summary>
    public const string FileName = "seasons.json";

    /// <summary>Vietnam's offset from UTC.</summary>
    public static readonly TimeSpan VietnamOffset = TimeSpan.FromHours(7);

    private readonly SeasonWindow[] _windows;

    private SeasonCalendar(SeasonWindow[] windows, float tokenDropChance, int tokenLevelGap)
    {
        _windows = windows;
        this.TokenDropChance = tokenDropChance;
        this.TokenLevelGap = tokenLevelGap;
    }

    /// <summary>Gets the windows, earliest first.</summary>
    public ReadOnlySpan<SeasonWindow> Windows => _windows;

    /// <summary>Gets the chance that a same-level kill also drops a token.</summary>
    public float TokenDropChance { get; }

    /// <summary>Gets how many stages below the player a monster may be and still drop a token.</summary>
    public int TokenLevelGap { get; }

    /// <summary>Parses and validates a <c>seasons.json</c> document.</summary>
    /// <exception cref="InvalidDataException">Thrown when the document is malformed, or two events overlap.</exception>
    public static SeasonCalendar LoadFromJson(string json)
    {
        SeasonCalendarDocument document = RuleDocumentReader.Read(json, SeasonJsonContext.Default.SeasonCalendarDocument, "seasons.json");

        if (document.TokenDropChance is not (> 0f and <= 1f) || document.TokenLevelGap < 0 || document.Events.Count == 0)
        {
            throw new InvalidDataException("seasons.json needs tokenDropChance in (0, 1], tokenLevelGap >= 0 and at least one event.");
        }

        List<SeasonWindow> windows = new(document.Events.Count);
        foreach (SeasonDateEntry entry in document.Events)
        {
            if (!SeasonCodes.TryParse(entry.Season, out SeasonKind season) || season == SeasonKind.None)
            {
                throw new InvalidDataException($"seasons.json names unknown season '{entry.Season}'.");
            }

            long start = Midnight(entry.Start, 0);
            long end = Midnight(entry.End, 1);
            if (end <= start)
            {
                throw new InvalidDataException($"seasons.json '{entry.Season}' ends before it starts ({entry.Start}).");
            }

            windows.Add(new SeasonWindow(season, start, end));
        }

        windows.Sort(static (a, b) => a.StartUnix.CompareTo(b.StartUnix));
        for (int i = 1; i < windows.Count; i++)
        {
            if (windows[i].StartUnix < windows[i - 1].EndUnix)
            {
                throw new InvalidDataException($"seasons.json events '{windows[i - 1].Season}' and '{windows[i].Season}' overlap.");
            }
        }

        return new SeasonCalendar([.. windows], document.TokenDropChance, document.TokenLevelGap);
    }

    /// <summary>Gets the window running at <paramref name="unixSeconds"/>. Allocation-free.</summary>
    public bool TryGetActive(long unixSeconds, out SeasonWindow window)
    {
        for (int i = 0; i < _windows.Length; i++)
        {
            if (unixSeconds >= _windows[i].StartUnix && unixSeconds < _windows[i].EndUnix)
            {
                window = _windows[i];
                return true;
            }
        }

        window = default;
        return false;
    }

    /// <summary>Whether a kill counts for a token: the monster is not too far below the player.</summary>
    public bool CountsForToken(int monsterLevel, int attackerStage) => monsterLevel + this.TokenLevelGap >= attackerStage;

    /// <summary>Whether a kill that counts drops a token for this draw.</summary>
    /// <param name="draw">A uniform draw in [0, 1).</param>
    public bool DropsToken(float draw) => draw < this.TokenDropChance;

    private static long Midnight(string day, int addDays) =>
        DateOnly.TryParseExact(day, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateOnly date)
            ? new DateTimeOffset(date.AddDays(addDays).ToDateTime(TimeOnly.MinValue), VietnamOffset).ToUnixTimeSeconds()
            : throw new InvalidDataException($"seasons.json day '{day}' is not yyyy-MM-dd.");
}
