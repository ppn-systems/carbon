// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Items.Creative;

/// <summary>What became of an add to the bag.</summary>
public enum CreativeAdd
{
    /// <summary>There is no such item.</summary>
    UnknownItem,

    /// <summary>Not one unit found a place.</summary>
    NoRoom,

    /// <summary>All of it went in, or as much as fitted.</summary>
    Added,
}
