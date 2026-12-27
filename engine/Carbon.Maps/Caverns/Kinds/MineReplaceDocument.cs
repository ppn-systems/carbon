// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Maps.Caverns.Kinds;

/// <summary>An ore this kind shows in place of another.</summary>
internal sealed class MineReplaceDocument
{
    public string? From { get; init; }

    public string? To { get; init; }

    public int MinTier { get; init; }
}
