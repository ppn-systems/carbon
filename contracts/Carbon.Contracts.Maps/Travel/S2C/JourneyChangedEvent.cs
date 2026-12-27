// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Maps.Travel.C2S;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Maps.Travel.S2C;

/// <summary>
/// Server push to one player about a journey by waystone, recall scroll or balloon (ADR-187 D6): begun, broken or
/// refused. It answers <see cref="UsePortal"/> for those three and also follows the reading of a recall scroll.
/// The journey itself is pushed as a <see cref="WorldZoneTransferredEvent"/> when it starts.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class JourneyChangedEvent : PacketBase<JourneyChangedEvent>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => MapOpCode.JourneyChangedEvent;

    /// <summary>Begun, broken or refused.</summary>
    [SerializeOrder(0)]
    public JourneyPhase Phase { get; set; }

    /// <summary>By what the journey is made.</summary>
    [SerializeOrder(1)]
    public JourneyKind Kind { get; set; }

    /// <summary>Why it was broken or refused; <see cref="JourneyStop.None"/> when it was begun.</summary>
    [SerializeOrder(2)]
    public JourneyStop Stop { get; set; }

    /// <summary>Where it leads.</summary>
    [SerializeOrder(3)]
    public JourneyGoal Goal { get; set; }

    /// <summary>The destination of a waystone journey, as <see cref="ListWaystonesReply"/> names it; 0 otherwise.</summary>
    [SerializeOrder(4)]
    public ulong GoalId { get; set; }

    /// <summary>
    /// How long the preparation takes when begun; how long the wait still lasts when refused for
    /// <see cref="JourneyStop.Weary"/>; 0 otherwise.
    /// </summary>
    [SerializeOrder(5)]
    public uint Milliseconds { get; set; }
}
