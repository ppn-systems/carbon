// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Social;

/// <summary>The power friends and guilds show of a character.</summary>
public static class CharacterPower
{
    /// <summary>The lowest power a character is shown with.</summary>
    public const ulong Floor = 100UL;

    /// <summary>Gets the power shown for a character who has <paramref name="power"/>.</summary>
    public static ulong Shown(ulong power) => Math.Max(Floor, power);
}
