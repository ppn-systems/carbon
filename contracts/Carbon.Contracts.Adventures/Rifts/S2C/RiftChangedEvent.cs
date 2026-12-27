// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Adventures.Rifts.C2S;
using Carbon.Contracts.Common;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Adventures.Rifts.S2C;

/// <summary>
/// A rift offer, run or result as one player sees it (ADR-106 D8). The reply to <see cref="RiftCommand"/>, and pushed
/// when it changes and once a second. Member names are fields, not an array, so a push allocates nothing.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class RiftChangedEvent : PacketBase<RiftChangedEvent>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => AdventureOpCode.RiftChangedEvent;

    /// <summary><see cref="OpStatus.Ok"/>, or the refusal status.</summary>
    [SerializeOrder(0)]
    public OpStatus Status { get; set; }

    /// <summary>Refusal detail.</summary>
    [SerializeOrder(1)]
    public RiftError Error { get; set; }

    /// <summary>Whether this answers a command.</summary>
    [SerializeOrder(2)]
    public bool IsReply { get; set; }

    /// <summary>State of the own offer or run.</summary>
    [SerializeOrder(3)]
    public RiftPhase Phase { get; set; }

    /// <summary>Why it ended, with <see cref="RiftPhase.Ended"/>.</summary>
    [SerializeOrder(4)]
    public RiftEndReason EndReason { get; set; }

    /// <summary>Tier of the offer or run.</summary>
    [SerializeOrder(5)]
    public byte Tier { get; set; }

    /// <summary>Monster level of that tier.</summary>
    [SerializeOrder(6)]
    public byte Level { get; set; }

    /// <summary>First rule of the run.</summary>
    [SerializeOrder(7)]
    public RiftModifier FirstModifier { get; set; }

    /// <summary>Second rule of the run.</summary>
    [SerializeOrder(8)]
    public RiftModifier SecondModifier { get; set; }

    /// <summary>Room being fought, 1 to 4 (4 is the boss), or 0.</summary>
    [SerializeOrder(9)]
    public byte Room { get; set; }

    /// <summary>Monsters still alive in the room.</summary>
    [SerializeOrder(10)]
    public byte MonstersLeft { get; set; }

    /// <summary>Seconds left to agree, or on the run's clock.</summary>
    [SerializeOrder(11)]
    public ushort SecondsLeft { get; set; }

    /// <summary>Highest tier the player has cleared.</summary>
    [SerializeOrder(12)]
    public byte BestTier { get; set; }

    /// <summary>Highest tier the player may open or agree to.</summary>
    [SerializeOrder(13)]
    public byte MaxTier { get; set; }

    /// <summary>Rewards already taken this UTC day.</summary>
    [SerializeOrder(14)]
    public byte RewardsToday { get; set; }

    /// <summary>Gold paid to this player, with <see cref="RiftEndReason.Completed"/>.</summary>
    [SerializeOrder(15)]
    public int Gold { get; set; }

    /// <summary>The receiver's place in the member list.</summary>
    [SerializeOrder(16)]
    public byte SelfIndex { get; set; }

    /// <summary>Members listed, at most five.</summary>
    [SerializeOrder(17)]
    public byte MemberCount { get; set; }

    /// <summary>Offer: bit set for each member who agreed.</summary>
    [SerializeOrder(18)]
    public byte AgreedMask { get; set; }

    /// <summary>Run: bit set for each member waiting to respawn.</summary>
    [SerializeOrder(19)]
    public byte DownMask { get; set; }

    /// <summary>Run: bit set for each member disconnected or gone.</summary>
    [SerializeOrder(20)]
    public byte AwayMask { get; set; }

    /// <summary>Seconds until the receiver respawns, or 0.</summary>
    [SerializeOrder(21)]
    public byte RespawnSeconds { get; set; }

    /// <summary>First member's name.</summary>
    [SerializeOrder(22)]
    public string Member0 { get; set; } = string.Empty;

    /// <summary>Second member's name.</summary>
    [SerializeOrder(23)]
    public string Member1 { get; set; } = string.Empty;

    /// <summary>Third member's name.</summary>
    [SerializeOrder(24)]
    public string Member2 { get; set; } = string.Empty;

    /// <summary>Fourth member's name.</summary>
    [SerializeOrder(25)]
    public string Member3 { get; set; } = string.Empty;

    /// <summary>Fifth member's name.</summary>
    [SerializeOrder(26)]
    public string Member4 { get; set; } = string.Empty;

    /// <summary>Rift shards this player was given, with <see cref="RiftEndReason.Completed"/> (ADR-120).</summary>
    [SerializeOrder(27)]
    public byte Shards { get; set; }

    /// <summary>Ancient scrolls this player was given, with <see cref="RiftEndReason.Completed"/>.</summary>
    [SerializeOrder(28)]
    public byte Scrolls { get; set; }

    /// <summary>Whether those items went by mail.</summary>
    [SerializeOrder(29)]
    public bool ItemsMailed { get; set; }
}
