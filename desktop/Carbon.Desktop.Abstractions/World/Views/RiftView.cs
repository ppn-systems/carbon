// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Adventures.Rifts;

namespace Carbon.Desktop.Abstractions.World.Views;

/// <summary>
/// The party rift as the server last told it (ADR-106): the player's limits from the latest reply, and the offer, run or
/// result from the latest push. The client decides none of it.
/// </summary>
public readonly record struct RiftView
{
    /// <summary>Gets the state of the own offer or run.</summary>
    public RiftPhase Phase { get; init; }

    /// <summary>Gets why it ended.</summary>
    public RiftEndReason EndReason { get; init; }

    /// <summary>Gets why the latest command was refused.</summary>
    public RiftError Error { get; init; }

    /// <summary>Gets the tier.</summary>
    public byte Tier { get; init; }

    /// <summary>Gets the monster level of the tier.</summary>
    public byte Level { get; init; }

    /// <summary>Gets the first rule.</summary>
    public RiftModifier FirstModifier { get; init; }

    /// <summary>Gets the second rule.</summary>
    public RiftModifier SecondModifier { get; init; }

    /// <summary>Gets the room being fought, 1 to 4.</summary>
    public byte Room { get; init; }

    /// <summary>Gets the monsters still alive in the room.</summary>
    public byte MonstersLeft { get; init; }

    /// <summary>Gets the seconds left to agree, or on the run's clock.</summary>
    public ushort SecondsLeft { get; init; }

    /// <summary>Gets whether the player's limits have arrived.</summary>
    public bool HasProgress { get; init; }

    /// <summary>Gets the highest tier cleared.</summary>
    public byte BestTier { get; init; }

    /// <summary>Gets the highest tier the player may open or agree to.</summary>
    public byte MaxTier { get; init; }

    /// <summary>Gets the rewards already taken today.</summary>
    public byte RewardsToday { get; init; }

    /// <summary>Gets the gold paid by the finished run.</summary>
    public int Gold { get; init; }

    /// <summary>Gets the rift shards given by the finished run.</summary>
    public byte Shards { get; init; }

    /// <summary>Gets the ancient scrolls given by the finished run.</summary>
    public byte Scrolls { get; init; }

    /// <summary>Gets whether those items went by mail.</summary>
    public bool ItemsMailed { get; init; }

    /// <summary>Gets the player's place in the member list.</summary>
    public byte SelfIndex { get; init; }

    /// <summary>Gets the number of members listed.</summary>
    public byte MemberCount { get; init; }

    /// <summary>Gets who agreed, one bit each.</summary>
    public byte AgreedMask { get; init; }

    /// <summary>Gets who waits to respawn, one bit each.</summary>
    public byte DownMask { get; init; }

    /// <summary>Gets who is away, one bit each.</summary>
    public byte AwayMask { get; init; }

    /// <summary>Gets the seconds until the player respawns.</summary>
    public byte RespawnSeconds { get; init; }

    /// <summary>Gets the first member's name.</summary>
    public string? Member0 { get; init; }

    /// <summary>Gets the second member's name.</summary>
    public string? Member1 { get; init; }

    /// <summary>Gets the third member's name.</summary>
    public string? Member2 { get; init; }

    /// <summary>Gets the fourth member's name.</summary>
    public string? Member3 { get; init; }

    /// <summary>Gets the fifth member's name.</summary>
    public string? Member4 { get; init; }

    /// <summary>
    /// Gets a number that grows each time the window should come up by itself: a new offer, or a run's result.
    /// </summary>
    public uint Prompt { get; init; }

    /// <summary>Gets whether a run is going on.</summary>
    public bool IsRunning => this.Phase == RiftPhase.Run;

    /// <summary>Gets whether the player's own character lies in the run, waiting to be raised.</summary>
    public bool IsSelfDown => this.IsRunning && (this.DownMask & (1 << this.SelfIndex)) != 0;

    /// <summary>The name in place <paramref name="index"/> of the member list.</summary>
    public string Member(int index) => (index switch
    {
        0 => this.Member0,
        1 => this.Member1,
        2 => this.Member2,
        3 => this.Member3,
        _ => this.Member4,
    }) ?? string.Empty;
}
