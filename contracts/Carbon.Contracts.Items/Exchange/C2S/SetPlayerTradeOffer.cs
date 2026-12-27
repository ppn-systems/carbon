// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Diagnostics.CodeAnalysis;
using Carbon.Contracts.Common.Wire;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Items.Exchange.C2S;

/// <summary>
/// Client replaces its whole offer in an open trade (ADR-059): up to <see cref="MaxItems"/> bag lines and a gold amount.
/// Nothing moves yet: the lines name bag slots, and the bag is frozen until the trade ends. Any change clears both locks
/// and confirmations and raises the trade's revision.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class SetPlayerTradeOffer : PacketBase<SetPlayerTradeOffer>, IPacketStaticOpcode, IPacketValidatable
{
    /// <summary>Most lines one side may offer.</summary>
    public const int MaxItems = 9;

    /// <inheritdoc/>
    public static ushort StaticOpCode => ItemOpCode.SetPlayerTradeOffer;

    /// <summary>The trade the offer belongs to.</summary>
    [SerializeOrder(0)]
    public uint SessionId { get; set; }

    /// <summary>Gold offered (<c>0..balance</c>).</summary>
    [SerializeOrder(1)]
    public long Gold { get; set; }

    /// <summary>The bag lines offered.</summary>
    [SerializeOrder(2)]
    public BagItemWire[] Items { get; set; } = [];

    /// <inheritdoc/>
    public bool Validate([NotNullWhen(false)] out string? failureReason)
    {
        bool fits = WireBounds.Rows(this.Items, MaxItems);
        failureReason = fits ? null : "SetPlayerTradeOffer is out of its bounds.";
        return fits;
    }
}
