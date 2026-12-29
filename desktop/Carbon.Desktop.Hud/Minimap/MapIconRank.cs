// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Hud.Minimap.WorldMap;

namespace Carbon.Desktop.Hud.Minimap;

/// <summary>The rank of an icon's kind, the same on the minimap and on the World Map.</summary>
internal static class MapIconRank
{
    /// <summary>Gets the rank an icon of <paramref name="kind"/> is drawn at.</summary>
    public static MapMarkRank Of(MinimapIconKind kind) => kind switch
    {
        MinimapIconKind.Monster or MinimapIconKind.MonsterElite or MinimapIconKind.MonsterBoss => MapMarkRank.Monster,
        MinimapIconKind.Village or MinimapIconKind.Shrine or MinimapIconKind.CaveEntrance or MinimapIconKind.CaveExit or
            MinimapIconKind.Airship or MinimapIconKind.Motherlode or MinimapIconKind.OutpostHeld or MinimapIconKind.OutpostFreed or
            MinimapIconKind.Inn or MinimapIconKind.Lighthouse or MinimapIconKind.HotSpring or MinimapIconKind.Shipwreck or
            MinimapIconKind.SunkenTemple => MapMarkRank.Village,
        MinimapIconKind.Trader or MinimapIconKind.Blacksmith or MinimapIconKind.Npc or MinimapIconKind.Player or
            MinimapIconKind.WanderingTrader => MapMarkRank.Folk,
        _ => MapMarkRank.Folk,
    };
}
