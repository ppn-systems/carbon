// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.World.Exploration;
using Carbon.Maps.Props;

namespace Carbon.Desktop.Rendering.World.Props;

/// <summary>
/// ADR-126: a shrine the player prayed at today sleeps until the next UTC day. It is drawn dimmed and gives no light.
/// </summary>
internal static class SpentShrines
{
    /// <summary>The brightness of a sleeping shrine's own shapes, its rune with them.</summary>
    public const float Brightness = 0.6f;

    /// <summary>Gets whether <paramref name="prop"/> is a shrine that sleeps.</summary>
    public static bool Holds(in ShrineView spent, in MapProp prop, float tileSize) =>
        prop.Type == MapPropKind.AncientShrine &&
        spent.IsSpent((int)MathF.Floor(prop.WorldPositionX / tileSize), (int)MathF.Floor(prop.WorldPositionY / tileSize));
}
