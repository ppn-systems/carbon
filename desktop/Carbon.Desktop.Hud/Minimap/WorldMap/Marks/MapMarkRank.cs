// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Hud.Minimap.WorldMap.Marks;

/// <summary>Which mark lies on which: the higher rank is drawn on top and its name is placed first.</summary>
internal enum MapMarkRank : byte
{
    Monster,
    Folk,
    Pin,
    OwnPlace,
    Village,
    Party,
    Boss,
    Goal,
    Chosen,
    Hero,
}
