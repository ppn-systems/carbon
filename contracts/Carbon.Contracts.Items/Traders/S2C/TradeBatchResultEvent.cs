// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Common;
using Carbon.Contracts.Items.Traders.C2S;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Items.Traders.S2C;

/// <summary>
/// Server reply to <see cref="SellItemsToTrader"/> and <see cref="BuyItemsFromTrader"/> (ADR-025 D18).
/// On success the changed slots, the wallet and a fresh <see cref="TraderStockChangedEvent"/> arrive first; on failure nothing
/// changed, and a <see cref="TradeBatchError.PricesChanged"/> refusal is preceded by a fresh stock to re-confirm against.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class TradeBatchResultEvent : PacketBase<TradeBatchResultEvent>, IPacketStaticOpcode
{
    /// <summary>Value of <see cref="Line"/> when no single line is to blame.</summary>
    public const byte NoLine = byte.MaxValue;

    /// <inheritdoc/>
    public static ushort StaticOpCode => ItemOpCode.TradeBatchResultEvent;

    /// <summary>Network id of the trader NPC.</summary>
    [SerializeOrder(0)]
    public ulong TraderNetworkId { get; set; }

    /// <summary>Direction of the committed batch (<see cref="TradeBatchKind"/>).</summary>
    [SerializeOrder(1)]
    public TradeBatchKind Kind { get; set; }

    /// <summary><see cref="OpStatus.Ok"/> when every line was applied, otherwise the queue or world status.</summary>
    [SerializeOrder(2)]
    public OpStatus Status { get; set; }

    /// <summary>Why the batch was refused (<see cref="TradeBatchError.None"/> on success).</summary>
    [SerializeOrder(3)]
    public TradeBatchError Error { get; set; }

    /// <summary>Index of the first line that failed, or <see cref="NoLine"/>.</summary>
    [SerializeOrder(4)]
    public byte Line { get; set; } = NoLine;
}
