// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Maps.Days;

/// <summary>
/// Who must lie in bed for a night to pass, and when it is due (ADR-203 D8). One player alone asks for the night (ADR-200
/// D5); two or more press nothing, and the night passes once every one of them has stayed abed for a moment.
/// </summary>
public static class SharedNightRules
{
    /// <summary>How long after the last one lies down anybody can still get up.</summary>
    public const int StirSeconds = 5;

    /// <summary>Whether two or more play and every one of them lies abed and may sleep.</summary>
    /// <param name="players">How many play in the host, over all its worlds.</param>
    /// <param name="abed">How many of them lie abed and may sleep.</param>
    public static bool IsEverybodyAbed(int players, int abed) => players >= 2 && abed >= players;

    /// <summary>Whether a sleep that is falling goes on: nobody who counts is up.</summary>
    /// <param name="players">How many play in the host, over all its worlds.</param>
    /// <param name="abed">How many of them lie abed and may sleep.</param>
    public static bool Holds(int players, int abed) => abed >= (players >= 2 ? players : 1);

    /// <summary>Whether everybody has stayed abed long enough.</summary>
    /// <param name="ticksAbed">For how many ticks in a row everybody has lain abed.</param>
    /// <param name="tickRate">World ticks per second.</param>
    public static bool IsDue(int ticksAbed, ushort tickRate) => ticksAbed >= StirSeconds * tickRate;
}
