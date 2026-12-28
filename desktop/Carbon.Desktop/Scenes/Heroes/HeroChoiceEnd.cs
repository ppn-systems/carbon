// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Scenes.Heroes;

/// <summary>Where a choosing of a hero leads.</summary>
internal enum HeroChoiceEnd
{
    /// <summary>It goes on.</summary>
    None,

    /// <summary>The hero is in the world.</summary>
    Entered,

    /// <summary>The world would not make the new hero: back to its page.</summary>
    Refused,

    /// <summary>The world is left.</summary>
    Left,
}
