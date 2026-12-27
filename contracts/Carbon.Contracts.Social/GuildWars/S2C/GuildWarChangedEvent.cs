// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Social.GuildWars.C2S;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Social.GuildWars.S2C;

/// <summary>
/// The receiver's view of its guild war (ADR-097 D8): sent on every change and once a second while it runs, and as
/// the answer to a refused <see cref="GuildWarCommand"/> (phase <see cref="GuildWarPhase.None"/>).
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class GuildWarChangedEvent : PacketBase<GuildWarChangedEvent>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => SocialOpCode.GuildWarChangedEvent;

    /// <summary>Where the war stands.</summary>
    [SerializeOrder(0)]
    public GuildWarPhase Phase { get; set; }

    /// <summary>Why a request was refused, or how the war ended.</summary>
    [SerializeOrder(1)]
    public GuildWarResult Result { get; set; }

    /// <summary>The other guild's name.</summary>
    [SerializeOrder(2)]
    public string OpponentName { get; set; } = string.Empty;

    /// <summary>The other guild's tag.</summary>
    [SerializeOrder(3)]
    public string OpponentTag { get; set; } = string.Empty;

    /// <summary>Whether the receiver's guild was the one challenged.</summary>
    [SerializeOrder(4)]
    public bool Incoming { get; set; }

    /// <summary>Whether the receiver is on the list or on the field.</summary>
    [SerializeOrder(5)]
    public bool SignedUp { get; set; }

    /// <summary>Which battlefield the war uses (see the shared warfield layout).</summary>
    [SerializeOrder(6)]
    public byte Arena { get; set; }

    /// <summary>The receiver's side: 0 starts west, 1 starts east.</summary>
    [SerializeOrder(7)]
    public byte Side { get; set; }

    /// <summary>Fighters of the receiver's guild signed up or on the field.</summary>
    [SerializeOrder(8)]
    public byte OwnCount { get; set; }

    /// <summary>Fighters of the other guild signed up or on the field.</summary>
    [SerializeOrder(9)]
    public byte EnemyCount { get; set; }

    /// <summary>The receiver's guild's score.</summary>
    [SerializeOrder(10)]
    public ushort OwnScore { get; set; }

    /// <summary>The other guild's score.</summary>
    [SerializeOrder(11)]
    public ushort EnemyScore { get; set; }

    /// <summary>Who holds the middle flag.</summary>
    [SerializeOrder(12)]
    public GuildWarFlagOwner CentreFlag { get; set; }

    /// <summary>Who holds the north flag.</summary>
    [SerializeOrder(13)]
    public GuildWarFlagOwner NorthFlag { get; set; }

    /// <summary>Who holds the south flag.</summary>
    [SerializeOrder(14)]
    public GuildWarFlagOwner SouthFlag { get; set; }

    /// <summary>Time left in the current phase.</summary>
    [SerializeOrder(15)]
    public uint TimeLeftMs { get; set; }

    /// <summary>Time until the receiver stands up again; 0 while standing.</summary>
    [SerializeOrder(16)]
    public uint RespawnMs { get; set; }

    /// <summary>Renown the war gave the receiver's guild (ended only).</summary>
    [SerializeOrder(17)]
    public ushort Renown { get; set; }
}
