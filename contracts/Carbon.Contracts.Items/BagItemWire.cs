// Copyright (c) 2026 PPN Systems. All rights reserved.

using Nalix.Abstractions.Serialization;

namespace Carbon.Contracts.Items;

/// <summary>Units of one bag slot a client names: in a trade offer, a letter or a sale.</summary>
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class BagItemWire
{
    /// <summary>Bag slot (bag slots only; worn equipment is never named).</summary>
    [SerializeOrder(0)]
    public ushort Slot { get; set; }

    /// <summary>Item the player saw in the slot; a different item refuses the request.</summary>
    [SerializeOrder(1)]
    public ushort ItemId { get; set; }

    /// <summary>Units taken from the slot (<c>1..slot quantity</c>).</summary>
    [SerializeOrder(2)]
    public ushort Quantity { get; set; }

    /// <summary>Makes an empty row for the serializer to fill.</summary>
    public static BagItemWire Create() => new();
}
