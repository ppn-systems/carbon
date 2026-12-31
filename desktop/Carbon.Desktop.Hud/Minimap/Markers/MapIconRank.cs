// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Hud.Minimap.WorldMap.Marks;

namespace Carbon.Desktop.Hud.Minimap.Markers;

/// <summary>The rank of an icon's kind, the same on the minimap and on the World Map.</summary>
internal static class MapIconRank
{
    /// <summary>Gets the rank an icon of <paramref name="kind"/> is drawn at.</summary>
    public static MapMarkRank Of(MinimapIconKind kind)
    {
        if (kind is MinimapIconKind.Monster or MinimapIconKind.MonsterElite or MinimapIconKind.MonsterBoss)
        {
            return MapMarkRank.Monster;
        }

        // Every icon that is no figure is the sign of a place.
        return kind is MinimapIconKind.Trader or MinimapIconKind.Blacksmith or MinimapIconKind.Npc or MinimapIconKind.Player or
            MinimapIconKind.WanderingTrader
            ? MapMarkRank.Folk
            : MapMarkRank.Village;
    }
}
