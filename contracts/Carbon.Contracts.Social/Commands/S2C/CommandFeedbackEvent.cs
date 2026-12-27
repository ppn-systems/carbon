// Copyright (c) 2026 PPN Systems. All rights reserved.

using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Social.Commands.S2C;

/// <summary>
/// Language-neutral slash command response delivered to the caller (ADR-065).
/// The client formats <see cref="Code"/> and <see cref="Args"/> using localized <c>[command]</c> strings.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class CommandFeedbackEvent : PacketBase<CommandFeedbackEvent>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => SocialOpCode.CommandFeedbackEvent;

    /// <summary>Outcome or error classification.</summary>
    [SerializeOrder(0)]
    public CommandFeedbackCode Code { get; set; }

    /// <summary>Whether this feedback represents a command error or permission denial.</summary>
    [SerializeOrder(1)]
    public bool IsError { get; set; }

    /// <summary>Non-prose substitution arguments (identifiers, numbers, coordinates).</summary>
    [SerializeOrder(2)]
    public string[] Args { get; set; } = [];

    /// <summary>Authoritative server tick when the feedback was produced.</summary>
    [SerializeOrder(3)]
    public ulong ServerTick { get; set; }
}
