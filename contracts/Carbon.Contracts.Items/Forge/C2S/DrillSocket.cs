// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Diagnostics.CodeAnalysis;
using Carbon.Contracts.Items.Forge.S2C;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Items.Forge.C2S;

/// <summary>
/// Client drills the next socket of the piece in <see cref="SlotIndex"/> at a forge, in a series of at most
/// <see cref="Attempts"/> attempts that stops when the socket opens (ADR-197). Answered with
/// <see cref="DrillSocketReply"/>; the client never chooses an outcome.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class DrillSocket : PacketBase<DrillSocket>, IPacketStaticOpcode, IPacketValidatable
{
    /// <summary>Most attempts one request asks for.</summary>
    public const byte MaxAttempts = 100;

    /// <inheritdoc/>
    public static ushort StaticOpCode => ItemOpCode.DrillSocket;

    /// <summary>Slot of the item, bag or worn.</summary>
    [SerializeOrder(0)]
    public ushort SlotIndex { get; set; }

    /// <summary>Most attempts to make: <c>1..</c><see cref="MaxAttempts"/>.</summary>
    [SerializeOrder(1)]
    public byte Attempts { get; set; }

    /// <inheritdoc/>
    public bool Validate([NotNullWhen(false)] out string? failureReason)
    {
        bool fits = this.Attempts is >= 1 and <= MaxAttempts;
        failureReason = fits ? null : "DrillSocket is out of its bounds.";
        return fits;
    }
}
