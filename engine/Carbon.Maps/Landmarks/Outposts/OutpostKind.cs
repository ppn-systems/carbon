// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Maps.Landmarks.Outposts;

/// <summary>What holds a place of the open land (ADR-205 D1). The names are the ids in <c>outposts.json</c> and <c>/locate</c>.</summary>
public enum OutpostKind : byte
{
    /// <summary>A camp of gnolls behind stakes.</summary>
    GnollCamp = 0,

    /// <summary>A broken watchtower held by the dead.</summary>
    BrokenWatchtower = 1,

    /// <summary>An altar of ash held by a cult.</summary>
    AshenAltar = 2,
}
