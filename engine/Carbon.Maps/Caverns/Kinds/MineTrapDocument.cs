// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Maps.Caverns.Kinds;

/// <summary>What a floor trap does to who steps on it.</summary>
internal sealed class MineTrapDocument
{
    public string? Prop { get; init; }

    public string? Status { get; init; }

    public float Seconds { get; init; }

    /// <summary>The share of the tier's trap damage this trap takes.</summary>
    public float Damage { get; init; }
}
