// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Diagnostics.CodeAnalysis;
using Carbon.Contracts.Items.Forge.S2C;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Items.Forge.C2S;

/// <summary>
/// Client request to forge-enhance an item in <see cref="SlotIndex"/> (<c>+0..+10</c>), in a series of at most
/// <see cref="Attempts"/> attempts that stops when the item rises a level (ADR-197). The server answers with
/// <see cref="UpgradeInventoryItemReply"/> (ADR-024); the client never chooses an outcome.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class UpgradeInventoryItem : PacketBase<UpgradeInventoryItem>, IPacketStaticOpcode, IPacketValidatable
{
    /// <summary>Most attempts one request asks for.</summary>
    public const byte MaxAttempts = 100;

    /// <inheritdoc/>
    public static ushort StaticOpCode => ItemOpCode.UpgradeInventoryItem;

    /// <summary>Target inventory slot index (<c>0..41</c>).</summary>
    [SerializeOrder(0)]
    public ushort SlotIndex { get; set; }

    /// <summary>
    /// Item id of the protection scroll to spend on the attempts (from <c>enhancement.json</c> <c>protections</c>),
    /// or <c>0</c> for none. The server takes it from the bag; the first attempt is only accepted where it can apply.
    /// </summary>
    [SerializeOrder(1)]
    public ushort ProtectionItemId { get; set; }

    /// <summary>Most attempts to make: <c>1..</c><see cref="MaxAttempts"/>.</summary>
    [SerializeOrder(2)]
    public byte Attempts { get; set; }

    /// <inheritdoc/>
    public bool Validate([NotNullWhen(false)] out string? failureReason)
    {
        bool fits = this.Attempts is >= 1 and <= MaxAttempts;
        failureReason = fits ? null : "UpgradeInventoryItem is out of its bounds.";
        return fits;
    }
}
