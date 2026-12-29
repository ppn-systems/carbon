// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Adventures.Fishing;

namespace Carbon.Simulation.Fishing;

/// <summary>What a fish's size is worth (ADR-209 D2), known to the server that gives it and to the client that says it.</summary>
public static class FishSizes
{
    /// <summary>Gets the pieces a catch of this size gives: a heavy fish is worth more, and fish still stack.</summary>
    public static int Pieces(FishSize size) => size switch
    {
        FishSize.Large => 2,
        FishSize.Giant => 3,
        FishSize.None or FishSize.Small or FishSize.Common or _ => 1,
    };

    /// <summary>Gets the size of a catch: one up from its weight's after a perfect contest, at most giant.</summary>
    public static FishSize Raised(FishSize size, bool perfect) =>
        perfect && size is > FishSize.None and < FishSize.Giant ? size + 1 : size;
}
