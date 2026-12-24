// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Globalization;

namespace Carbon.Desktop.Hud.Banners;

/// <summary>The <c>m:ss</c> form of a loot countdown (ADR-122).</summary>
internal static class LootTime
{
    /// <summary>Formats <paramref name="seconds"/>; allocates, so call it only when the second changes.</summary>
    public static string Format(int seconds) =>
        string.Create(CultureInfo.InvariantCulture, $"{seconds / 60}:{seconds % 60:00}");
}
