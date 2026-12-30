// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Application.World.Commands;

/// <summary>Where the act of a command is aimed.</summary>
internal enum ActPlace : byte
{
    /// <summary>The player's own place: the command names no tile.</summary>
    Self = 0,

    /// <summary>The tile the command names.</summary>
    Tile = 1,

    /// <summary>The first tile of the command's list.</summary>
    FirstTile = 2,
}
