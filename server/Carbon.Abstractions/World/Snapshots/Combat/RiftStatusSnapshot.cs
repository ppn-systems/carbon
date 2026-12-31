// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Adventures.Rifts;
using Carbon.Contracts.Common;

namespace Carbon.Abstractions.World.Snapshots.Combat;

/// <summary>What one player is told about a rift (ADR-106 D8). A value, so queuing it on the tick allocates nothing.</summary>
public readonly record struct RiftStatusSnapshot
{
    /// <summary><see cref="OpStatus.Ok"/>, or the refusal status.</summary>
    public OpStatus Status { get; init; }

    /// <summary>Refusal detail.</summary>
    public RiftError Error { get; init; }

    /// <summary>Whether this answers a command.</summary>
    public bool IsReply { get; init; }

    /// <summary>State of the own offer or run.</summary>
    public RiftPhase Phase { get; init; }

    /// <summary>Why it ended, with <see cref="RiftPhase.Ended"/>.</summary>
    public RiftEndReason EndReason { get; init; }

    /// <summary>Tier of the offer or run.</summary>
    public byte Tier { get; init; }

    /// <summary>Monster level of that tier.</summary>
    public byte Level { get; init; }

    /// <summary>First rule of the run.</summary>
    public RiftModifier FirstModifier { get; init; }

    /// <summary>Second rule of the run.</summary>
    public RiftModifier SecondModifier { get; init; }

    /// <summary>Room being fought, 1 to 4 (4 is the boss), or 0.</summary>
    public byte Room { get; init; }

    /// <summary>Monsters still alive in the room.</summary>
    public byte MonstersLeft { get; init; }

    /// <summary>Seconds left to agree, or on the run's clock.</summary>
    public ushort SecondsLeft { get; init; }

    /// <summary>Highest tier the player has cleared.</summary>
    public byte BestTier { get; init; }

    /// <summary>Highest tier the player may open or agree to.</summary>
    public byte MaxTier { get; init; }

    /// <summary>Rewards already taken this UTC day.</summary>
    public byte RewardsToday { get; init; }

    /// <summary>Gold paid to this player, with <see cref="RiftEndReason.Completed"/>.</summary>
    public int Gold { get; init; }

    /// <summary>Rift shards this player was given, with <see cref="RiftEndReason.Completed"/>.</summary>
    public byte Shards { get; init; }

    /// <summary>Ancient scrolls this player was given, with <see cref="RiftEndReason.Completed"/>.</summary>
    public byte Scrolls { get; init; }

    /// <summary>Whether those items went by mail.</summary>
    public bool ItemsMailed { get; init; }

    /// <summary>The receiver's place in the member list.</summary>
    public byte SelfIndex { get; init; }

    /// <summary>Members listed, at most five.</summary>
    public byte MemberCount { get; init; }

    /// <summary>Offer: bit set for each member who agreed.</summary>
    public byte AgreedMask { get; init; }

    /// <summary>Run: bit set for each member waiting to respawn.</summary>
    public byte DownMask { get; init; }

    /// <summary>Run: bit set for each member disconnected or gone.</summary>
    public byte AwayMask { get; init; }

    /// <summary>Seconds until the receiver respawns, or 0.</summary>
    public byte RespawnSeconds { get; init; }

    /// <summary>First member's name.</summary>
    public string? Member0 { get; init; }

    /// <summary>Second member's name.</summary>
    public string? Member1 { get; init; }

    /// <summary>Third member's name.</summary>
    public string? Member2 { get; init; }

    /// <summary>Fourth member's name.</summary>
    public string? Member3 { get; init; }

    /// <summary>Fifth member's name.</summary>
    public string? Member4 { get; init; }

    /// <summary>A refused command.</summary>
    public static RiftStatusSnapshot Refused(OpStatus status, RiftError error) => new() { Status = status, Error = error, IsReply = true };
}
