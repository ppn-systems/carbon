// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.App.Hud.Common.Toasts;

/// <summary>The banners of the top centre that come and go: the cards that may wait for room.</summary>
internal enum TopBanner
{
    LevelUp,
    WorldEvent,
    Achievement,

    /// <summary>The village just walked into; the last to be given room.</summary>
    Village,

    /// <summary>The land of the underworld just come into; there are no villages down there.</summary>
    Deep,
}
