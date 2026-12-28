// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Maps.Landmarks.Outposts;

/// <summary>What the server is to do with a garrison now.</summary>
public enum OutpostMove : byte
{
    /// <summary>Nothing.</summary>
    None = 0,

    /// <summary>Raise the garrison.</summary>
    Raise = 1,

    /// <summary>Take the garrison away unseen.</summary>
    Withdraw = 2,
}
