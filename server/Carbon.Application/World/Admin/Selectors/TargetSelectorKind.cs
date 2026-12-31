// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Application.World.Admin.Selectors;

/// <summary>Target selector categories compatible with Minecraft command syntax.</summary>
public enum TargetSelectorKind : byte
{
    /// <summary><c>@s</c> — the player executing the command.</summary>
    Self = 0,

    /// <summary><c>@p</c> — the nearest player to the origin (or command caller).</summary>
    NearestPlayer = 1,

    /// <summary><c>@a</c> — all matching online players.</summary>
    AllPlayers = 2,

    /// <summary><c>@r</c> — a random online player.</summary>
    RandomPlayer = 3,

    /// <summary><c>@e</c> — matching entities (players and/or monsters).</summary>
    Entities = 4,
}
