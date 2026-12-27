// Copyright (c) 2026 PPN Systems. All rights reserved.

using Nalix.Abstractions.Serialization;

namespace Carbon.Contracts.Items.Traders;

/// <summary>Units of one stock slot of a trader a client buys.</summary>
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class StockPurchaseWire
{
    /// <summary>Stock slot, from the trader's stock.</summary>
    [SerializeOrder(0)]
    public byte StockSlot { get; set; }

    /// <summary>Item the player saw in the stock slot.</summary>
    [SerializeOrder(1)]
    public ushort ItemId { get; set; }

    /// <summary>Units to buy.</summary>
    [SerializeOrder(2)]
    public ushort Quantity { get; set; }

    /// <summary>Makes an empty row for the serializer to fill.</summary>
    public static StockPurchaseWire Create() => new();
}
