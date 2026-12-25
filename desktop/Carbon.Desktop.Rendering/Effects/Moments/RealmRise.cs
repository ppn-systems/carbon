// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.Effects.Moments;

/// <summary>
/// The one rule of a breakthrough on screen: a realm seen before and now higher. The first sight of a player announces
/// nothing, whatever their realm.
/// </summary>
internal static class RealmRise
{
    /// <summary>Gets whether <paramref name="tier"/> is a rise from <paramref name="seen"/>; 0 means never seen.</summary>
    public static bool Is(byte seen, byte tier) => seen != 0 && tier > seen;
}
