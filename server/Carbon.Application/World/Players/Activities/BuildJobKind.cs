// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Application.World.Players.Activities;

/// <summary>What a player's build job is doing.</summary>
internal enum BuildJobKind : byte
{
    None = 0,
    Construct = 1,
    Deconstruct = 2,
    Repair = 3,
}
